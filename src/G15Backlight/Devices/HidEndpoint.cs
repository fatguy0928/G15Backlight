namespace G15Backlight.Devices;

public sealed record HidEndpoint(
    string DevicePath,
    int VendorId,
    int ProductId,
    int MaxFeatureReportLength,
    int MaxInputReportLength = 0,
    int MaxOutputReportLength = 0)
{
    public bool HasCompatibleReportLayout =>
        MaxFeatureReportLength == 34 ||
        (MaxFeatureReportLength == 0 &&
         MaxInputReportLength == 34 &&
         MaxOutputReportLength == 34);
}
