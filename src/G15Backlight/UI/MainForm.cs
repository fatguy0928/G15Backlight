using G15Backlight.Application;
using G15Backlight.Hotkeys;
using G15Backlight.Models;
using G15Backlight.Power;

namespace G15Backlight.UI;

public sealed partial class MainForm : Form
{
    private readonly BacklightCoordinator _coordinator;
    private readonly IPowerResumeMonitor _powerResumeMonitor;
    private readonly BacklightHotkeys _hotkeys = new();
    private BacklightToggleState _toggleState = new(initialEnabled: null);
    private bool _applicationReady;
    private bool _closeRequested;
    private int _pendingOperationCount;
    private int _resourcesDisposed;

    public MainForm(
        BacklightCoordinator coordinator,
        IPowerResumeMonitor powerResumeMonitor)
    {
        _coordinator = coordinator ?? throw new ArgumentNullException(nameof(coordinator));
        _powerResumeMonitor = powerResumeMonitor ??
            throw new ArgumentNullException(nameof(powerResumeMonitor));

        InitializeComponent();
        _hotkeys.ToggleRequested += OnHotkeyToggleRequested;
        _powerResumeMonitor.Resumed += OnSystemResumed;
        RenderState(UiStateMapper.FromSettings(BacklightSettings.CreateDefault()));
    }

    protected override void OnHandleCreated(EventArgs eventArgs)
    {
        base.OnHandleCreated(eventArgs);
        _hotkeys.Attach(Handle);
        var fnStatus = _hotkeys.FnRegistered
            ? "Fn 背光键监听已启用（需本机按键验证）"
            : $"Fn 背光键注册失败（Windows 错误 {_hotkeys.FnRegistrationError}）";
        var backupStatus = _hotkeys.BackupRegistered
            ? "备用 Ctrl+Alt+F5 已启用：开关背光并保存当前设置。"
            : $"备用 Ctrl+Alt+F5 注册失败（Windows 错误 {_hotkeys.BackupRegistrationError}）。";
        _hotkeyStatusLabel.Text = $"{fnStatus}。\n{backupStatus}";
        _hotkeyStatusLabel.ForeColor = _hotkeys.FnRegistered && _hotkeys.BackupRegistered
            ? Color.DimGray : Color.DarkRed;
    }

    protected override void OnHandleDestroyed(EventArgs eventArgs)
    {
        _hotkeys.Detach();
        base.OnHandleDestroyed(eventArgs);
    }

