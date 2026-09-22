using System.Runtime.InteropServices;

namespace G15Backlight.Hotkeys;

internal sealed class BacklightHotkeys : IDisposable
{
    private const int FnId = 1;
    private const int BackupId = 2;
    private const uint NoRepeat = 0x4000;
    private readonly IHotkeyRegistrar _registrar;
    private nint _window;
    private bool _disposed;

    public BacklightHotkeys() : this(new WindowsHotkeyRegistrar()) { }

    internal BacklightHotkeys(IHotkeyRegistrar registrar) =>
        _registrar = registrar ?? throw new ArgumentNullException(nameof(registrar));

    public event EventHandler? ToggleRequested;

    public bool FnRegistered { get; private set; }
    public int FnRegistrationError { get; private set; }
    public bool BackupRegistered { get; private set; }
    public int BackupRegistrationError { get; private set; }

    public void Attach(nint window)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (window == 0)
        {
            throw new ArgumentException("A window handle is required.", nameof(window));
        }

        Detach();
        _window = window;
        // Dell/AlienFX exposes its lighting key as F18 on supported keyboards.
        FnRegistrationError = _registrar.Register(window, FnId, NoRepeat, 0x81);
        FnRegistered = FnRegistrationError == 0;
        BackupRegistrationError = _registrar.Register(window, BackupId, NoRepeat | 3, 0x74);
        BackupRegistered = BackupRegistrationError == 0;
    }

    public bool TryHandleMessage(int message, nint id, nint data, bool ready, bool busy)
    {
        if (_disposed || _window == 0 || message != 0x0312)
        {
            return false;
        }

        var key = (uint)((data.ToInt64() >> 16) & 0xffff);
        var modifiers = (uint)(data.ToInt64() & 0xffff) & ~NoRepeat;
        var matches = id == FnId && FnRegistered && key == 0x81 && modifiers == 0 ||
            id == BackupId && BackupRegistered && key == 0x74 && modifiers == 3;
        if (!matches)
        {
            return false;
        }

        if (ready && !busy)
        {
            ToggleRequested?.Invoke(this, EventArgs.Empty);
        }

        return true;
    }

    public void Detach()
    {
        if (_window != 0)
        {
            if (FnRegistered)
            {
                _registrar.Unregister(_window, FnId);
            }

            if (BackupRegistered)
            {
                _registrar.Unregister(_window, BackupId);
            }
        }

        _window = 0;
        FnRegistered = false;
        BackupRegistered = false;
    }

    public void Dispose()
    {
        Detach();
        _disposed = true;
    }
}

internal interface IHotkeyRegistrar
{
    int Register(nint window, int id, uint modifiers, uint key);
    void Unregister(nint window, int id);
}

internal sealed class WindowsHotkeyRegistrar : IHotkeyRegistrar
{
    public int Register(nint window, int id, uint modifiers, uint key) =>
        RegisterHotKey(window, id, modifiers, key) ? 0 : Marshal.GetLastWin32Error();

    public void Unregister(nint window, int id) => UnregisterHotKey(window, id);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(nint window, int id);
}
