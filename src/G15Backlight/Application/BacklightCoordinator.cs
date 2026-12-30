using G15Backlight.Devices;
using G15Backlight.Logging;
using G15Backlight.Models;
using G15Backlight.Persistence;

namespace G15Backlight.Application;

public sealed class BacklightCoordinator : IDisposable
{
    private readonly IBacklightDevice _device;
    private readonly ISettingsStore _settingsStore;
    private readonly IAppLogger _logger;
    private readonly IAsyncDelay _delay;
    private readonly SemaphoreSlim _operationGate = new(1, 1);

    private BacklightSettings? _lastSuccessfulSettings;
    // The program actually loaded into hardware, independent of on/off and disk-save success.
    private BacklightSettings? _knownRuntimeProgram;
    private bool _hasLastSuccessfulSettings;
    private int _resumePending;
    private int _disposed;

    internal BacklightSettings? SavedSettings =>
        _lastSuccessfulSettings is { } saved ? CopySettings(saved) : null;

    public BacklightCoordinator(
        IBacklightDevice device,
        ISettingsStore settingsStore,
        IAppLogger logger,
        IAsyncDelay delay)
    {
        _device = device ?? throw new ArgumentNullException(nameof(device));
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _delay = delay ?? throw new ArgumentNullException(nameof(delay));
    }

    public async Task<InitializationResult> InitializeAsync(
        CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        SettingsLoadResult loadResult;
        try
        {
            loadResult = await _settingsStore.LoadAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.Error("settings_load_failed", exception);
            loadResult = new SettingsLoadResult(
                BacklightSettings.CreateDefault(),
                false,
                "无法读取设置，已使用安全默认值。");
        }

        var settings = CopySettings(loadResult.Settings);
        if (loadResult.HasPersistedSettings)
        {
            _lastSuccessfulSettings = CopySettings(settings);
            _hasLastSuccessfulSettings = true;
        }

        var probe = _device.Probe();
        if (!probe.IsReady)
        {
            _logger.Info($"device_probe_{probe.Error?.ToString().ToLowerInvariant() ?? "failed"}");
            return new InitializationResult(
                settings,
                false,
                CombineMessages(loadResult.Warning, probe.UserMessage));
        }

        if (!loadResult.HasPersistedSettings)
        {
            _logger.Info("startup_no_persisted_settings");
            return new InitializationResult(
                settings,
                true,
                CombineMessages(loadResult.Warning, probe.UserMessage));
        }

        await _operationGate.WaitAsync(cancellationToken);
        try
        {
            await ApplyHardwareAsync(settings, preferBrightnessOnly: false, cancellationToken);
            _logger.Info("startup_restore_succeeded");
            return new InitializationResult(
                settings,
                true,
                CombineMessages(loadResult.Warning, "已恢复上次成功保存的背光设置。"))
            {
                HardwareApplied = true
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (BacklightDeviceException exception)
        {
            _logger.Error($"startup_restore_{exception.Kind.ToString().ToLowerInvariant()}", exception);
            return new InitializationResult(settings, false, exception.Message);
        }
        catch (Exception exception)
        {
            _logger.Error("startup_restore_failed", exception);
            return new InitializationResult(settings, false, "恢复背光设置失败，请查看日志后重试。");
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task<OperationResult> ApplyAsync(
        BacklightSettings settings,
        CancellationToken cancellationToken = default,
        bool preferBrightnessOnly = false)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.IsValid())
        {
            return OperationResult.Failed("设置无效，请检查亮度和四区颜色。");
        }

        var snapshot = CopySettings(settings);
        try
        {
            await _operationGate.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return OperationResult.Failed("操作已取消。");
        }

        var hardwareApplied = false;
        try
        {
            await ApplyHardwareAsync(snapshot, preferBrightnessOnly, cancellationToken);
            hardwareApplied = true;
            await _settingsStore.SaveAsync(snapshot, cancellationToken);
            _lastSuccessfulSettings = CopySettings(snapshot);
            _hasLastSuccessfulSettings = true;
            _logger.Info("apply_succeeded");
            return OperationResult.Successful("背光设置已应用并保存。", appliedEnabled: snapshot.IsEnabled);
        }
        catch (OperationCanceledException)
        {
            return hardwareApplied
                ? OperationResult.Failed("背光已改变，但设置保存已取消。", appliedEnabled: snapshot.IsEnabled)
                : OperationResult.Failed("操作已取消。");
        }
        catch (BacklightDeviceException exception) when (!hardwareApplied)
        {
            _logger.Error($"apply_{exception.Kind.ToString().ToLowerInvariant()}", exception);
            return OperationResult.Failed(exception.Message);
        }
        catch (Exception exception)
        {
            _logger.Error(hardwareApplied ? "settings_save_failed" : "apply_failed", exception);
            return hardwareApplied
                ? OperationResult.Failed("背光已改变，但设置无法保存；请检查本地应用数据目录权限。",
                    appliedEnabled: snapshot.IsEnabled)
                : OperationResult.Failed("应用键盘背光失败，请查看日志后重试。");
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task<OperationResult> RestoreAfterResumeAsync(
        CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        if (Interlocked.Exchange(ref _resumePending, 1) != 0)
        {
            return OperationResult.Successful("恢复操作已排队。");
        }

        try
        {
            await _delay.DelayAsync(TimeSpan.FromMilliseconds(1500), cancellationToken);
            return await RestoreLastSuccessfulUnderGateAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return OperationResult.Failed("恢复操作已取消。");
        }
        finally
        {
            Volatile.Write(ref _resumePending, 0);
        }
    }

    public async Task<OperationResult> SaveStartupAsync(BacklightSettings settings)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.Effect == LightingEffect.Reactive)
            return OperationResult.Failed("按键唤醒需要程序在 Windows 中运行，无法保存为开机灯效。");
        if (!settings.IsValid() || _device is not IStartupProfileDevice profileDevice)
            return OperationResult.Failed("当前设备不支持保存开机灯效。");
        var snapshot = CopySettings(settings);
        await _operationGate.WaitAsync();
        var profileWritten = false;
        var hardwareApplied = false;
        try
        {
            _knownRuntimeProgram = null;
            await profileDevice.SaveStartupAsync(snapshot);
            profileWritten = true;
            _logger.Info("startup_profile_write_completed_cold_boot_unverified");
            await ApplyHardwareAsync(snapshot, preferBrightnessOnly: false, CancellationToken.None);
            hardwareApplied = true;
            await _settingsStore.SaveAsync(snapshot);
            _lastSuccessfulSettings = CopySettings(snapshot);
            _hasLastSuccessfulSettings = true;
            return OperationResult.Successful("开机灯效指令已完成，当前与登录后灯效也已同步。请关机再开机，观察进入 Windows 前是否保持；断电保留仍待验证。",
                appliedEnabled: snapshot.IsEnabled);
        }
        catch (Exception exception)
        {
            var failureEvent = exception is BacklightDeviceException deviceFailure
                ? $"startup_profile_save_{deviceFailure.Kind.ToString().ToLowerInvariant()}"
                : "startup_profile_save_failed";
            _logger.Error(failureEvent, exception);
            return OperationResult.Failed(profileWritten
                ? "开机灯效指令已完成，但当前灯效或本地设置未同步成功；不要再次写开机槽位，可尝试普通“应用”。"
                : "保存开机灯效未完成，控制器可能已有部分改变。请勿连续重试；查看日志后再处理。",
                appliedEnabled: hardwareApplied ? snapshot.IsEnabled : null);
        }
        finally { _operationGate.Release(); }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _operationGate.Dispose();
        }
    }

    private async Task<OperationResult> RestoreLastSuccessfulUnderGateAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            await _operationGate.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return OperationResult.Failed("恢复操作已取消。");
        }