    protected override void WndProc(ref Message message)
    {
        if (_hotkeys.TryHandleMessage(message.Msg, message.WParam, message.LParam,
            _applicationReady && !_closeRequested && !IsDisposed && !Disposing,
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
        if (_applicationReady)
        {
            return;
        }

        BeginUiOperation();
        try
        {
            var result = await _coordinator.InitializeAsync();
            _toggleState = new BacklightToggleState(
                result.HardwareApplied ? result.Settings.IsEnabled : null);
            RenderState(UiStateMapper.FromSettings(result.Settings));
            _deviceStatusLabel.Text = result.UserMessage;
            _deviceStatusLabel.ForeColor = result.DeviceReady ? Color.DarkGreen : Color.DarkRed;
            _operationStatusLabel.Text = result.DeviceReady
                ? "修改后的设置需点击“应用”；已保存设置会在启动或唤醒后自动恢复。"
                : "请按提示处理后点击“应用”重试。";
            _operationStatusLabel.ForeColor = result.DeviceReady ? Color.DimGray : Color.DarkRed;
        }
        catch (Exception)
        {
            _deviceStatusLabel.Text = "初始化失败，请重新打开程序后重试。";
            _deviceStatusLabel.ForeColor = Color.DarkRed;
        }
        finally
        {
            _applicationReady = true;
            EndUiOperation();
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs eventArgs)
    {
        if (Volatile.Read(ref _pendingOperationCount) > 0)
        {
            eventArgs.Cancel = true;
            _closeRequested = true;
            _operationStatusLabel.Text = "正在完成当前操作，随后关闭…";
            _operationStatusLabel.ForeColor = Color.DimGray;
            return;
        }

        base.OnFormClosing(eventArgs);
    }

    protected override void OnFormClosed(FormClosedEventArgs eventArgs)
    {
        if (Interlocked.Exchange(ref _resourcesDisposed, 1) == 0)
        {
            _hotkeys.ToggleRequested -= OnHotkeyToggleRequested;
            _hotkeys.Dispose();
            _powerResumeMonitor.Resumed -= OnSystemResumed;
            _powerResumeMonitor.Dispose();
            _coordinator.Dispose();
        }

        base.OnFormClosed(eventArgs);
    }

    private async void OnApplyClicked(object? sender, EventArgs eventArgs)
    {
        await ApplyFromUiAsync(toggleEnabled: false);
    }

    private async void OnHotkeyToggleRequested(object? sender, EventArgs eventArgs)
    {
        await ApplyFromUiAsync(toggleEnabled: true);
    }

    private async Task ApplyFromUiAsync(bool toggleEnabled)
    {
        BeginUiOperation();
        try
        {
            var settings = UiStateMapper.ToSettings(ReadState());
            if (toggleEnabled)
            {
                settings = _toggleState.CreateToggleSettings(settings);
            }

            var result = await _coordinator.ApplyAsync(settings);
            SynchronizeAppliedState(result);
            ShowOperationResult(result);
        }
        catch (Exception)
        {
            ShowOperationResult(OperationResult.Failed("无法应用当前设置，请检查输入后重试。"));
        }
        finally
        {
            EndUiOperation();
        }
    }

    private void OnSystemResumed(object? sender, EventArgs eventArgs)
    {
        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }

        try
        {
            BeginInvoke(new Action(RestoreAfterResumeFromUi));
        }
        catch (InvalidOperationException)
        {
            // The window is closing; no UI callback should be queued.
        }
    }

    private async void RestoreAfterResumeFromUi()
    {
        if (IsDisposed)
        {
            return;
        }

        BeginUiOperation();
        try
        {
            var result = await _coordinator.RestoreAfterResumeAsync();
            SynchronizeAppliedState(result);
            ShowOperationResult(result);
        }
        finally
        {
            EndUiOperation();
        }
    }

    private UiState ReadState() => new(
        _enabledCheckBox.Checked,
        _perZoneModeRadio.Checked ? LightingMode.PerZone : LightingMode.Uniform,
        ToRgbColor(_uniformColorButton.BackColor),
        _zoneColorButtons.Select(button => ToRgbColor(button.BackColor)).ToArray(),
        _brightnessTrackBar.Value);

    private void RenderState(UiState state)
    {
        _enabledCheckBox.Checked = state.IsEnabled;
        _uniformModeRadio.Checked = state.Mode == LightingMode.Uniform;
        _perZoneModeRadio.Checked = state.Mode == LightingMode.PerZone;
        SetButtonColor(_uniformColorButton, state.UniformColor);
        for (var index = 0; index < _zoneColorButtons.Length; index++)
        {
            SetButtonColor(_zoneColorButtons[index], state.ZoneColors[index]);
        }

        _brightnessTrackBar.Value = state.BrightnessPercent;
        _brightnessValueLabel.Text = $"{state.BrightnessPercent}%";
        UpdateModeControls();
    }

    private void ChooseColor(Button button)
    {
        using var dialog = new ColorDialog
        {
            AllowFullOpen = true,
            AnyColor = true,
            Color = button.BackColor,
            FullOpen = true
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            SetButtonColor(button, ToRgbColor(dialog.Color));
        }
    }

    private void UpdateModeControls()
    {
        _uniformColorButton.Enabled = _uniformModeRadio.Checked;
        foreach (var button in _zoneColorButtons)
        {
            button.Enabled = _perZoneModeRadio.Checked;
        }
    }

    private void BeginUiOperation()
    {
        Interlocked.Increment(ref _pendingOperationCount);
        _applyButton.Enabled = false;
    }

    private void EndUiOperation()
    {
        if (Interlocked.Decrement(ref _pendingOperationCount) == 0)
        {
            _applyButton.Enabled = _applicationReady;
            if (_closeRequested && IsHandleCreated && !IsDisposed)
            {
                BeginInvoke(new Action(Close));
            }
        }
    }

    private void SynchronizeAppliedState(OperationResult result)
    {
        if (_toggleState.ObserveHardwareResult(result) is { } enabled)
        {
            _enabledCheckBox.Checked = enabled;
            _deviceStatusLabel.Text = "键盘灯控制器通信正常。";
            _deviceStatusLabel.ForeColor = Color.DarkGreen;
        }
    }

    private void ShowOperationResult(OperationResult result)
    {
        _operationStatusLabel.Text = result.UserMessage;
        _operationStatusLabel.ForeColor = result.Success ? Color.DarkGreen : Color.DarkRed;
    }

    private static RgbColor ToRgbColor(Color color) =>
        new(color.R, color.G, color.B);

    private static void SetButtonColor(Button button, RgbColor color)
    {
        button.BackColor = Color.FromArgb(color.Red, color.Green, color.Blue);
        button.ForeColor = color.Red * 299 + color.Green * 587 + color.Blue * 114 >= 128000
            ? Color.Black
            : Color.White;
        button.Text = color.ToHex();
    }
}
