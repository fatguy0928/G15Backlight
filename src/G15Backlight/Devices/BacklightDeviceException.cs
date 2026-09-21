namespace G15Backlight.Devices;

public sealed class BacklightDeviceException : Exception
{
    public BacklightDeviceException(
        DeviceErrorKind kind,
        string userMessage,
        Exception? innerException = null)
        : base(userMessage, innerException)
    {
        Kind = kind;
    }

    public DeviceErrorKind Kind { get; }
}
