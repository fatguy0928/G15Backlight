namespace G15Backlight.Logging;

public interface IAppLogger
{
    void Info(string eventName);

    void Error(string eventName, Exception exception);
}
