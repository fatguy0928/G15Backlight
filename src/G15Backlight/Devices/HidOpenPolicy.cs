namespace G15Backlight.Devices;

internal static class HidOpenPolicy
{
    public static HidEndpoint SelectForOpen(
        HidEndpoint requested,
        IReadOnlyList<HidEndpoint> currentEndpoints)
    {
        ArgumentNullException.ThrowIfNull(requested);
        ArgumentNullException.ThrowIfNull(currentEndpoints);

        if (requested.VendorId != G15HidBacklightDevice.VendorId ||
            requested.ProductId != G15HidBacklightDevice.ProductId)
        {
            throw new BacklightDeviceException(
                DeviceErrorKind.NotFound,
                "拒绝打开非 G15 5511 键盘灯控制器。");
        }

        if (currentEndpoints.Count == 0)
        {
            throw new BacklightDeviceException(
                DeviceErrorKind.NotFound,
                "先前检测到的键盘灯控制器已断开，未进行操作。");
        }

        if (currentEndpoints.Count != 1)
        {
            throw new BacklightDeviceException(
                DeviceErrorKind.MultipleDevices,
                "检测到多个匹配的键盘灯控制器，为安全起见未进行操作。");
        }

        var current = currentEndpoints[0];
        if (current.VendorId != G15HidBacklightDevice.VendorId ||
            current.ProductId != G15HidBacklightDevice.ProductId ||
            !string.Equals(
                requested.DevicePath,
                current.DevicePath,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new BacklightDeviceException(
                DeviceErrorKind.NotFound,
                "键盘灯控制器在打开前发生变化，未进行操作。");
        }

        if (!requested.HasCompatibleReportLayout ||
            !current.HasCompatibleReportLayout ||
            requested.MaxFeatureReportLength != current.MaxFeatureReportLength ||
            requested.MaxInputReportLength != current.MaxInputReportLength ||
            requested.MaxOutputReportLength != current.MaxOutputReportLength)
        {
            throw new BacklightDeviceException(
                DeviceErrorKind.IncompatibleReportLength,
                "控制器的报告布局不兼容或在打开前发生变化，未进行操作。");
        }

        return current;
    }
}
