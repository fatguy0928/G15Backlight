using G15Backlight.Models;

namespace G15Backlight.Application;

public sealed record OperationResult(bool Success, string UserMessage)
{
    public static OperationResult Successful(string userMessage) => new(true, userMessage);

    public static OperationResult Failed(string userMessage) => new(false, userMessage);
}

public sealed record InitializationResult(
    BacklightSettings Settings,
    bool DeviceReady,
    string UserMessage);
