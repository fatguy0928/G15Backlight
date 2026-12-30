namespace G15Backlight.Devices;

public interface IBacklightBrightnessDevice
{
    Task SetBrightnessAsync(int brightnessPercent, CancellationToken cancellationToken = default);
}
