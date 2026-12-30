using G15Backlight.Devices;
using G15Backlight.Models;

namespace G15Backlight.Tests.Devices;

[TestClass]
public sealed class G15HidBacklightDeviceTests
{
    [TestMethod]
    [DataRow(0, 100)]
    [DataRow(67, 33)]
    [DataRow(100, 0)]
    public async Task FastBrightness_OnlySendsOneDimmingReport(int brightness, int dimming)
    {
        var gateway = FakeHidGateway.WithOneEndpoint(34);
        await new G15HidBacklightDevice(gateway).SetBrightnessAsync(brightness);
        Assert.HasCount(1, gateway.Session.Requests);
        CollectionAssert.AreEqual(new byte[] { 3, 0x26, (byte)dimming, 0, 4, 0, 1, 2, 3 },
            gateway.Session.Requests[0][..9]);
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(101)]
    public async Task FastBrightness_InvalidLevelCannotReachHardware(int brightness)
    {
        var gateway = FakeHidGateway.WithOneEndpoint(34);
        await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(() =>
            new G15HidBacklightDevice(gateway).SetBrightnessAsync(brightness));
        Assert.HasCount(0, gateway.Session.Requests);
        Assert.AreEqual(0, gateway.EnumerateCount);
    }

    [TestMethod]
    public async Task Breathing_EmitsTwoMorphActionsAndNeverWritesASavedSlot()
    {
        var gateway = FakeHidGateway.WithOneEndpoint(34);
        await new G15HidBacklightDevice(gateway).ApplyAsync(BacklightSettings.CreateDefault() with
        { Effect = LightingEffect.Breathing, EffectSpeed = 3, UniformColor = new(255, 0, 0) });
        var action = gateway.Session.Requests.Single(r => r[1] == 0x24);
        CollectionAssert.AreEqual(new byte[] { 3, 36, 2, 3, 232, 0, 100, 255, 0, 0,
            2, 3, 232, 0, 100, 0, 0, 0 }, action[..18]);
        Assert.HasCount(5, gateway.Session.Requests);
        Assert.IsFalse(gateway.Session.Requests.Any(r => r[1] == 0x21 && r[5] == 0x61));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Chase_AllZonesHaveEqualLengthAndExactlyOneLitPhase(bool reverse)
    {
        var gateway = FakeHidGateway.WithOneEndpoint(34);
        await new G15HidBacklightDevice(gateway).ApplyAsync(BacklightSettings.CreateDefault() with
        { Effect = LightingEffect.Chase, ReverseDirection = reverse, UniformColor = new(255, 0, 0) });
        Assert.HasCount(15, gateway.Session.Requests);
        for (var zone = 0; zone < 4; zone++)
        {
            var first = gateway.Session.Requests[2 + zone * 3];
            var last = gateway.Session.Requests[3 + zone * 3];
            byte[] reds = [first[7], first[15], first[23], last[7]];
            Assert.AreEqual(1, reds.Count(red => red != 0));
            Assert.AreEqual(255, reds[reverse ? 3 - zone : zone]);
        }
    }

    [TestMethod]
    public async Task SaveStartup_UsesOnlySlot61AndSetsDefaultsAfterSaving()
    {
        var gateway = FakeHidGateway.WithOneEndpoint(34);
        await new G15HidBacklightDevice(gateway).SaveStartupAsync(BacklightSettings.CreateDefault());
        var commands = gateway.Session.Requests.Where(r => r[1] == 0x21).ToArray();
        CollectionAssert.AreEqual(new byte[] { 4, 1, 2, 6, 7 }, commands.Select(r => r[3]).ToArray());
        Assert.IsTrue(commands.All(r => r[4] == 0 && r[5] == 0x61));
    }

    [TestMethod]
    public async Task SaveStartup_StableControlEchoWithZeroSaveStatusCanSetPointers()
    {
        var gateway = FakeHidGateway.WithEndpoint(0, 34, 34);
        gateway.Session.ResponsePolicy = HidResponsePolicy.OutputInputAcknowledgement;
        gateway.Session.ResponseFactory = request =>
        {
            if (request[1] == 0x21) return (byte[])request.Clone();
            var response = new byte[33];
            response[0] = 3;
            response[1] = request[1];
            return response;
        };
        await new G15HidBacklightDevice(gateway).SaveStartupAsync(BacklightSettings.CreateDefault());
        CollectionAssert.AreEqual(new byte[] { 4, 1, 2, 6, 7 }, gateway.Session.Requests
            .Where(r => r[1] == 0x21).Select(r => r[3]).ToArray());
    }

    [TestMethod]
    public async Task SaveStartup_SaveFailureDoesNotChangeDefaultOrStartupPointers()
    {
        var gateway = FakeHidGateway.WithOneEndpoint(34);
        gateway.Session.ResponseFactory = request =>
        {
            var response = new byte[33];
            response[0] = 3;
            response[1] = request[1];
            if (request[1] == 0x21 && request[3] == 2) response[6] = 1;
            return response;
        };
        await Assert.ThrowsExactlyAsync<BacklightDeviceException>(() =>
            new G15HidBacklightDevice(gateway).SaveStartupAsync(BacklightSettings.CreateDefault()));
        Assert.IsFalse(gateway.Session.Requests.Any(r => r[1] == 0x21 && r[3] is 6 or 7));
    }

    [TestMethod]
    [DataRow(LightingMode.Uniform)]
    [DataRow(LightingMode.PerZone)]
    public async Task ApplyAsync_Disabled_OnlyDimsWithoutChangingColors(LightingMode mode)
    {
        var gateway = FakeHidGateway.WithOneEndpoint(34);
        await new G15HidBacklightDevice(gateway).ApplyAsync(
            BacklightSettings.CreateDefault() with { IsEnabled = false, Mode = mode });
        Assert.HasCount(1, gateway.Session.Requests);
        CollectionAssert.AreEqual(new byte[] { 3, 0x26, 100, 0, 4, 0, 1, 2, 3 },
            gateway.Session.Requests[0][..9]);
    }

    [TestMethod]
    public async Task ApplyAsync_PerZone_PlaysCompleteUnsavedStaticSequenceThenBrightness()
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

        Assert.HasCount(11, gateway.Session.Requests);
        CollectionAssert.AreEqual(new byte[] { 3, 0x21, 0, 1, 255, 255 },
            gateway.Session.Requests[0][..6]);
        var expectedColors = new[]
        {
            new byte[] { 1, 2, 3 },
            new byte[] { 4, 5, 6 },
            new byte[] { 7, 8, 9 },
            new byte[] { 10, 11, 12 }
        };
        for (var index = 0; index < expectedColors.Length; index++)
        {
            CollectionAssert.AreEqual(
                expectedColors[index],
                gateway.Session.Requests[2 + index * 2][7..10]);
            CollectionAssert.AreEqual(new byte[] { 3, 0x23, 1, 0, 1, (byte)index },
                gateway.Session.Requests[1 + index * 2][..6]);
            Assert.AreEqual(0x24, gateway.Session.Requests[2 + index * 2][1]);
        }

        CollectionAssert.AreEqual(new byte[] { 3, 0x21, 0, 3, 0, 255 },
            gateway.Session.Requests[9][..6]);
        Assert.AreEqual(0x26, gateway.Session.Requests[10][1]);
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

        Assert.HasCount(5, gateway.Session.Requests);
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
        gateway.Session.ResponsePolicy = HidResponsePolicy.OutputInputAcknowledgement;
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

        Assert.HasCount(5, gateway.Session.Requests);
    }

