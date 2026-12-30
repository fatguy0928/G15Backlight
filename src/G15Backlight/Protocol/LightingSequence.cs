using G15Backlight.Models;

namespace G15Backlight.Protocol;

internal static class LightingSequence
{
    public static IEnumerable<byte[]> Build(BacklightSettings settings, int colorPercent = 100)
    {
        if (!settings.IsValid()) throw new ArgumentException("Invalid settings.", nameof(settings));
        var pattern = new LightPattern(settings);
        for (byte zone = 0; zone < (pattern.Together ? 1 : 4); zone++)
        {
            yield return AlienFxPacketEncoder.BuildSelectZones(pattern.Together ? [0, 1, 2, 3] : [zone]);
            var colors = pattern.Zones[zone].Select(c => LightPattern.Scale(c, colorPercent)).ToArray();
            if (colors.Length == 1) yield return AlienFxPacketEncoder.BuildStaticAction(colors[0]);
            else foreach (var group in colors.Chunk(3))
                yield return AlienFxPacketEncoder.BuildMorphActions(group, pattern.Duration);
        }
    }
}
