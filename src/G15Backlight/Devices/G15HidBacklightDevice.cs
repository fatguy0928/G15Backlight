using G15Backlight.Models;
using G15Backlight.Protocol;

namespace G15Backlight.Devices;

public sealed class G15HidBacklightDevice : IBacklightDevice
{
    public const int VendorId = 0x187C;
    public const int ProductId = 0x0550;

    private static readonly byte[] AllZones = [0, 1, 2, 3];
    private readonly IHidGateway _gateway;

    public G15HidBacklightDevice(IHidGateway gateway)
    {
        _gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
    }

    public DeviceProbeResult Probe()
    {
        return ResolveEndpoint().Result;
    }

    public Task ApplyAsync(
        BacklightSettings settings,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.IsValid())
        {
            throw new ArgumentException("Backlight settings are invalid.", nameof(settings));
        }

        var snapshot = settings with { ZoneColors = [.. settings.ZoneColors] };
        return Task.Run(() => Apply(snapshot, cancellationToken), cancellationToken);
    }

    private void Apply(BacklightSettings settings, CancellationToken cancellationToken)
    {
        var resolution = ResolveEndpoint();
        if (!resolution.Result.IsReady || resolution.Endpoint is null)
        {
            throw new BacklightDeviceException(
                resolution.Result.Error ?? DeviceErrorKind.TransferFailed,
                resolution.Result.UserMessage);
        }

        var reports = BuildReports(settings);

        IHidSession session;
        try
        {
            session = _gateway.Open(resolution.Endpoint);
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

        using (session)
        {
            foreach (var report in reports)
            {
                cancellationToken.ThrowIfCancellationRequested();
                byte[] response;
                try
                {
                    response = session.Exchange(report);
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

                var isEchoResponse = response.SequenceEqual(report);
                var isRuntimeFinishPlay = report[1] == 0x21 && report[3] == 3;
                var isValidResponse = response.Length == AlienFxPacketEncoder.ReportLength &&
                    response[0] == 0x03 &&
                    (!isRuntimeFinishPlay || response[4] == 0) &&
                    (session.ResponsePolicy switch
                    {
                        HidResponsePolicy.FeatureNonEcho => !isEchoResponse,
                        HidResponsePolicy.OutputInputAcknowledgement =>
                            (report[1] == 0x21 || !isEchoResponse) && response[1] == report[1],
                        _ => false
                    });
                if (!isValidResponse)
                {
                    throw new BacklightDeviceException(
                        DeviceErrorKind.InvalidResponse,
                        "键盘灯控制器返回了无效响应。");
                }
            }
        }

    }

    private (DeviceProbeResult Result, HidEndpoint? Endpoint) ResolveEndpoint()
    {
        try
        {
            var endpoints = _gateway.Enumerate(VendorId, ProductId);
            DeviceProbeResult result = endpoints.Count switch
            {
                0 => new(false, DeviceErrorKind.NotFound,
                    "未检测到受支持的键盘灯控制器（187C:0550）。"),
                > 1 => new(false, DeviceErrorKind.MultipleDevices,
                    "检测到多个匹配的键盘灯控制器，为安全起见未进行操作。"),
                _ when endpoints[0].VendorId != VendorId || endpoints[0].ProductId != ProductId =>
                    new(false, DeviceErrorKind.NotFound,
                        "未检测到受支持的键盘灯控制器（187C:0550）。"),
                _ when !endpoints[0].HasCompatibleReportLayout =>
                    new(false, DeviceErrorKind.IncompatibleReportLength,
                        "控制器的 Feature Report 长度不兼容，未进行操作。"),
                _ => new(true, null, "已检测到兼容的键盘灯控制器。")
            };
            return (result, result.IsReady ? endpoints[0] : null);
        }
        catch (UnauthorizedAccessException exception)
        {
            return (new DeviceProbeResult(false, DeviceErrorKind.AccessDenied,
                $"当前用户无权访问键盘灯控制器：{exception.GetType().Name}。"), null);
        }
        catch (IOException exception)
        {
            return (new DeviceProbeResult(false, DeviceErrorKind.TransferFailed,
                $"读取键盘灯控制器信息失败：{exception.GetType().Name}。"), null);
        }
    }

    private static List<byte[]> BuildReports(BacklightSettings settings)
    {
        if (!settings.IsEnabled)
        {
            return [AlienFxPacketEncoder.BuildBrightness(0, AllZones)];
        }

        var reports = new List<byte[]>(capacity: 11)
        {
            AlienFxPacketEncoder.BuildBeginStatic()
        };
        if (settings.Mode == LightingMode.Uniform)
        {
            reports.Add(AlienFxPacketEncoder.BuildSelectZones(AllZones));
            reports.Add(AlienFxPacketEncoder.BuildStaticAction(settings.UniformColor));
        }
        else
        {
            for (byte zone = 0; zone < settings.ZoneColors.Length; zone++)
            {
                reports.Add(AlienFxPacketEncoder.BuildSelectZones([zone]));
                reports.Add(AlienFxPacketEncoder.BuildStaticAction(settings.ZoneColors[zone]));
            }
        }

        reports.Add(AlienFxPacketEncoder.BuildPlayStatic());
        var brightness = settings.IsEnabled ? settings.BrightnessPercent : 0;
        reports.Add(AlienFxPacketEncoder.BuildBrightness(brightness, AllZones));
        return reports;
    }
}
