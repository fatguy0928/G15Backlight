using G15Backlight.Devices;
using G15Backlight.Models;
using G15Backlight.Protocol;
using System.Reflection;
using System.Runtime.InteropServices;

namespace G15Backlight.Tests.Devices;

[TestClass]
public sealed class HidReportTransportTests
{
    [TestMethod]
    public void SaveFinish_ReturnsStableControlEchoAfterDelayWithoutResending()
    {
        var transport = new FakeReportTransport
        {
            ReceiveFactory = (request, _) => (byte[])request.Clone()
        };
        var waits = new List<TimeSpan>();
        using var session = new HidReportSession(transport, HidResponsePolicy.OutputInputAcknowledgement, waits.Add);
        var packet = AlienFxPacketEncoder.BuildSavedProfileControl(2);
        Assert.ThrowsExactly<ArgumentException>(() => session.Exchange(packet));
        Assert.HasCount(0, transport.SentReports);
        var result = session.ExchangeStartupProfile(packet);
        Assert.HasCount(1, transport.SentReports);
        Assert.HasCount(1, transport.ReceiveBuffersBeforeFill);
        Assert.AreEqual(TimeSpan.FromSeconds(1), waits[0]);
        Assert.AreEqual(0, result[6]);
        CollectionAssert.AreEqual(packet, result);
    }

    [TestMethod]
    [DataRow("HidDSetOutputReport")]
    [DataRow("HidDGetInputReport")]
    public void NativeHidBooleanReturns_UseOneByteMarshalling(string methodName)
    {
        var method = typeof(WindowsOutputInputControlTransport).GetMethod(
            methodName,
            BindingFlags.NonPublic | BindingFlags.Static);

        Assert.IsNotNull(method);
        var marshalAs = method.ReturnParameter.GetCustomAttribute<MarshalAsAttribute>();
        Assert.IsNotNull(marshalAs);
        Assert.AreEqual(UnmanagedType.U1, marshalAs.Value);
    }

    [TestMethod]
    public void Select_FeatureDescriptor_UsesFeatureReports()
    {
        var endpoint = new HidEndpoint("feature", 0x187C, 0x0550, 34, 34, 34);

        var kind = HidReportTransportSelector.Select(endpoint);

        Assert.AreEqual(HidReportTransportKind.Feature, kind);
    }

    [TestMethod]
    public void Select_DellZeroFeatureDescriptor_UsesOutputInputControlReports()
    {
        var endpoint = new HidEndpoint("dell", 0x187C, 0x0550, 0, 34, 34);

        var kind = HidReportTransportSelector.Select(endpoint);

        Assert.AreEqual(HidReportTransportKind.OutputInputControl, kind);
    }

    [TestMethod]
    public void Exchange_WrapsPayloadAndReturnsUnwrappedResponse()
    {
        var transport = new FakeReportTransport();
        var delayCount = 0;
        using var session = new HidReportSession(transport, () =>
        {
            delayCount++;
            transport.Events.Add("wait");
        });
        var payload = AlienFxPacketEncoder.BuildSetColor(
            new RgbColor(1, 2, 3),
            [0, 1, 2, 3]);

        var response = session.Exchange(payload);

        Assert.AreEqual(1, delayCount);
        Assert.HasCount(1, transport.SentReports);
        Assert.AreEqual(34, transport.SentReports[0].Length);
        Assert.AreEqual(0x00, transport.SentReports[0][0]);
        CollectionAssert.AreEqual(payload, transport.SentReports[0][1..]);
        Assert.AreEqual(34, transport.LastReceiveBufferLength);
        Assert.HasCount(1, transport.ReceiveBuffersBeforeFill);
        Assert.IsTrue(transport.ReceiveBuffersBeforeFill[0].All(value => value == 0));
        Assert.AreEqual(33, response.Length);
        Assert.AreEqual(0x03, response[0]);
        CollectionAssert.AreEqual(
            new[] { "send", "wait", "receive" },
            transport.Events);
    }

