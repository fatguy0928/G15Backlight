using G15Backlight.Devices;

namespace G15Backlight.Tests.Devices;

[TestClass]
public sealed class HidOpenPolicyTests
{
    [TestMethod]
    public void SelectForOpen_RejectsCallerSuppliedIdsOutsideWhitelist()
    {
        var requested = TargetEndpoint() with { VendorId = 0x1234 };

        var error = Assert.ThrowsExactly<BacklightDeviceException>(
            () => HidOpenPolicy.SelectForOpen(requested, [TargetEndpoint()]));

        Assert.AreEqual(DeviceErrorKind.NotFound, error.Kind);
    }

    [TestMethod]
    public void SelectForOpen_RejectsNewlyAmbiguousEnumeration()
    {
        var requested = TargetEndpoint();

        var error = Assert.ThrowsExactly<BacklightDeviceException>(
            () => HidOpenPolicy.SelectForOpen(
                requested,
                [TargetEndpoint(), TargetEndpoint("second-path")]));

        Assert.AreEqual(DeviceErrorKind.MultipleDevices, error.Kind);
    }

    [TestMethod]
    public void SelectForOpen_RejectsChangedDevicePath()
    {
        var error = Assert.ThrowsExactly<BacklightDeviceException>(
            () => HidOpenPolicy.SelectForOpen(
                TargetEndpoint("selected-path"),
                [TargetEndpoint("replacement-path")]));

        Assert.AreEqual(DeviceErrorKind.NotFound, error.Kind);
    }

    [TestMethod]
    public void SelectForOpen_RejectsChangedReportLayout()
    {
        var requested = TargetEndpoint();
        var changed = TargetEndpoint() with
        {
            MaxFeatureReportLength = 0,
            MaxInputReportLength = 65,
            MaxOutputReportLength = 34
        };

        var error = Assert.ThrowsExactly<BacklightDeviceException>(
            () => HidOpenPolicy.SelectForOpen(requested, [changed]));

        Assert.AreEqual(DeviceErrorKind.IncompatibleReportLength, error.Kind);
    }

    [TestMethod]
    public void SelectForOpen_AcceptsTheSameUniqueWhitelistedEndpoint()
    {
        var requested = TargetEndpoint();
        var current = TargetEndpoint();

        var selected = HidOpenPolicy.SelectForOpen(requested, [current]);

        Assert.AreSame(current, selected);
    }

    private static HidEndpoint TargetEndpoint(string path = "target-path") =>
        new(path, 0x187C, 0x0550, 34, 34, 34);
}
