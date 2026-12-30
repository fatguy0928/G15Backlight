namespace G15Backlight.Models;

// Preview and controller use the same four timelines. Keep the controller's
// proven upper bound of four color stops per zone and two packets per series.
internal sealed class LightPattern
{
    private static readonly RgbColor[] Rainbow =
        [new(255, 44, 90), new(255, 179, 16), new(0, 240, 152), new(83, 75, 255)];
    private static readonly RgbColor[] Polar =
        [new(11, 28, 105), new(15, 228, 191), new(65, 130, 255), new(174, 65, 255)];

    public static bool UsesPalette(LightingEffect effect) =>
        effect is LightingEffect.Wave or LightingEffect.Spectrum or LightingEffect.Aurora;

    public static bool CanReverse(LightingEffect effect) =>
        effect is LightingEffect.Chase or LightingEffect.Wave or LightingEffect.Comet
            or LightingEffect.Aurora or LightingEffect.Spectrum;

    public static int HoldSeconds(int speed) => speed switch { 1 => 15, 2 => 8, 3 => 5, 4 => 3, _ => 2 };

    public ushort Duration { get; }
    public RgbColor[][] Zones { get; }
    public bool Together { get; }

    public LightPattern(BacklightSettings settings)
    {
        Duration = settings.EffectSpeed switch { 1 => 2500, 2 => 1500, 3 => 1000, 4 => 750, _ => 500 };
        Zones = Enumerable.Range(0, 4).Select(i => Stops(settings, i)).ToArray();
        Together = settings.Effect == LightingEffect.Spectrum ||
            (settings.Mode == LightingMode.Uniform && settings.Effect is
                LightingEffect.Static or LightingEffect.Breathing or LightingEffect.Heartbeat or LightingEffect.Reactive);
    }

    private static RgbColor[] Stops(BacklightSettings s, int zone)
    {
        var c = s.Mode == LightingMode.Uniform ? s.UniformColor : s.ZoneColors[zone];
        var position = s.ReverseDirection ? 3 - zone : zone;
        var inner = zone is 1 or 2;
        var dark = default(RgbColor);
        switch (s.Effect)
        {
            case LightingEffect.Static:
            case LightingEffect.Reactive: return [c];
            case LightingEffect.Breathing: return [c, dark];
            case LightingEffect.Heartbeat: return [c, Scale(c, 12), Scale(c, 62), dark];
            case LightingEffect.Ripple: return inner ? [c, Scale(c, 30), dark, dark] : [dark, c, Scale(c, 30), dark];
            case LightingEffect.Alternate: return zone % 2 == 0 ? [c, dark] : [dark, c];
            case LightingEffect.Bounce: return zone switch
            {
                0 => [c, dark, dark, dark],
                3 => [dark, dark, c, dark],
                1 => [Scale(c, 30), c, dark, c],
                _ => [dark, c, Scale(c, 30), c]
            };
            case LightingEffect.Chase:
            case LightingEffect.Comet:
                var stops = new RgbColor[4];
                stops[position] = c;
                if (s.Effect == LightingEffect.Comet)
                {
                    stops[(position + 1) % 4] = Scale(c, 45);
                    stops[(position + 2) % 4] = Scale(c, 12);
                }
                return stops;
            case LightingEffect.Spectrum:
            case LightingEffect.Wave:
            case LightingEffect.Aurora:
                var palette = s.Effect == LightingEffect.Aurora ? Polar : Rainbow;
                var start = s.Effect == LightingEffect.Spectrum ? 0 : zone;
                var direction = s.ReverseDirection ? 1 : -1;
                return Enumerable.Range(0, 4).Select(i => palette[(start + direction * i + 4) % 4]).ToArray();
            default: throw new ArgumentOutOfRangeException(nameof(s));
        }
    }

    public static RgbColor Scale(RgbColor c, int percent) => new((byte)(c.Red * percent / 100),
        (byte)(c.Green * percent / 100), (byte)(c.Blue * percent / 100));

    public RgbColor Sample(int zone, long elapsedMs)
    {
        var frames = Zones[zone];
        var index = (int)(elapsedMs / Duration % frames.Length);
        var fraction = elapsedMs % Duration / (double)Duration;
        var a = frames[index];
        var b = frames[(index + 1) % frames.Length];
        byte Mix(byte x, byte y) => (byte)Math.Round(x + (y - x) * fraction);
        return new(Mix(a.Red, b.Red), Mix(a.Green, b.Green), Mix(a.Blue, b.Blue));
    }
}
