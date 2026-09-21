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

        if (requireWhitelistedCommand && protocolPayload[1] is not 0x26 and not 0x27)
        {
            throw new ArgumentException("Only color and brightness commands are allowed.", nameof(protocolPayload));
        }
    }
}
