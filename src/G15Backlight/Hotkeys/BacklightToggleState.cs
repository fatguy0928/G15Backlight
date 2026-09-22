using G15Backlight.Application;
using G15Backlight.Models;

namespace G15Backlight.Hotkeys;

internal sealed class BacklightToggleState(bool? initialEnabled)
{
    private bool? _lastAppliedEnabled = initialEnabled;

    public BacklightSettings CreateToggleSettings(BacklightSettings draft) =>
        draft with { IsEnabled = _lastAppliedEnabled is not true };

    public bool? ObserveHardwareResult(OperationResult result)
    {
        if (result.HardwareApplied && result.AppliedEnabled is { } enabled)
        {
            _lastAppliedEnabled = enabled;
            return enabled;
        }

        return null;
    }
}