        try
        {
            // Sleep can remove controller state even when the saved setting is off.
            _knownRuntimeProgram = null;
            if (!_hasLastSuccessfulSettings || _lastSuccessfulSettings is null)
            {
                return OperationResult.Failed("没有可恢复的已保存设置。");
            }

            var snapshot = CopySettings(_lastSuccessfulSettings);
            await ApplyHardwareAsync(snapshot, preferBrightnessOnly: false, cancellationToken);
            _logger.Info("resume_restore_succeeded");
            return OperationResult.Successful("已恢复键盘背光。", appliedEnabled: snapshot.IsEnabled);
        }
        catch (OperationCanceledException)
        {
            return OperationResult.Failed("恢复操作已取消。");
        }
        catch (BacklightDeviceException exception)
        {
            _logger.Error($"resume_restore_{exception.Kind.ToString().ToLowerInvariant()}", exception);
            return OperationResult.Failed(exception.Message);
        }
        catch (Exception exception)
        {
            _logger.Error("resume_restore_failed", exception);
            return OperationResult.Failed("系统恢复后重新应用背光失败，请稍后手动点击“应用”。");
        }
        finally
        {
            _operationGate.Release();
        }
    }

    private async Task ApplyHardwareAsync(BacklightSettings settings, bool preferBrightnessOnly,
        CancellationToken cancellationToken)
    {
        var previousProgram = _knownRuntimeProgram;
        _knownRuntimeProgram = null; // Any uncertain/partial transfer invalidates the shortcut.
        if (preferBrightnessOnly && settings.IsEnabled && Volatile.Read(ref _resumePending) == 0 &&
            previousProgram is not null && SameProgram(previousProgram, settings) &&
            _device is IBacklightBrightnessDevice brightnessDevice)
        {
            await brightnessDevice.SetBrightnessAsync(
                settings.Effect == LightingEffect.Reactive ? 0 : settings.BrightnessPercent, cancellationToken);
            _logger.Info("toggle_brightness_only_succeeded");
        }
        else
        {
            await _device.ApplyAsync(settings, cancellationToken);
        }
        _knownRuntimeProgram = settings.IsEnabled ? CopySettings(settings) : previousProgram;
    }

    // Called only on light/dark transitions. Never persist transient brightness.
    internal async Task<bool> SetReactiveLightAsync(bool illuminated)
    {
        ThrowIfDisposed();
        await _operationGate.WaitAsync();
        try
        {
            if (_knownRuntimeProgram is not { Effect: LightingEffect.Reactive, IsEnabled: true } active ||
                _device is not IBacklightBrightnessDevice brightness) return false;
            await brightness.SetBrightnessAsync(illuminated ? active.BrightnessPercent : 0);
            return true;
        }
        catch (Exception exception)
        {
            _knownRuntimeProgram = null;
            _logger.Error("reactive_brightness_failed", exception);
            return false;
        }
        finally { _operationGate.Release(); }
    }

    private static bool SameProgram(BacklightSettings first, BacklightSettings second) =>
        first.Mode == second.Mode && first.Effect == second.Effect &&
        first.EffectSpeed == second.EffectSpeed && first.ReverseDirection == second.ReverseDirection &&
        (first.Mode == LightingMode.Uniform ? first.UniformColor == second.UniformColor :
            first.ZoneColors.SequenceEqual(second.ZoneColors));

    private static BacklightSettings CopySettings(BacklightSettings settings) =>
        settings with { ZoneColors = [.. settings.ZoneColors] };

    private static string CombineMessages(string? first, string second) =>
        string.IsNullOrWhiteSpace(first) ? second : $"{first} {second}";

    private void ThrowIfDisposed() =>
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
}
