using G15Backlight.Models;

namespace G15Backlight.Devices;

public sealed record DeviceProbeResult(
    bool IsReady,
    DeviceErrorKind? Error,
    string UserMessage);

public interface IBacklightDevice
{
    DeviceProbeResult Probe();

    Task ApplyAsync(
        BacklightSettings settings,
        CancellationToken cancellationToken = default);
}
