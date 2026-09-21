namespace G15Backlight.Devices;

public sealed record HidEndpoint(
    string DevicePath,
    int VendorId,
    int ProductId,
    int MaxFeatureReportLength);
