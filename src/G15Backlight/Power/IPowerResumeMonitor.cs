namespace G15Backlight.Power;

public interface IPowerResumeMonitor : IDisposable
{
    event EventHandler? Resumed;
}
