namespace G15Backlight.Devices;

public enum DeviceErrorKind
{
    NotFound,
    MultipleDevices,
    IncompatibleReportLength,
    AccessDenied,
    BusyOrAccessDenied,
    TransferFailed,
    SendFailed,
    ReceiveFailed,
    InvalidResponse
}
