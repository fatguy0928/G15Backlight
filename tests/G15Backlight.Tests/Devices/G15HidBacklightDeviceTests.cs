using G15Backlight.Devices;
using G15Backlight.Models;

namespace G15Backlight.Tests.Devices;

[TestClass]
public sealed class G15HidBacklightDeviceTests
{
    [TestMethod]
    public async Task ApplyAsync_PerZone_ExchangesFourColorsThenBrightness()
    {
        var gateway = FakeHidGateway.WithOneEndpoint(featureReportLength: 34);
        var device = new G15HidBacklightDevice(gateway);
        var settings = BacklightSettings.CreateDefault() with
        {
            Mode = LightingMode.PerZone,
            ZoneColors =
            [
                new(1, 2, 3),
                new(4, 5, 6),
                new(7, 8, 9),
                new(10, 11, 12)
            ],
            BrightnessPercent = 40
        };

        await device.ApplyAsync(settings);

        Assert.HasCount(5, gateway.Session.Requests);
        var expectedColors = new[]
        {
            new byte[] { 0x03, 0x27, 1, 2, 3, 0, 1, 0 },
            new byte[] { 0x03, 0x27, 4, 5, 6, 0, 1, 1 },
            new byte[] { 0x03, 0x27, 7, 8, 9, 0, 1, 2 },
            new byte[] { 0x03, 0x27, 10, 11, 12, 0, 1, 3 }
        };
        for (var index = 0; index < expectedColors.Length; index++)
        {
            CollectionAssert.AreEqual(
                expectedColors[index],
                gateway.Session.Requests[index][..8]);
        }

        Assert.AreEqual(0x26, gateway.Session.Requests[4][1]);
    }

    [TestMethod]
    public void Probe_UsesOnlyTheExactControllerIds()
    {
        var gateway = FakeHidGateway.WithOneEndpoint(34);
        var device = new G15HidBacklightDevice(gateway);

        _ = device.Probe();

        Assert.AreEqual(0x187C, gateway.LastVendorId);
        Assert.AreEqual(0x0550, gateway.LastProductId);
    }

    [TestMethod]
    public async Task ApplyAsync_UsesTheSingleValidatedEnumerationSnapshot()
    {
        var gateway = FakeHidGateway.WithOneEndpoint(34);
        var device = new G15HidBacklightDevice(gateway);

        await device.ApplyAsync(BacklightSettings.CreateDefault());

        Assert.AreEqual(1, gateway.EnumerateCount);
    }

    [TestMethod]
    public void Probe_RejectsMultipleMatchingDevices()
    {
        var device = new G15HidBacklightDevice(FakeHidGateway.WithEndpointCount(2));

        var result = device.Probe();

        Assert.IsFalse(result.IsReady);
        Assert.AreEqual(DeviceErrorKind.MultipleDevices, result.Error);
    }

    [TestMethod]
    public void Probe_RejectsUnexpectedReportLength()
    {
        var device = new G15HidBacklightDevice(FakeHidGateway.WithOneEndpoint(65));

        var result = device.Probe();

        Assert.AreEqual(DeviceErrorKind.IncompatibleReportLength, result.Error);
    }

    [TestMethod]
    public void Probe_AcceptsDellDescriptorQuirkWithZeroFeatureAndThirtyFourByteIoReports()
    {
        var gateway = FakeHidGateway.WithEndpoint(
            featureReportLength: 0,
            inputReportLength: 34,
            outputReportLength: 34);
        var device = new G15HidBacklightDevice(gateway);

        var result = device.Probe();

        Assert.IsTrue(result.IsReady);
    }

    [TestMethod]
    public void Probe_RejectsZeroFeatureLengthWithoutExactIoReportFallback()
    {
        var gateway = FakeHidGateway.WithEndpoint(
            featureReportLength: 0,
            inputReportLength: 65,
            outputReportLength: 34);
        var device = new G15HidBacklightDevice(gateway);

        var result = device.Probe();

        Assert.AreEqual(DeviceErrorKind.IncompatibleReportLength, result.Error);
    }

