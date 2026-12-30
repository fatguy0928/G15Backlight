namespace G15Backlight.Protocol;

public static class HidFeatureReportCodec
{
    public const int FeatureReportLength = AlienFxPacketEncoder.ReportLength + 1;

    public static byte[] Wrap(byte[] protocolPayload, bool allowStartupProfile = false)
    {
        ArgumentNullException.ThrowIfNull(protocolPayload);
        ValidateProtocolPayload(protocolPayload, requireWhitelistedCommand: true, allowStartupProfile);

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
        bool requireWhitelistedCommand,
        bool allowStartupProfile = false)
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

        if (protocolPayload[1] == 0x21)
        {
            var isRuntimeStart = protocolPayload[3] == 1 &&
                protocolPayload[4] == 0xFF && protocolPayload[5] == 0xFF;
            var isRuntimeFinishPlay = protocolPayload[3] == 3 &&
                protocolPayload[4] == 0x00 && protocolPayload[5] == 0xFF;
            var isSavedProfile = allowStartupProfile && protocolPayload[4] == 0 && protocolPayload[5] == 0x61 &&
                protocolPayload[3] is 1 or 2 or 4 or 6 or 7;
            if (protocolPayload[2] != 0 ||
                (!isRuntimeStart && !isRuntimeFinishPlay && !isSavedProfile))
            {
                throw new ArgumentException("Only runtime control or the dedicated startup slot is allowed.", nameof(protocolPayload));
            }

            ValidateZeroPadding(protocolPayload, 6);
            return;
        }

        if (protocolPayload[1] == 0x23)
        {
            if (protocolPayload[2] != 1)
            {
                throw new ArgumentException("Only a single static series is allowed.", nameof(protocolPayload));
            }

            ValidateZonesAndPadding(protocolPayload, countOffset: 3, zonesOffset: 5);
            return;
        }

        if (protocolPayload[1] == 0x24)
        {
            var count = 0;
            for (var offset = 2; offset < 26; offset += 8)
            {
                if (protocolPayload.AsSpan(offset, 8).SequenceEqual(new byte[8]))
                {
                    ValidateZeroPadding(protocolPayload, offset);
                    break;
                }
                var duration = (protocolPayload[offset + 1] << 8) | protocolPayload[offset + 2];
                if (protocolPayload[offset] is not (0 or 2) || duration is < 500 or > 2500 ||
                    protocolPayload[offset + 3] != 0 || protocolPayload[offset + 4] != 100)
                    throw new ArgumentException("Only bounded COLOR/MORPH actions are allowed.", nameof(protocolPayload));
                count++;
            }
            if (count == 0) throw new ArgumentException("At least one action is required.", nameof(protocolPayload));
            ValidateZeroPadding(protocolPayload, 26);
            return;
        }

        if (protocolPayload[1] is not 0x26 and not 0x27)
        {
            throw new ArgumentException("Command is outside the static lighting whitelist.", nameof(protocolPayload));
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

        ValidateZeroPadding(protocolPayload, zonesOffset + zoneCount);
    }

    private static void ValidateZeroPadding(byte[] protocolPayload, int offset)
    {
        for (var index = offset; index < protocolPayload.Length; index++)
        {
            if (protocolPayload[index] != 0)
            {
                throw new ArgumentException("Unused command bytes must be zero.", nameof(protocolPayload));
            }
        }
    }
}
