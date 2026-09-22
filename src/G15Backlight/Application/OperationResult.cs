using G15Backlight.Models;

namespace G15Backlight.Application;

public sealed record OperationResult(bool Success, string UserMessage)
{
    public bool HardwareApplied { get; init; }

    public bool? AppliedEnabled { get; init; }

    public static OperationResult Successful(string userMessage, bool? appliedEnabled = null) =>
        new(true, userMessage)
        {
            HardwareApplied = appliedEnabled.HasValue,
            AppliedEnabled = appliedEnabled
        };

    public static OperationResult Failed(string userMessage, bool? appliedEnabled = null) =>
        new(false, userMessage)
        {
            HardwareApplied = appliedEnabled.HasValue,
            AppliedEnabled = appliedEnabled
        };
}

public sealed record InitializationResult(
    BacklightSettings Settings,
    bool DeviceReady,
    string UserMessage)
{
    public bool HardwareApplied { get; init; }
}