    [TestMethod]
    public async Task ApplyAsync_RejectsInvalidControllerResponse()
    {
        var gateway = FakeHidGateway.WithOneEndpoint(34);
        gateway.Session.ResponseFactory = _ => new byte[33];
        var device = new G15HidBacklightDevice(gateway);

        var error = await Assert.ThrowsExactlyAsync<BacklightDeviceException>(
            () => device.ApplyAsync(BacklightSettings.CreateDefault()));

        Assert.AreEqual(DeviceErrorKind.InvalidResponse, error.Kind);
    }

    [TestMethod]
    public async Task ApplyAsync_FeatureSession_AcceptsNonEchoResponseWithDifferentCommand()
    {
        var gateway = FakeHidGateway.WithOneEndpoint(34);
        gateway.Session.ResponseFactory = _ =>
        {
            var response = new byte[33];
            response[0] = 0x03;
            response[1] = 0x7F;
            return response;
        };
        var device = new G15HidBacklightDevice(gateway);

        await device.ApplyAsync(BacklightSettings.CreateDefault());

        Assert.HasCount(2, gateway.Session.Requests);
    }

    [TestMethod]
    public async Task ApplyAsync_RejectsShortAndEchoedControllerResponses()
    {
        var shortGateway = FakeHidGateway.WithOneEndpoint(34);
        shortGateway.Session.ResponseFactory = _ => new byte[32];
        var shortError = await Assert.ThrowsExactlyAsync<BacklightDeviceException>(
            () => new G15HidBacklightDevice(shortGateway)
                .ApplyAsync(BacklightSettings.CreateDefault()));

        var echoGateway = FakeHidGateway.WithOneEndpoint(34);
        echoGateway.Session.ResponseFactory = request => [.. request];
        var echoError = await Assert.ThrowsExactlyAsync<BacklightDeviceException>(
            () => new G15HidBacklightDevice(echoGateway)
                .ApplyAsync(BacklightSettings.CreateDefault()));

        Assert.AreEqual(DeviceErrorKind.InvalidResponse, shortError.Kind);
        Assert.AreEqual(DeviceErrorKind.InvalidResponse, echoError.Kind);
    }

    [TestMethod]
    public async Task ApplyAsync_OutputInputSession_AcceptsMatchingCommandAcknowledgement()
    {
        var gateway = FakeHidGateway.WithEndpoint(
            featureReportLength: 0,
            inputReportLength: 34,
            outputReportLength: 34);
        gateway.Session.ResponsePolicy = HidResponsePolicy.OutputInputEchoOrMatchingCommand;
        gateway.Session.ResponseFactory = request =>
        {
            var response = new byte[33];
            response[0] = 0x03;
            response[1] = request[1];
            if (request[1] == 0x26)
            {
                response[2] = request[2];
            }

            return response;
        };
        var device = new G15HidBacklightDevice(gateway);

        await device.ApplyAsync(BacklightSettings.CreateDefault());

        Assert.HasCount(2, gateway.Session.Requests);
    }

    [TestMethod]
    public async Task ApplyAsync_OutputInputSession_AcceptsExactEchoResponse()
    {
        var gateway = FakeHidGateway.WithEndpoint(
            featureReportLength: 0,
            inputReportLength: 34,
            outputReportLength: 34);
        gateway.Session.ResponsePolicy = HidResponsePolicy.OutputInputEchoOrMatchingCommand;
        gateway.Session.ResponseFactory = request => [.. request];
        var device = new G15HidBacklightDevice(gateway);

        await device.ApplyAsync(BacklightSettings.CreateDefault());

        Assert.HasCount(2, gateway.Session.Requests);
    }

