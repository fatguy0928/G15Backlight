using G15Backlight.Application;
using G15Backlight.Hotkeys;
using G15Backlight.Models;
using G15Backlight.Power;
using System.Runtime.InteropServices;

namespace G15Backlight.UI;

public sealed partial class MainForm : Form
{
    private readonly BacklightCoordinator _coordinator;
    private readonly IPowerResumeMonitor _powerResumeMonitor;
    private readonly BacklightHotkeys _hotkeys = new();
    private readonly ReactiveLighting _reactive;
    private BacklightSettings? _active;
    private BacklightToggleState _toggleState = new(initialEnabled: null);
    private bool _applicationReady;
    private bool _closeRequested;
    private bool _confirming;
    private int _pendingOperationCount;
    private int _resourcesDisposed;
    private readonly bool _startInTray;
    private readonly StartupRegistration _startup = new(System.Windows.Forms.Application.ExecutablePath);
    private NotifyIcon _trayIcon = null!;
    private readonly Icon _applicationIcon;
    private ToolStripMenuItem _trayToggle = null!;

    public MainForm(BacklightCoordinator coordinator, IPowerResumeMonitor powerResumeMonitor, bool startInTray = false)
    {
        _coordinator = coordinator ?? throw new ArgumentNullException(nameof(coordinator));
        _powerResumeMonitor = powerResumeMonitor ?? throw new ArgumentNullException(nameof(powerResumeMonitor));
        _reactive = new ReactiveLighting(coordinator, message => Notify(message, true));
        _startInTray = startInTray;
        InitializeComponent();
        using (var stream = typeof(MainForm).Assembly.GetManifestResourceStream("G15Backlight.Assets.AppIcon.ico")
            ?? throw new InvalidOperationException("The application icon resource is missing."))
        using (var icon = new Icon(stream)) _applicationIcon = (Icon)icon.Clone();
        Icon = _applicationIcon;
        InitializeTray();
        if (startInTray) { Opacity = 0; ShowInTaskbar = false; }
        RefreshStartupState();
        _hotkeys.ToggleRequested += OnHotkeyToggleRequested;
        _powerResumeMonitor.Resumed += OnSystemResumed;
        RenderState(BacklightSettings.CreateDefault());
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);

    protected override void OnHandleCreated(EventArgs eventArgs)
    {
        base.OnHandleCreated(eventArgs);
        int dark = 1;
        _ = DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
        _hotkeys.Attach(Handle);
        _hotkeyStatus = (_hotkeys.FnRegistered ? "Fn + F5" : "Fn + F5 注册失败") +
            (_hotkeys.BackupRegistered ? "    /    Ctrl + Alt + F5    开关背光" : "    /    备用键注册失败");
        if (_active != null && _pendingOperationCount == 0) _reactive.Enable(Handle, _active);
    }

