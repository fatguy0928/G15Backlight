using System.Runtime.InteropServices;
using G15Backlight.Application;
using G15Backlight.Models;

namespace G15Backlight.UI;

// Subscribe only while the user has enabled this effect. WM_INPUT itself
// signals keyboard activity, so the application never requests the key data.
internal sealed class ReactiveLighting(BacklightCoordinator coordinator, Action<string> error) : IDisposable
{
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 100 };
    private int _generation;
    private bool _active, _lit, _sending;
    private long _until;
    private int _holdMs;

    public bool IsLit => _active && Environment.TickCount64 < _until;
    public bool Sending => _sending;

    public void Enable(nint handle, BacklightSettings current)
    {
        Stop();
        if (!current.IsEnabled || current.Effect != LightingEffect.Reactive || current.BrightnessPercent == 0)
            return;
        if (!Register(handle, 0x100))
        {
            error("无法启用按键唤醒，请重新应用或选择其他灯效。");
            return;
        }
        _active = true;
        _holdMs = LightPattern.HoldSeconds(current.EffectSpeed) * 1000;
        _timer.Tick += Tick;
    }

    public void Stop()
    {
        if (_active) Register(0, 1);
        _generation++;
        _active = _lit = false;
        _until = 0;
        _timer.Stop();
        _timer.Tick -= Tick;
    }

    public void Activity()
    {
        if (!_active) return;
        _until = Environment.TickCount64 + _holdMs;
        if (!_timer.Enabled) _timer.Start();
        Tick(null, EventArgs.Empty);
    }

    private async void Tick(object? sender, EventArgs e)
    {
        if (!_active || _sending) return;
        var desired = IsLit;
        if (_lit == desired)
        {
            if (!desired) _timer.Stop();
            return;
        }

        var generation = _generation;
        _sending = true;
        try
        {
            var ok = await coordinator.SetReactiveLightAsync(desired);
            if (generation != _generation) return;
            if (ok) _lit = desired;
            else
            {
                Stop();
                error("按键唤醒已暂停，点击应用重新连接键盘。");
            }
        }
        finally { _sending = false; }
    }

    public void Dispose()
    {
        Stop();
        _timer.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Device
    {
        public ushort Page, Usage;
        public uint Flags;
        public nint Target;
    }

    private static bool Register(nint target, uint flags)
    {
        var keyboard = new Device { Page = 1, Usage = 6, Flags = flags, Target = target };
        return RegisterRawInputDevices(ref keyboard, 1, (uint)Marshal.SizeOf<Device>());
    }

    [DllImport("user32.dll")]
    private static extern bool RegisterRawInputDevices(ref Device devices, uint count, uint size);
}
