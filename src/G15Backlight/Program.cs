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
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        var identity = System.Security.Principal.WindowsIdentity.GetCurrent().User?.Value ?? Environment.UserName;
        using var showWindow = new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\G15Backlight.Show.{identity}");
        using var instance = new Mutex(true, $@"Local\G15Backlight.Instance.{identity}", out var firstInstance);
        if (!firstInstance)
        {
            if (!args.Contains("--background")) showWindow.Set();
            return;
        }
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
        using var form = new MainForm(coordinator, monitor, args.Contains("--background"));
        var registration = ThreadPool.RegisterWaitForSingleObject(showWindow, (_, _) =>
        {
            try { if (form.IsHandleCreated && !form.IsDisposed) form.BeginInvoke(form.ShowSettings); }
            catch (InvalidOperationException) { }
        }, null, Timeout.Infinite, executeOnlyOnce: false);
        try { System.Windows.Forms.Application.Run(form); }
        finally { registration.Unregister(null); instance.ReleaseMutex(); }
    }
}
