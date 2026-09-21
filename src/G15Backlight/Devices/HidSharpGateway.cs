using G15Backlight.Protocol;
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
            var device = DeviceList.Local
                .GetHidDevices(endpoint.VendorId, endpoint.ProductId)
                .SingleOrDefault(candidate => string.Equals(
                    candidate.DevicePath,
                    endpoint.DevicePath,
                    StringComparison.OrdinalIgnoreCase));

            if (device is null)
            {
                throw new BacklightDeviceException(
                    DeviceErrorKind.BusyOrAccessDenied,
                    "无法打开键盘灯控制器。请关闭 AWCC、OpenRGB 或其他灯光程序后重试。");
            }

            var currentEndpoint = new HidEndpoint(
                device.DevicePath,
                device.VendorID,
                device.ProductID,
                device.GetMaxFeatureReportLength(),
                device.GetMaxInputReportLength(),
                device.GetMaxOutputReportLength());
            if (!endpoint.HasCompatibleReportLayout || !currentEndpoint.HasCompatibleReportLayout)
            {
                throw new BacklightDeviceException(
                    DeviceErrorKind.IncompatibleReportLength,
                    "控制器的 Feature Report 长度不兼容，未进行操作。");
            }

            if (!device.TryOpen(out var stream))
            {
                throw new BacklightDeviceException(
                    DeviceErrorKind.BusyOrAccessDenied,
                    "无法打开键盘灯控制器。请关闭 AWCC、OpenRGB 或其他灯光程序后重试。");
            }

            return new HidSharpSession(stream);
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

    private sealed class HidSharpSession : IHidSession
    {
        private readonly HidStream _stream;

        public HidSharpSession(HidStream stream)
        {
            _stream = stream;
        }

        public byte[] Exchange(byte[] protocolPayload)
        {
            try
            {
                var request = HidFeatureReportCodec.Wrap(protocolPayload);
                _stream.SetFeature(request);
                Thread.Sleep(TimeSpan.FromMilliseconds(60));

                var response = new byte[HidFeatureReportCodec.FeatureReportLength];
                response[0] = 0x00;
                _stream.GetFeature(response);
                return HidFeatureReportCodec.Unwrap(response);
            }
            catch (BacklightDeviceException)
            {
                throw;
            }
            catch (UnauthorizedAccessException exception)
            {
                throw new BacklightDeviceException(
                    DeviceErrorKind.AccessDenied,
                    "当前用户无权访问键盘灯控制器。",
                    exception);
            }
            catch (IOException exception)
            {
                throw new BacklightDeviceException(
                    DeviceErrorKind.TransferFailed,
                    "与键盘灯控制器通信失败。请关闭其他灯光软件后重试。",
                    exception);
            }
            catch (ArgumentException exception)
            {
                throw new BacklightDeviceException(
                    DeviceErrorKind.InvalidResponse,
                    "键盘灯控制器返回了无效响应。",
                    exception);
            }
        }

        public void Dispose() => _stream.Dispose();
    }
}
