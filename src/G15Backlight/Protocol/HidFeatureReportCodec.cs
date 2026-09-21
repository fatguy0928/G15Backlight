namespace G15Backlight.Protocol;

public static class HidFeatureReportCodec
{
    public const int FeatureReportLength = AlienFxPacketEncoder.ReportLength + 1;

    public static byte[] Wrap(byte[] protocolPayload)
    {
        ArgumentNullException.ThrowIfNull(protocolPayload);
        ValidateProtocolPayload(protocolPayload, requireWhitelistedCommand: true);

        var featureReport = new byte[FeatureReportLength];
        featureReport[0] = 0x00;
        Buffer.BlockCopy(protocolPayload, 0, featureReport, 1, protocolPayload.Length);
        return featureReport;
    }

    public static byte[] Unwrap(byte[] featureReport)
    {
        ArgumentNullException.ThrowIfNull(featureReport);
        if (featureReport.Length != FeatureReportLength)
        {
            throw new ArgumentException($"Feature Report must be exactly {FeatureReportLength} bytes.", nameof(featureReport));
        }

        if (featureReport[0] != 0x00)
        {
            throw new ArgumentException("Feature Report must use report ID 0.", nameof(featureReport));
        }

        var protocolPayload = new byte[AlienFxPacketEncoder.ReportLength];
        Buffer.BlockCopy(featureReport, 1, protocolPayload, 0, protocolPayload.Length);
        ValidateProtocolPayload(protocolPayload, requireWhitelistedCommand: false);
        return protocolPayload;
    }

    private static void ValidateProtocolPayload(
        byte[] protocolPayload,
        bool requireWhitelistedCommand)
    {
        if (protocolPayload.Length != AlienFxPacketEncoder.ReportLength)
        {
            throw new ArgumentException(
                $"AlienFX protocol payload must be exactly {AlienFxPacketEncoder.ReportLength} bytes.",
                nameof(protocolPayload));
        }

        if (protocolPayload[0] != 0x03)
        {
            throw new ArgumentException("AlienFX protocol payload must start with 0x03.", nameof(protocolPayload));
        }

        if (!requireWhitelistedCommand)
        {
            return;
        }

        if (protocolPayload[1] is not 0x26 and not 0x27)
        {
            throw new ArgumentException("Only color and brightness commands are allowed.", nameof(protocolPayload));
        }

        if (protocolPayload[1] == 0x26)
        {
            if (protocolPayload[2] > 100)
            {
                throw new ArgumentException("Dimming must be from 0 through 100.", nameof(protocolPayload));
            }

            ValidateZonesAndPadding(protocolPayload, countOffset: 3, zonesOffset: 5);
            return;
        }

        ValidateZonesAndPadding(protocolPayload, countOffset: 5, zonesOffset: 7);
    }

    private static void ValidateZonesAndPadding(
        byte[] protocolPayload,
        int countOffset,
        int zonesOffset)
    {
        if (protocolPayload[countOffset] != 0)
        {
            throw new ArgumentException("Zone count must use the supported one-byte range.", nameof(protocolPayload));
        }

        var zoneCount = protocolPayload[countOffset + 1];
        if (zoneCount is < 1 or > 4)
        {
            throw new ArgumentException("Zone count must be from 1 through 4.", nameof(protocolPayload));
        }

        Span<bool> seenZones = stackalloc bool[4];
        for (var index = 0; index < zoneCount; index++)
        {
            var zone = protocolPayload[zonesOffset + index];
            if (zone > 3 || seenZones[zone])
            {
                throw new ArgumentException("Zones must be unique values from 0 through 3.", nameof(protocolPayload));
            }

            seenZones[zone] = true;
        }

        for (var index = zonesOffset + zoneCount; index < protocolPayload.Length; index++)
        {
            if (protocolPayload[index] != 0)
            {
                throw new ArgumentException("Unused command bytes must be zero.", nameof(protocolPayload));
            }
        }
    }
}