    [TestMethod]
    public void Exchange_WhenSendingFails_ReportsSendFailure()
    {
        var transport = new FakeReportTransport
        {
            SendException = new IOException("Simulated send failure.")
        };
        using var session = new HidReportSession(transport, () => transport.Events.Add("wait"));

        var error = Assert.ThrowsExactly<BacklightDeviceException>(
            () => session.Exchange(AlienFxPacketEncoder.BuildBrightness(10, [0])));

        Assert.AreEqual(DeviceErrorKind.SendFailed, error.Kind);
        StringAssert.Contains(error.Message, "发送");
        CollectionAssert.AreEqual(new[] { "send" }, transport.Events);
    }

    [TestMethod]
    public void Exchange_WhenReceivingFails_ReportsThatCommandMayHaveBeenSent()
    {
        var transport = new FakeReportTransport
        {
            ReceiveException = new IOException("Simulated receive failure.")
        };
        using var session = new HidReportSession(transport, () => transport.Events.Add("wait"));

        var error = Assert.ThrowsExactly<BacklightDeviceException>(
            () => session.Exchange(AlienFxPacketEncoder.BuildBrightness(10, [0])));

        Assert.AreEqual(DeviceErrorKind.ReceiveFailed, error.Kind);
        StringAssert.Contains(error.Message, "命令可能已经发送");
        CollectionAssert.AreEqual(
            new[] { "send", "wait", "receive" },
            transport.Events);
    }