    [TestMethod]
    public async Task ApplyAsync_OutputInputSession_RejectsExactEchoAndStopsSequence()
    {
        var gateway = FakeHidGateway.WithEndpoint(
            featureReportLength: 0,
            inputReportLength: 34,
            outputReportLength: 34);
        gateway.Session.ResponsePolicy = HidResponsePolicy.OutputInputAcknowledgement;
        gateway.Session.ResponseFactory = request => [.. request];
        var device = new G15HidBacklightDevice(gateway);

        var error = await Assert.ThrowsExactlyAsync<BacklightDeviceException>(
            () => device.ApplyAsync(BacklightSettings.CreateDefault()));

        Assert.AreEqual(DeviceErrorKind.InvalidResponse, error.Kind);
        Assert.HasCount(2, gateway.Session.Requests);
    }

    [TestMethod]
    public async Task ApplyAsync_RejectsRuntimePlaybackFailureStatus()
    {
        var gateway = FakeHidGateway.WithEndpoint(
            featureReportLength: 0,
            inputReportLength: 34,
            outputReportLength: 34);
        gateway.Session.ResponsePolicy = HidResponsePolicy.OutputInputAcknowledgement;
        gateway.Session.ResponseFactory = request =>
        {
            var response = new byte[33];
            response[0] = 0x03;
            response[1] = request[1];
            if (request[1] == 0x21 && request[3] == 3)
            {
                response[4] = 0xFF;
            }

            return response;
        };

        var error = await Assert.ThrowsExactlyAsync<BacklightDeviceException>(() =>
            new G15HidBacklightDevice(gateway).ApplyAsync(BacklightSettings.CreateDefault()));

        Assert.AreEqual(DeviceErrorKind.InvalidResponse, error.Kind);
        Assert.HasCount(4, gateway.Session.Requests);
        Assert.AreEqual(0x21, gateway.Session.Requests[^1][1]);
        Assert.AreEqual(3, gateway.Session.Requests[^1][3]);
    }

    [TestMethod]
    public async Task ApplyAsync_OutputInputSession_RejectsAcknowledgementForDifferentCommand()
    {
        var gateway = FakeHidGateway.WithOneEndpoint(34);
        gateway.Session.ResponsePolicy = HidResponsePolicy.OutputInputAcknowledgement;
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
    public async Task ApplyAsync_WhenDimmingTransferFails_MapsFailureAfterStaticSequence()
    {
        var gateway = FakeHidGateway.WithOneEndpoint(34);
        gateway.Session.ThrowOnExchangeCall = 11;
        var device = new G15HidBacklightDevice(gateway);
        var settings = BacklightSettings.CreateDefault() with { Mode = LightingMode.PerZone };

        var error = await Assert.ThrowsExactlyAsync<BacklightDeviceException>(
            () => device.ApplyAsync(settings));

        Assert.AreEqual(DeviceErrorKind.TransferFailed, error.Kind);
        Assert.HasCount(11, gateway.Session.Requests);
        Assert.AreEqual(0x26, gateway.Session.Requests[10][1]);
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
        public byte[] ExchangeStartupProfile(byte[] protocolPayload) => Exchange(protocolPayload);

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
