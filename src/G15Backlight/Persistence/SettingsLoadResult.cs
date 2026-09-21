using G15Backlight.Models;

namespace G15Backlight.Persistence;

public sealed record SettingsLoadResult(
    BacklightSettings Settings,
    bool HasPersistedSettings,
    string? Warning);
