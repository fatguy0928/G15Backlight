using G15Backlight.Application;
using G15Backlight.Devices;
using G15Backlight.Logging;
using G15Backlight.Persistence;
using G15Backlight.Power;
using G15Backlight.UI;

namespace G15Backlight;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        var appData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "G15Backlight");
        var logger = new RollingFileLogger(Path.Combine(appData, "logs"));
        var store = new JsonSettingsStore(Path.Combine(appData, "settings.json"));
        var gateway = new HidSharpGateway();
        var device = new G15HidBacklightDevice(gateway);
        var coordinator = new BacklightCoordinator(
            device,
            store,
            logger,
            new SystemDelay());
        var monitor = new PowerResumeMonitor();
        System.Windows.Forms.Application.Run(new MainForm(coordinator, monitor));
    }
}