    protected override void OnHandleDestroyed(EventArgs eventArgs)
    {
        if (_resourcesDisposed == 0) _reactive.Stop();
        _hotkeys.Detach();
        base.OnHandleDestroyed(eventArgs);
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == 0x00FF && _applicationReady && !_closeRequested && _pendingOperationCount == 0)
            _reactive.Activity();
        if (_hotkeys.TryHandleMessage(message.Msg, message.WParam, message.LParam,
            _applicationReady && !_confirming && !_closeRequested && !IsDisposed && !Disposing,
            Volatile.Read(ref _pendingOperationCount) > 0))
        {
            message.Result = 0;
            return;
        }
        base.WndProc(ref message);
    }

    protected override async void OnShown(EventArgs eventArgs)
    {
        base.OnShown(eventArgs);
        if (_startInTray && !_applicationReady) Hide();
        if (_applicationReady) return;
        BeginUiOperation();
        try
        {
            var result = await _coordinator.InitializeAsync();
            if (IsDisposed) return;
            _toggleState = new BacklightToggleState(result.HardwareApplied ? result.Settings.IsEnabled : null);
            _connected = result.DeviceReady;
            _active = result.HardwareApplied ? result.Settings : null;
            RenderState(result.Settings);
            Notify(result.UserMessage, !result.DeviceReady);
        }
        catch (Exception) { Notify("初始化失败，请重新打开程序后重试。", true); }
        finally
        {
            _applicationReady = true;
            EndUiOperation();
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs eventArgs)
    {
        if (!_closeRequested && eventArgs.CloseReason == CloseReason.UserClosing)
        {
            eventArgs.Cancel = true;
            Hide();
            return;
        }
        if (eventArgs.CloseReason is CloseReason.WindowsShutDown or CloseReason.TaskManagerClosing)
        {
            base.OnFormClosing(eventArgs);
            return;
        }
        if (Volatile.Read(ref _pendingOperationCount) > 0)
        {
            eventArgs.Cancel = true;
            _closeRequested = true;
            Notify("正在完成当前操作，随后关闭…");
            return;
        }
        base.OnFormClosing(eventArgs);
    }

    protected override void OnFormClosed(FormClosedEventArgs eventArgs)
    {
        if (Interlocked.Exchange(ref _resourcesDisposed, 1) == 0)
        {
            _hotkeys.ToggleRequested -= OnHotkeyToggleRequested;
            _trayIcon.Visible = false;
            _trayIcon.ContextMenuStrip?.Dispose();
            _trayIcon.Dispose();
            Icon = null;
            _applicationIcon.Dispose();
            _tips.Dispose();
            _reactive.Dispose();
            _hotkeys.Dispose();
            _powerResumeMonitor.Resumed -= OnSystemResumed;
            _powerResumeMonitor.Dispose();
            if (_pendingOperationCount == 0 && !_reactive.Sending) _coordinator.Dispose();
        }
        base.OnFormClosed(eventArgs);
    }

    private async void OnHotkeyToggleRequested(object? sender, EventArgs eventArgs) =>
        await ApplyFromUiAsync(true);

    private async Task ApplyFromUiAsync(bool toggleEnabled)
    {
        if (!_applicationReady || _confirming || _closeRequested || _pendingOperationCount > 0) return;
        var settings = toggleEnabled ? _toggleState.CreateToggleSettings(_active ?? _draft) : _draft;
        if (toggleEnabled && settings.IsEnabled && settings.BrightnessPercent == 0)
            settings = settings with { BrightnessPercent = 30 };
        BeginUiOperation();
        try
        {
            var result = await _coordinator.ApplyAsync(settings, preferBrightnessOnly: toggleEnabled);
            if (IsDisposed) return;
            Observe(result, settings);
            if (result.HardwareApplied && toggleEnabled)
                RenderState(_draft with { IsEnabled = settings.IsEnabled,
                    BrightnessPercent = _draft.BrightnessPercent == 0 && settings.IsEnabled ? settings.BrightnessPercent : _draft.BrightnessPercent });
        }
        catch (Exception) { _active = null; Notify("无法应用当前设置，请重试。", true); }
        finally { EndUiOperation(); }
    }

    private void OnSystemResumed(object? sender, EventArgs eventArgs)
    {
        if (IsDisposed || !IsHandleCreated) return;
        try { BeginInvoke(new Action(RestoreAfterResumeFromUi)); }
        catch (InvalidOperationException) { }
    }

    private async void RestoreAfterResumeFromUi()
    {
        if (IsDisposed || _closeRequested || !_applicationReady || _restoring) return;
        _restoring = true;
        BeginUiOperation();
        try
        {
            var result = await _coordinator.RestoreAfterResumeAsync();
            if (!IsDisposed)
            {
                Observe(result, _coordinator.SavedSettings);
                if (result.AppliedEnabled is bool enabled) RenderState(_draft with { IsEnabled = enabled });
            }
        }
        finally { _restoring = false; EndUiOperation(); }
    }
    private bool _restoring;

    private void Edit(BacklightSettings settings)
    {
        RenderState(settings);
        Notify("正在预览，点击「应用更改」同步到键盘。");
    }

    private void RenderState(BacklightSettings state)
    {
        bool resized = _draft.Mode != state.Mode;
        _draft = state;
        _preview.ShowEffect(state);
        _brightness.Value = state.BrightnessPercent;
        _speed.Value = state.EffectSpeed;
        _speed.AccessibleName = state.Effect == LightingEffect.Reactive ? "熄灭时间" : "灯效速度";
        bool editable = !LightPattern.UsesPalette(state.Effect);
        _tips.SetToolTip(_preview, editable ? "点击键盘分区即可修改该区颜色。" : "此灯效使用内置配色。");
        _uniform.Visible = _split.Visible = editable;
        for (int i = 0; i < 4; i++)
        {
            bool uniform = state.Mode == LightingMode.Uniform;
            _swatches[i].Visible = editable && (!uniform || i == 0);
            var color = uniform ? state.UniformColor : state.ZoneColors[i];
            _swatches[i].AccessibleName = (uniform ? "统一颜色" : ZoneNames[i]) + " " + color.ToHex();
            _tips.SetToolTip(_swatches[i], _swatches[i].AccessibleName);
        }
        _reverse.Visible = LightPattern.CanReverse(state.Effect);
        if (resized) Arrange();
        UpdateAvailability();
        Invalidate(true);
    }

    private void ChooseColor(int zone)
    {
        if (!_applicationReady || _pendingOperationCount > 0 || LightPattern.UsesPalette(_draft.Effect)) return;
        bool uniform = _draft.Mode == LightingMode.Uniform;
        using var dialog = new ColorDialog
        {
            AllowFullOpen = true, AnyColor = true, FullOpen = true,
            Color = Ink.ColorOf(zone < 0 || uniform ? _draft.UniformColor : _draft.ZoneColors[zone])
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var c = new RgbColor(dialog.Color.R, dialog.Color.G, dialog.Color.B);
        if (zone < 0) Edit(_draft with { UniformColor = c });
        else
        {
            RgbColor[] zones = uniform ? Enumerable.Repeat(_draft.UniformColor, 4).ToArray() : [.. _draft.ZoneColors];
            zones[zone] = c;
            Edit(_draft with { Mode = LightingMode.PerZone, ZoneColors = zones });
        }
    }

    private void BeginUiOperation()
    {
        Interlocked.Increment(ref _pendingOperationCount);
        _preview.ShowEffect(_draft);
        _reactive.Stop();
        UpdateAvailability();
        Notify("正在同步到键盘…");
    }

    private void EndUiOperation()
    {
        if (Interlocked.Decrement(ref _pendingOperationCount) != 0 || IsDisposed || Disposing) return;
        UpdateAvailability();
        if (_closeRequested && IsHandleCreated) BeginInvoke(new Action(Close));
        else if (_active != null && IsHandleCreated) _reactive.Enable(Handle, _active);
    }

    private void UpdateAvailability()
    {
        bool ready = _applicationReady && _pendingOperationCount == 0 && !_closeRequested;
        foreach (var control in _editor) control.Enabled = ready;
        _trayToggle.Enabled = ready;
        _speed.Enabled = ready && _draft.Effect != LightingEffect.Static;
        _saveStartupButton.Enabled = ready && _draft.Effect != LightingEffect.Reactive;
        _tips.SetToolTip(_saveStartupButton, _draft.Effect == LightingEffect.Reactive
            ? "按键唤醒需要 Windows 运行" : "将当前预览写入键盘的开机灯效槽位");
        _applyButton.Invalidate();
    }

    private void Observe(OperationResult result, BacklightSettings? applied)
    {
        _toggleState.ObserveHardwareResult(result);
        _active = result.HardwareApplied ? applied : null;
        _connected = result.HardwareApplied;
        Notify(result.UserMessage, !result.Success);
    }

    private void Notify(string message, bool problem = false)
    {
        if (IsDisposed || _resourcesDisposed != 0) return;
        _notice = message;
        _problem = problem;
        Invalidate();
        if (problem && !Visible)
            _trayIcon.ShowBalloonTip(5000, "G15 键盘背光", message, ToolTipIcon.Warning);
        else if (problem && Visible && message.Length > 36)
            MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    public void ShowSettings()
    {
        if (_closeRequested || IsDisposed) return;
        Opacity = 1;
        ShowInTaskbar = true;
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    private void InitializeTray()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("打开设置", null, (_, _) => ShowSettings());
        _trayToggle = new ToolStripMenuItem("开关背光", null, async (_, _) => await ApplyFromUiAsync(true)) { Enabled = false };
        menu.Items.Add(_trayToggle);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("彻底退出（快捷键将停用）", null, (_, _) => { _closeRequested = true; Close(); });
        _trayIcon = new NotifyIcon { Icon = _applicationIcon, Text = "G15 键盘背光 — 双击打开设置",
            ContextMenuStrip = menu, Visible = true };
        _trayIcon.DoubleClick += (_, _) => ShowSettings();
    }


    private void RefreshStartupState()
    {
        try { _autoStart = _startup.IsEnabled(); }
        catch (Exception) { Notify("无法读取登录自启设置。", true); }
        _startupButton.Invalidate();
    }

    private void ToggleStartup()
    {
        try
        {
            _startup.SetEnabled(!_autoStart);
            RefreshStartupState();
            Notify(_autoStart ? "登录后自动在托盘运行。" : "登录自启已关闭。");
        }
        catch (Exception) { RefreshStartupState(); Notify("无法更改登录自启设置。", true); }
    }

    private async Task SaveStartupAsync()
    {
        if (!_applicationReady || _closeRequested || _pendingOperationCount > 0 ||
            _draft.Effect == LightingEffect.Reactive) return;
        var settings = _draft;
        var mode = settings.IsEnabled ? $"{StudioLibrary.Name(settings.Effect)} · {settings.BrightnessPercent}%" : "关闭背光";
        _confirming = true;
        try
        {
            if (MessageBox.Show(this,
                $"将「{mode}」保存为开机灯效？\n\n这会覆盖键盘原来的开机灯效，无法自动备份。请保持供电，写入期间勿关机。完全断电后是否保留需实机确认。",
                "保存开机灯效（实验功能）", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
        }
        finally { _confirming = false; }
        if (_pendingOperationCount > 0 || _closeRequested || settings != _draft) return;
        BeginUiOperation();
        try
        {
            var result = await _coordinator.SaveStartupAsync(settings);
            if (IsDisposed) return;
            Observe(result, settings);
            if (result.Success) Notify("已发送开机灯效，请在下次冷启动时确认。");
        }
        catch (Exception) { _active = null; Notify("保存开机灯效失败，请查看日志，勿连续重试。", true); }
        finally { EndUiOperation(); }
    }
}