    [TestMethod]
    public async Task ApplyAsync_OutputInputSession_RejectsAcknowledgementForDifferentCommand()
    {
        var gateway = FakeHidGateway.WithOneEndpoint(34);
        gateway.Session.ResponsePolicy = HidResponsePolicy.OutputInputEchoOrMatchingCommand;
        var exchangeCount = 0;
        gateway.Session.ResponseFactory = request =>
        {
            exchangeCount++;
            var response = new byte[33];
            response[0] = 0x03;
            response[1] = exchangeCount == 1 ? request[1] : (byte)0x27;
            return response;
        };
        var device = new G15HidBacklightDevice(gateway);

        var error = await Assert.ThrowsExactlyAsync<BacklightDeviceException>(
            () => device.ApplyAsync(BacklightSettings.CreateDefault()));

        Assert.AreEqual(DeviceErrorKind.InvalidResponse, error.Kind);
        Assert.HasCount(2, gateway.Session.Requests);
    }

    [TestMethod]
    public async Task ApplyAsync_WhenDimmingTransferFails_MapsTransferFailureAfterFourColors()
    {
        var gateway = FakeHidGateway.WithOneEndpoint(34);
        gateway.Session.ThrowOnExchangeCall = 5;
        var device = new G15HidBacklightDevice(gateway);
        var settings = BacklightSettings.CreateDefault() with { Mode = LightingMode.PerZone };

        var error = await Assert.ThrowsExactlyAsync<BacklightDeviceException>(
            () => device.ApplyAsync(settings));

        Assert.AreEqual(DeviceErrorKind.TransferFailed, error.Kind);
        Assert.HasCount(5, gateway.Session.Requests);
        Assert.AreEqual(0x26, gateway.Session.Requests[4][1]);
    }

    private sealed class FakeHidGateway : IHidGateway
    {
        private readonly IReadOnlyList<HidEndpoint> _endpoints;

        private FakeHidGateway(IReadOnlyList<HidEndpoint> endpoints)
        {
            _endpoints = endpoints;
        }

        public FakeHidSession Session { get; } = new();

        public int? LastVendorId { get; private set; }

        public int? LastProductId { get; private set; }

        public int EnumerateCount { get; private set; }

        public static FakeHidGateway WithOneEndpoint(int featureReportLength) =>
            WithEndpoint(featureReportLength, 0, 0);

        public static FakeHidGateway WithEndpoint(
            int featureReportLength,
            int inputReportLength,
            int outputReportLength) =>
            new(
            [
                new HidEndpoint(
                    "fake-device-path",
                    0x187C,
                    0x0550,
                    featureReportLength,
                    inputReportLength,
                    outputReportLength)
            ]);

        public static FakeHidGateway WithEndpointCount(int count) =>
            new(Enumerable.Range(0, count)
                .Select(index => new HidEndpoint($"fake-{index}", 0x187C, 0x0550, 34))
                .ToArray());

        public IReadOnlyList<HidEndpoint> Enumerate(int vendorId, int productId)
        {
            EnumerateCount++;
            LastVendorId = vendorId;
            LastProductId = productId;
            return _endpoints;
        }

        public IHidSession Open(HidEndpoint endpoint) => Session;
    }

    private sealed class FakeHidSession : IHidSession
    {
        private int _exchangeCallCount;

        public List<byte[]> Requests { get; } = [];

        public Func<byte[], byte[]> ResponseFactory { get; set; } = request =>
        {
            var response = new byte[33];
            response[0] = 0x03;
            response[1] = request[1];
            return response;
        };

        public int? ThrowOnExchangeCall { get; set; }

        public HidResponsePolicy ResponsePolicy { get; set; } =
            HidResponsePolicy.FeatureNonEcho;

        public byte[] Exchange(byte[] protocolPayload)
        {
            Requests.Add([.. protocolPayload]);
            _exchangeCallCount++;
            if (_exchangeCallCount == ThrowOnExchangeCall)
            {
                throw new IOException("Simulated Feature Report failure.");
            }

            return ResponseFactory(protocolPayload);
        }

        public void Dispose()
        {
        }
    }
}
