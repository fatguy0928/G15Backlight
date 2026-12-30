using G15Backlight.Models;

namespace G15Backlight.Protocol;

public static class AlienFxPacketEncoder
{
    public const int ReportLength = 33;

    private static readonly HashSet<byte> AllowedZones = [0, 1, 2, 3];

    public static byte[] BuildBeginStatic() => BuildRuntimeControl(0x01, 0xFFFF);

    public static byte[] BuildPlayStatic() => BuildRuntimeControl(0x03, 0x00FF);

    // The single EEPROM slot used by OpenRGB for this controller family.
    // Never called by ordinary Apply, startup restore, resume or hotkeys.
    public static byte[] BuildSavedProfileControl(byte subcommand)
    {
        if (subcommand is not (1 or 2 or 4 or 6 or 7))
            throw new ArgumentOutOfRangeException(nameof(subcommand));
        return BuildRuntimeControl(subcommand, 0x0061);
    }

    public static byte[] BuildMorphActions(IReadOnlyList<RgbColor> colors, ushort duration)
    {
        ArgumentNullException.ThrowIfNull(colors);
        if (colors.Count is < 1 or > 3 || duration is < 500 or > 2500)
            throw new ArgumentException("Expected 1-3 actions with duration 500-2500 ms.");
        var report = NewReport(0x24);
        for (var i = 0; i < colors.Count; i++)
        {
            var offset = 2 + i * 8;
            report[offset] = 2;
            report[offset + 1] = (byte)(duration >> 8);
            report[offset + 2] = (byte)(duration & 255);
            report[offset + 4] = 100;
            report[offset + 5] = colors[i].Red;
            report[offset + 6] = colors[i].Green;
            report[offset + 7] = colors[i].Blue;
        }
        return report;
    }

    private static byte[] BuildRuntimeControl(byte subcommand, ushort animationId)
    {
        var report = NewReport(0x21);
        report[3] = subcommand;
        // Captured AWCC runtime flow starts at FFFF and finishes/plays as 00FF.
        // Neither identifier is a saved EEPROM/default animation slot.
        report[4] = checked((byte)(animationId >> 8));
        report[5] = checked((byte)(animationId & 0xFF));
        return report;
    }

    public static byte[] BuildSelectZones(IReadOnlyList<byte> zones)
    {
        ValidateZones(zones);
        var report = NewReport(0x23);
        report[2] = 1;
        WriteCount(report, 3, zones.Count);
        CopyZones(report, 5, zones);
        return report;
    }

    public static byte[] BuildStaticAction(RgbColor color)
    {
        var report = NewReport(0x24);
        // Captured static COLOR action: mode 0, duration 2000, tempo 100.
        report[3] = 0x07;
        report[4] = 0xD0;
        report[6] = 0x64;
        report[7] = color.Red;
        report[8] = color.Green;
        report[9] = color.Blue;
        return report;
    }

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