    [TestMethod]
    public void Exchange_OutputInput_WaitsLongerForRuntimeControlsBeforeReading()
    {
        var transport = new FakeReportTransport();
        var waits = new List<TimeSpan>();
        using var session = new HidReportSession(
            transport, HidResponsePolicy.OutputInputAcknowledgement, waits.Add);

        session.Exchange(AlienFxPacketEncoder.BuildBeginStatic());
        session.Exchange(AlienFxPacketEncoder.BuildPlayStatic());
        session.Exchange(AlienFxPacketEncoder.BuildBrightness(25, [0, 1, 2, 3]));

        CollectionAssert.AreEqual(
            new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(60) },
            waits);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(3)]
    public void Exchange_OutputInput_RuntimeControlEchoReturnsAfterOneDelayedRead(int subcommand)
    {
        var transport = new FakeReportTransport
        {
            ReceiveFactory = (request, _) => (byte[])request.Clone()
        };
        var waits = new List<TimeSpan>();
        using var session = new HidReportSession(
            transport, HidResponsePolicy.OutputInputAcknowledgement, waits.Add);
        var payload = new byte[33];
        new byte[] { 3, 0x21, 0, (byte)subcommand, subcommand == 3 ? (byte)0 : (byte)255, 255 }
            .CopyTo(payload, 0);

        var response = session.Exchange(payload);

        CollectionAssert.AreEqual(payload, response);
        Assert.HasCount(1, transport.SentReports);
        Assert.HasCount(1, transport.ReceiveBuffersBeforeFill);
        CollectionAssert.AreEqual(new[] { TimeSpan.FromSeconds(1) }, waits);
    }

    [TestMethod]
    public void Exchange_OutputInput_WaitsThroughEchoesWithoutResending()
    {
        var transport = new FakeReportTransport
        {
            ReceiveFactory = (request, call) => call <= 2
                ? (byte[])request.Clone()
                : new byte[34] { 0, 3, 0x26, 70, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
                    0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }
        };
        var waits = new List<TimeSpan>();
        using var session = new HidReportSession(
            transport, HidResponsePolicy.OutputInputAcknowledgement, waits.Add);

        var response = session.Exchange(AlienFxPacketEncoder.BuildBrightness(30, [0, 1, 2, 3]));

        Assert.HasCount(1, transport.SentReports);
        Assert.HasCount(3, transport.ReceiveBuffersBeforeFill);
        Assert.IsTrue(transport.ReceiveBuffersBeforeFill.All(buffer => buffer.All(b => b == 0)));
        CollectionAssert.AreEqual(new byte[] { 3, 0x26, 70, 0, 0, 0, 0, 0, 0 }, response[..9]);
        Assert.AreEqual(TimeSpan.FromMilliseconds(60), waits[0]);
        Assert.IsTrue(waits.Skip(1).All(delay => delay <= TimeSpan.FromMilliseconds(100)));
    }

    [TestMethod]
    public void Exchange_OutputInput_UnchangingEchoTimesOutWithoutResending()
    {
        var transport = new FakeReportTransport
        {
            ReceiveFactory = (request, _) => (byte[])request.Clone()
        };
        using var session = new HidReportSession(
            transport, HidResponsePolicy.OutputInputAcknowledgement, _ => { });

        var error = Assert.ThrowsExactly<BacklightDeviceException>(() =>
            session.Exchange(AlienFxPacketEncoder.BuildBrightness(30, [0, 1, 2, 3])));

        Assert.AreEqual(DeviceErrorKind.ReceiveFailed, error.Kind);
        Assert.HasCount(1, transport.SentReports);
        Assert.IsTrue(transport.ReceiveBuffersBeforeFill.Count is > 1 and <= 31);
    }

    [TestMethod]
    public void Exchange_OutputInput_ReceiveErrorAfterEchoStopsWithoutResending()
    {
        var receiveError = new IOException("Simulated receive failure after pending echo.");
        var transport = new FakeReportTransport
        {
            ReceiveFactory = (request, call) => call == 1
                ? (byte[])request.Clone()
                : throw receiveError
        };
        using var session = new HidReportSession(
            transport, HidResponsePolicy.OutputInputAcknowledgement, _ => { });

        var error = Assert.ThrowsExactly<BacklightDeviceException>(() =>
            session.Exchange(AlienFxPacketEncoder.BuildBrightness(30, [0, 1, 2, 3])));

        Assert.AreEqual(DeviceErrorKind.ReceiveFailed, error.Kind);
        Assert.AreSame(receiveError, error.InnerException);
        Assert.HasCount(1, transport.SentReports);
        Assert.HasCount(2, transport.ReceiveBuffersBeforeFill);
    }

    [TestMethod]
    public void Exchange_OutputInput_MalformedResponseAfterEchoStopsWithoutResending()
    {
        var transport = new FakeReportTransport
        {
            ReceiveFactory = (request, call) => call == 1
                ? (byte[])request.Clone()
                : new byte[34]
        };
        using var session = new HidReportSession(
            transport, HidResponsePolicy.OutputInputAcknowledgement, _ => { });

        var error = Assert.ThrowsExactly<BacklightDeviceException>(() =>
            session.Exchange(AlienFxPacketEncoder.BuildBrightness(30, [0, 1, 2, 3])));

        Assert.AreEqual(DeviceErrorKind.InvalidResponse, error.Kind);
        Assert.HasCount(1, transport.SentReports);
        Assert.HasCount(2, transport.ReceiveBuffersBeforeFill);
    }

    private sealed class FakeReportTransport : IHidReportTransport
    {
        public List<byte[]> SentReports { get; } = [];

        public List<string> Events { get; } = [];

        public int LastReceiveBufferLength { get; private set; }

        public List<byte[]> ReceiveBuffersBeforeFill { get; } = [];

        public Exception? SendException { get; init; }

        public Exception? ReceiveException { get; init; }

        public Func<byte[], int, byte[]>? ReceiveFactory { get; init; }

        public void Send(byte[] report)
        {
            Events.Add("send");
            if (SendException is not null)
            {
                throw SendException;
            }

            SentReports.Add([.. report]);
        }

        public void Receive(byte[] report)
        {
            Events.Add("receive");
            ReceiveBuffersBeforeFill.Add([.. report]);
            if (ReceiveException is not null)
            {
                throw ReceiveException;
            }

            LastReceiveBufferLength = report.Length;
            if (ReceiveFactory is not null)
            {
                ReceiveFactory(SentReports[^1], ReceiveBuffersBeforeFill.Count).CopyTo(report, 0);
                return;
            }

            report[0] = 0x00;
            report[1] = 0x03;
        }

        public void Dispose()
        {
        }
    }
}
