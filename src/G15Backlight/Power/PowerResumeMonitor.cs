using Microsoft.Win32;

namespace G15Backlight.Power;

public sealed class PowerResumeMonitor : IPowerResumeMonitor
{
    private int _disposed;

    public PowerResumeMonitor()
    {
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
    }

    public event EventHandler? Resumed;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        }
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs eventArgs)
    {
        if (eventArgs.Mode == PowerModes.Resume)
        {
            Resumed?.Invoke(this, EventArgs.Empty);
        }
    }
}
