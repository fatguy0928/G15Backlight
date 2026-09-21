using G15Backlight.Models;

namespace G15Backlight.Persistence;

public interface ISettingsStore
{
    Task<SettingsLoadResult> LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(
        BacklightSettings settings,
        CancellationToken cancellationToken = default);
}
