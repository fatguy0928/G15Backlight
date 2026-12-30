using G15Backlight.Models;

namespace G15Backlight.UI;

public static class UiStateMapper
{
    public static BacklightSettings ToSettings(UiState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!Enum.IsDefined(state.Mode) || !Enum.IsDefined(state.Effect) || state.EffectSpeed is < 1 or > 5)
        {
            throw new ArgumentException("Unknown lighting mode.", nameof(state));
        }

        if (state.ZoneColors is not { Length: 4 })
        {
            throw new ArgumentException("Exactly four zone colors are required.", nameof(state));
        }

        if (state.BrightnessPercent is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(state),
                "Brightness must be from 0 through 100.");
        }

        return new BacklightSettings
        {
            Version = BacklightSettings.CurrentVersion,
            IsEnabled = state.IsEnabled,
            Mode = state.Mode,
            UniformColor = state.UniformColor,
            ZoneColors = [.. state.ZoneColors],
            BrightnessPercent = state.BrightnessPercent,
            Effect = state.Effect,
            EffectSpeed = state.EffectSpeed,
            ReverseDirection = state.ReverseDirection
        };
    }

    public static UiState FromSettings(BacklightSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.IsValid())
        {
            throw new ArgumentException("Backlight settings are invalid.", nameof(settings));
        }

        return new UiState(
            settings.IsEnabled,
            settings.Mode,
            settings.UniformColor,
            [.. settings.ZoneColors],
            settings.BrightnessPercent, settings.Effect, settings.EffectSpeed, settings.ReverseDirection);
    }
}
