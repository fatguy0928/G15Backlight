using G15Backlight.Models;

namespace G15Backlight.Devices;

public interface IStartupProfileDevice
{
    Task SaveStartupAsync(BacklightSettings settings, CancellationToken cancellationToken = default);
}
