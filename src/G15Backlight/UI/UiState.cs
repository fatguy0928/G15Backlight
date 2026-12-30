using G15Backlight.Models;

namespace G15Backlight.UI;

public sealed record UiState(
    bool IsEnabled,
    LightingMode Mode,
    RgbColor UniformColor,
    RgbColor[] ZoneColors,
    int BrightnessPercent,
    LightingEffect Effect = LightingEffect.Static,
    int EffectSpeed = 3,
    bool ReverseDirection = false);
