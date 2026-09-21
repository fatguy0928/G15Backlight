using G15Backlight.Models;

namespace G15Backlight.Protocol;

public static class AlienFxPacketEncoder
{
    public const int ReportLength = 33;

    private static readonly HashSet<byte> AllowedZones = [0, 1, 2, 3];

    public static byte[] BuildSetColor(RgbColor color, IReadOnlyList<byte> zones)
    {
        ValidateZones(zones);
        var report = NewReport(0x27);
        report[2] = color.Red;
        report[3] = color.Green;
        report[4] = color.Blue;
        WriteCount(report, 5, zones.Count);
        CopyZones(report, 7, zones);
        return report;
    }

    public static byte[] BuildBrightness(int brightnessPercent, IReadOnlyList<byte> zones)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(brightnessPercent, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(brightnessPercent, 100);
        ValidateZones(zones);
        var report = NewReport(0x26);
        report[2] = checked((byte)(100 - brightnessPercent));
        WriteCount(report, 3, zones.Count);
        CopyZones(report, 5, zones);
        return report;
    }

    private static byte[] NewReport(byte command)
    {
        var report = new byte[ReportLength];
        report[0] = 0x03;
        report[1] = command;
        return report;
    }

    private static void ValidateZones(IReadOnlyList<byte> zones)
    {
        ArgumentNullException.ThrowIfNull(zones);
        if (zones.Count is < 1 or > 4 ||
            zones.Any(zone => !AllowedZones.Contains(zone)) ||
            zones.Distinct().Count() != zones.Count)
        {
            throw new ArgumentException("Zones must be unique values from 0 through 3.", nameof(zones));
        }
    }

    private static void WriteCount(byte[] report, int offset, int count)
    {
        report[offset] = 0;
        report[offset + 1] = checked((byte)count);
    }

    private static void CopyZones(byte[] report, int offset, IReadOnlyList<byte> zones)
    {
        for (var index = 0; index < zones.Count; index++)
        {
            report[offset + index] = zones[index];
        }
    }
}
