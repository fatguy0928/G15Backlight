namespace G15Backlight.Models;

public sealed record BacklightSettings
{
    public const int CurrentVersion = 1;

    public int Version { get; init; } = CurrentVersion;

    public bool IsEnabled { get; init; } = true;

    public LightingMode Mode { get; init; } = LightingMode.Uniform;

    public RgbColor UniformColor { get; init; } = new(0, 120, 255);

    public RgbColor[] ZoneColors { get; init; } =
    [
        new(0, 120, 255),
        new(0, 120, 255),
        new(0, 120, 255),
        new(0, 120, 255)
    ];

    public int BrightnessPercent { get; init; } = 30;

    public static BacklightSettings CreateDefault() => new();

    public LightingEffect Effect { get; init; } = LightingEffect.Static;
    public int EffectSpeed { get; init; } = 3;
    public bool ReverseDirection { get; init; }

    public bool IsValid() =>
        Enum.IsDefined(Effect) && EffectSpeed is >= 1 and <= 5 &&
        Version == CurrentVersion &&
        Enum.IsDefined(Mode) &&
        ZoneColors is { Length: 4 } &&
        BrightnessPercent is >= 0 and <= 100;
}
