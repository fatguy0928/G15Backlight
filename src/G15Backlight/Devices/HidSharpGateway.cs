using HidSharp;

namespace G15Backlight.Devices;

public sealed class HidSharpGateway : IHidGateway
{
    public IReadOnlyList<HidEndpoint> Enumerate(int vendorId, int productId) =>
        DeviceList.Local
            .GetHidDevices(vendorId, productId)
            .Select(device => new HidEndpoint(
                device.DevicePath,
                device.VendorID,
                device.ProductID,
                device.GetMaxFeatureReportLength(),
                device.GetMaxInputReportLength(),
                device.GetMaxOutputReportLength()))
            .ToArray();

    public IHidSession Open(HidEndpoint endpoint)
    {
        ArgumentNullException.ThrowIfNull(endpoint);

        try
        {
            if (endpoint.VendorId != G15HidBacklightDevice.VendorId ||
                endpoint.ProductId != G15HidBacklightDevice.ProductId)
            {
                throw new BacklightDeviceException(
                    DeviceErrorKind.NotFound,
                    "拒绝打开非 G15 5511 键盘灯控制器。");
            }

            var devices = DeviceList.Local
                .GetHidDevices(
                    G15HidBacklightDevice.VendorId,
                    G15HidBacklightDevice.ProductId)
                .ToArray();
            var currentEndpoints = devices.Select(ToEndpoint).ToArray();
            var currentEndpoint = HidOpenPolicy.SelectForOpen(endpoint, currentEndpoints);
            var device = devices[0];

            var transportKind = HidReportTransportSelector.Select(currentEndpoint);
            IHidReportTransport transport;
            if (transportKind == HidReportTransportKind.OutputInputControl)
            {
                transport = WindowsOutputInputControlTransport.Open(currentEndpoint.DevicePath);
            }
            else
            {
                if (!device.TryOpen(out var stream))
                {
                    throw new BacklightDeviceException(
                        DeviceErrorKind.BusyOrAccessDenied,
                        "无法打开键盘灯控制器。请关闭 AWCC、OpenRGB 或其他灯光程序后重试。");
                }

                transport = new HidSharpFeatureReportTransport(stream);
            }

            return new HidReportSession(
                transport,
                transportKind == HidReportTransportKind.OutputInputControl
                    ? HidResponsePolicy.OutputInputEchoOrMatchingCommand
                    : HidResponsePolicy.FeatureNonEcho);
        }
        catch (BacklightDeviceException)
        {
            throw;
        }
        catch (UnauthorizedAccessException exception)
        {
            throw new BacklightDeviceException(
                DeviceErrorKind.AccessDenied,
                "当前用户无权打开键盘灯控制器。",
                exception);
        }
        catch (IOException exception)
        {
            throw new BacklightDeviceException(
                DeviceErrorKind.BusyOrAccessDenied,
                "无法打开键盘灯控制器。请关闭 AWCC、OpenRGB 或其他灯光程序后重试。",
                exception);
        }
    }

    private static HidEndpoint ToEndpoint(HidDevice device) => new(
        device.DevicePath,
        device.VendorID,
        device.ProductID,
        device.GetMaxFeatureReportLength(),
        device.GetMaxInputReportLength(),
        device.GetMaxOutputReportLength());

}
