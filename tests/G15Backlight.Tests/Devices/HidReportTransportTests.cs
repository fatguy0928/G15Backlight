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

    private sealed class FakeReportTransport : IHidReportTransport
    {
        public List<byte[]> SentReports { get; } = [];

        public List<string> Events { get; } = [];

        public int LastReceiveBufferLength { get; private set; }

        public List<byte[]> ReceiveBuffersBeforeFill { get; } = [];

        public Exception? SendException { get; init; }

        public Exception? ReceiveException { get; init; }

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
            report[0] = 0x00;
            report[1] = 0x03;
        }

        public void Dispose()
        {
        }
    }
}
