using G15Backlight.Application;
using G15Backlight.Devices;
using G15Backlight.Logging;
using G15Backlight.Models;
using G15Backlight.Persistence;

namespace G15Backlight.Tests.Application;

[TestClass]
public sealed class BacklightCoordinatorTests
{
    [TestMethod]
    [DataRow(LightingEffect.Static)]
    [DataRow(LightingEffect.Breathing)]
    [DataRow(LightingEffect.Chase)]
    public async Task ToggleOn_UnchangedProgramRestoresBrightnessWithoutRebuilding(LightingEffect effect)
    {
        using var fixture = CoordinatorFixture.FirstLaunch();
        var settings = BacklightSettings.CreateDefault() with { Effect = effect };
        await fixture.Coordinator.ApplyAsync(settings);
        await fixture.Coordinator.ApplyAsync(settings with { IsEnabled = false }, preferBrightnessOnly: true);
        fixture.Device.ResetCounts();
        var result = await fixture.Coordinator.ApplyAsync(settings with { BrightnessPercent = 67 }, preferBrightnessOnly: true);
        Assert.IsTrue(result.Success);
        Assert.IsTrue(result.AppliedEnabled);
        Assert.AreEqual(0, fixture.Device.ApplyCount);
        CollectionAssert.AreEqual(new[] { 67 }, fixture.Device.BrightnessRequests);
        Assert.AreEqual(67, fixture.Store.SavedSettings!.BrightnessPercent);
    }

    [TestMethod]
    public async Task ToggleOn_UnknownProgramUsesFullApply()
    {
        using var fixture = CoordinatorFixture.FirstLaunch();
        await fixture.Coordinator.ApplyAsync(BacklightSettings.CreateDefault(), preferBrightnessOnly: true);
        Assert.AreEqual(1, fixture.Device.ApplyCount);
        Assert.HasCount(0, fixture.Device.BrightnessRequests);
    }

    [TestMethod]
    [DataRow("color")]
    [DataRow("zone")]
    [DataRow("effect")]
    [DataRow("speed")]
    [DataRow("direction")]
    public async Task ToggleOn_ChangedProgramMustBeRebuilt(string change)
    {
        using var fixture = CoordinatorFixture.FirstLaunch();
        var settings = BacklightSettings.CreateDefault() with { Mode = LightingMode.PerZone };
        await fixture.Coordinator.ApplyAsync(settings);
        var changed = change switch
        {
            "color" => settings with { Mode = LightingMode.Uniform, UniformColor = new(255, 0, 0) },
            "zone" => settings with { ZoneColors = [new(255, 0, 0), default, default, default] },
            "effect" => settings with { Effect = LightingEffect.Breathing },
            "speed" => settings with { EffectSpeed = 5 },
            _ => settings with { ReverseDirection = true }
        };
        await fixture.Coordinator.ApplyAsync(changed with { IsEnabled = false }, preferBrightnessOnly: true);
        fixture.Device.ResetCounts();
        await fixture.Coordinator.ApplyAsync(changed, preferBrightnessOnly: true);
        Assert.AreEqual(1, fixture.Device.ApplyCount);
        Assert.HasCount(0, fixture.Device.BrightnessRequests);
    }

    [TestMethod]
    public async Task ResumeWhileOff_InvalidatesTheOldProgramBeforeNextOn()
    {
        using var fixture = CoordinatorFixture.FirstLaunch();
        var settings = BacklightSettings.CreateDefault();
        await fixture.Coordinator.ApplyAsync(settings);
        await fixture.Coordinator.ApplyAsync(settings with { IsEnabled = false });
        fixture.Delay.Release();
        await fixture.Coordinator.RestoreAfterResumeAsync();
        fixture.Device.ResetCounts();
        await fixture.Coordinator.ApplyAsync(settings, preferBrightnessOnly: true);
        Assert.AreEqual(1, fixture.Device.ApplyCount);
        Assert.HasCount(0, fixture.Device.BrightnessRequests);
    }

    [TestMethod]
    public async Task FastBrightnessFailure_DoesNotRetryAndForcesNextOnToRebuild()
    {
        using var fixture = CoordinatorFixture.WithPersistedSettings();
        await fixture.Coordinator.InitializeAsync();
        fixture.Device.FailureKind = DeviceErrorKind.TransferFailed;
        var failed = await fixture.Coordinator.ApplyAsync(BacklightSettings.CreateDefault(), preferBrightnessOnly: true);
        Assert.IsFalse(failed.Success);
        Assert.AreEqual(0, fixture.Store.SaveCount);
        Assert.HasCount(1, fixture.Device.BrightnessRequests);
        fixture.Device.FailureKind = null;
        fixture.Device.ResetCounts();
        await fixture.Coordinator.ApplyAsync(BacklightSettings.CreateDefault(), preferBrightnessOnly: true);
        Assert.AreEqual(1, fixture.Device.ApplyCount);
    }

    [TestMethod]
    public async Task ManualApply_RebuildsEvenWhenProgramMatches()
    {
        using var fixture = CoordinatorFixture.WithPersistedSettings();
        await fixture.Coordinator.InitializeAsync();
        fixture.Device.ResetCounts();
        await fixture.Coordinator.ApplyAsync(BacklightSettings.CreateDefault());
        Assert.AreEqual(1, fixture.Device.ApplyCount);
        Assert.HasCount(0, fixture.Device.BrightnessRequests);
    }

    [TestMethod]
    public async Task ResumePending_DoesNotUseFastOnDuringControllerRecovery()
    {
        using var fixture = CoordinatorFixture.WithPersistedSettings();
        await fixture.Coordinator.InitializeAsync();
        fixture.Device.ResetCounts();
        var resume = fixture.Coordinator.RestoreAfterResumeAsync();
        await fixture.Coordinator.ApplyAsync(BacklightSettings.CreateDefault(), preferBrightnessOnly: true);
        Assert.AreEqual(1, fixture.Device.ApplyCount);
        Assert.HasCount(0, fixture.Device.BrightnessRequests);
        fixture.Delay.Release();
        await resume;
    }

    [TestMethod]
    public async Task SaveFailure_KeepsKnownHardwareProgramForFastToggle()
    {
        using var fixture = CoordinatorFixture.FirstLaunch();
        fixture.Store.SaveException = new IOException("Simulated save failure");
        var settings = BacklightSettings.CreateDefault() with { UniformColor = new(255, 0, 0) };
        await fixture.Coordinator.ApplyAsync(settings);
        fixture.Store.SaveException = null;
        fixture.Device.ResetCounts();
        await fixture.Coordinator.ApplyAsync(settings, preferBrightnessOnly: true);
        Assert.AreEqual(0, fixture.Device.ApplyCount);
        CollectionAssert.AreEqual(new[] { 30 }, fixture.Device.BrightnessRequests);
    }

    [TestMethod]
    public async Task OrdinaryStartupApplyAndResume_NeverWriteStartupProfile()
    {
        using var fixture = CoordinatorFixture.WithPersistedSettings();
        await fixture.Coordinator.InitializeAsync();
        await fixture.Coordinator.ApplyAsync(BacklightSettings.CreateDefault() with { Effect = LightingEffect.Chase });
        fixture.Delay.Release();
        await fixture.Coordinator.RestoreAfterResumeAsync();
        Assert.AreEqual(0, fixture.Device.ProfileWriteCount);
    }

    [TestMethod]
    public async Task SaveStartup_SynchronizesRuntimeAndDiskWithoutRepeatedProfileWrites()
    {
        using var fixture = CoordinatorFixture.FirstLaunch();
        var result = await fixture.Coordinator.SaveStartupAsync(BacklightSettings.CreateDefault() with
        { Effect = LightingEffect.Breathing, EffectSpeed = 4 });
        Assert.IsTrue(result.Success);
        Assert.IsTrue(result.HardwareApplied);
        Assert.AreEqual(1, fixture.Device.ProfileWriteCount);
        Assert.AreEqual(1, fixture.Device.ApplyCount);
        Assert.AreEqual(LightingEffect.Breathing, fixture.Store.SavedSettings!.Effect);
        fixture.Delay.Release();
        await fixture.Coordinator.RestoreAfterResumeAsync();
        Assert.AreEqual(4, fixture.Device.AppliedSettings[^1].EffectSpeed);
        Assert.AreEqual(1, fixture.Device.ProfileWriteCount);
    }

    [TestMethod]
    public async Task SaveStartup_FailureDoesNotOverwriteDiskOrRetry()
    {
        using var fixture = CoordinatorFixture.FirstLaunch();
        fixture.Device.ProfileFailure = true;
        var result = await fixture.Coordinator.SaveStartupAsync(BacklightSettings.CreateDefault());
        Assert.IsFalse(result.Success);
        Assert.IsFalse(result.HardwareApplied);
        Assert.AreEqual(1, fixture.Device.ProfileWriteCount);
        Assert.AreEqual(0, fixture.Device.ApplyCount);
        Assert.AreEqual(0, fixture.Store.SaveCount);
    }

    [TestMethod]
    public async Task InitializeAsync_FirstLaunch_ProbesButDoesNotApply()
    {
        using var fixture = CoordinatorFixture.FirstLaunch();

        var result = await fixture.Coordinator.InitializeAsync();

        Assert.IsFalse(result.HardwareApplied);
        Assert.AreEqual(1, fixture.Device.ProbeCount);
        Assert.AreEqual(0, fixture.Device.ApplyCount);
    }

    [TestMethod]
    public async Task InitializeAsync_WithPersistedSettings_AppliesWithoutSavingAgain()
    {
        using var fixture = CoordinatorFixture.WithPersistedSettings();

        var result = await fixture.Coordinator.InitializeAsync();

        Assert.IsTrue(result.DeviceReady);
        Assert.IsTrue(result.HardwareApplied);
        Assert.AreEqual(1, fixture.Device.ApplyCount);
        Assert.AreEqual(0, fixture.Store.SaveCount);
    }

    [TestMethod]
    public async Task InitializeAsync_ProbeFailure_DoesNotConfirmHardwareState()
    {
        using var fixture = CoordinatorFixture.WithPersistedSettings();
        fixture.Device.ProbeFailureKind = DeviceErrorKind.NotFound;

        var result = await fixture.Coordinator.InitializeAsync();

        Assert.IsFalse(result.DeviceReady);
        Assert.IsFalse(result.HardwareApplied);
        Assert.AreEqual(0, fixture.Device.ApplyCount);
    }

    [TestMethod]
    public async Task InitializeAsync_RestoreFailure_DoesNotConfirmLoadedHardwareState()
    {
        using var fixture = CoordinatorFixture.WithPersistedSettings();
        fixture.Device.FailureKind = DeviceErrorKind.TransferFailed;

        var result = await fixture.Coordinator.InitializeAsync();

        Assert.IsFalse(result.DeviceReady);
        Assert.IsFalse(result.HardwareApplied);
        Assert.AreEqual(1, fixture.Device.ApplyCount);
        Assert.AreEqual(0, fixture.Store.SaveCount);
    }

    [TestMethod]
    public async Task ApplyAsync_DimmingFailure_DoesNotSaveNewSettings()
    {
        using var fixture = CoordinatorFixture.WithDeviceFailure(DeviceErrorKind.TransferFailed);

        var result = await fixture.Coordinator.ApplyAsync(
            BacklightSettings.CreateDefault() with { BrightnessPercent = 55 });

        Assert.IsFalse(result.Success);
        Assert.IsFalse(result.HardwareApplied);
        Assert.IsNull(result.AppliedEnabled);
        Assert.AreEqual(0, fixture.Store.SaveCount);
    }

    [TestMethod]
    public async Task RestoreAfterResumeAsync_CoalescesRepeatedNotifications()
    {
        using var fixture = CoordinatorFixture.WithPersistedSettings();
        await fixture.Coordinator.InitializeAsync();
        fixture.Device.ResetCounts();

        var first = fixture.Coordinator.RestoreAfterResumeAsync();
        var second = fixture.Coordinator.RestoreAfterResumeAsync();
        fixture.Delay.Release();
        await Task.WhenAll(first, second);

        Assert.IsFalse((await second).HardwareApplied);
        Assert.IsNull((await second).AppliedEnabled);
        Assert.IsTrue((await first).HardwareApplied);
        Assert.AreEqual(1, fixture.Device.ApplyCount);
        Assert.AreEqual(1, fixture.Device.MaximumConcurrentApplyCount);
    }

    [TestMethod]
    public async Task ApplyAsync_SavesOnlyAfterHardwareCompletes()
    {
        using var fixture = CoordinatorFixture.WithBlockedDevice();
        var pending = fixture.Coordinator.ApplyAsync(BacklightSettings.CreateDefault());

        Assert.AreEqual(0, fixture.Store.SaveCount);
        fixture.Device.Release();
        var result = await pending;

        Assert.IsTrue(result.HardwareApplied);
        Assert.IsTrue(result.AppliedEnabled);
        Assert.AreEqual(1, fixture.Store.SaveCount);
    }

    [TestMethod]
    public async Task UserApplyAndResume_NeverOverlapHardwareWrites()
    {
        using var fixture = CoordinatorFixture.FirstLaunch();
        await fixture.Coordinator.ApplyAsync(BacklightSettings.CreateDefault());
        fixture.Device.ResetCounts();
        fixture.Device.Block();

        var userApply = fixture.Coordinator.ApplyAsync(
            BacklightSettings.CreateDefault() with { BrightnessPercent = 65 });
        var resume = fixture.Coordinator.RestoreAfterResumeAsync();
        fixture.Delay.Release();
        await Task.Yield();
        fixture.Device.Release();
        await Task.WhenAll(userApply, resume);

        Assert.AreEqual(2, fixture.Device.ApplyCount);
        Assert.AreEqual(1, fixture.Device.MaximumConcurrentApplyCount);
    }

    [TestMethod]
    public async Task RestoreAfterResumeAsync_WithoutSavedSettings_DoesNotApply()
    {
        using var fixture = CoordinatorFixture.FirstLaunch();

        var pending = fixture.Coordinator.RestoreAfterResumeAsync();
        fixture.Delay.Release();
        var result = await pending;

        Assert.IsFalse(result.Success);
        Assert.AreEqual(0, fixture.Device.ApplyCount);
    }

    [TestMethod]
    public async Task ApplyAsync_WhenSaveFails_ResumeKeepsPreviousSuccessfulSettings()
    {
        using var fixture = CoordinatorFixture.WithPersistedSettings();
        await fixture.Coordinator.InitializeAsync();
        fixture.Device.ResetCounts();
        fixture.Store.SaveException = new IOException("Simulated save failure.");

        var applyResult = await fixture.Coordinator.ApplyAsync(
            BacklightSettings.CreateDefault() with { BrightnessPercent = 55 });
        fixture.Device.ResetCounts();
        var restore = fixture.Coordinator.RestoreAfterResumeAsync();
        fixture.Delay.Release();
        var restoreResult = await restore;

        Assert.IsFalse(applyResult.Success);
        Assert.IsTrue(applyResult.HardwareApplied);
        Assert.IsTrue(restoreResult.Success);
        Assert.IsTrue(restoreResult.HardwareApplied);
        Assert.HasCount(1, fixture.Device.AppliedSettings);
        Assert.AreEqual(30, fixture.Device.AppliedSettings[0].BrightnessPercent);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ApplyAsync_SaveFailureOrCancellation_ReportsAppliedHardware(bool cancelSave)
    {
        using var fixture = CoordinatorFixture.FirstLaunch();
        fixture.Store.SaveException = cancelSave
            ? new OperationCanceledException("Simulated save cancellation.")
            : new IOException("Simulated save failure.");

        var result = await fixture.Coordinator.ApplyAsync(
            BacklightSettings.CreateDefault() with { IsEnabled = false });

        Assert.IsFalse(result.Success);
        Assert.IsTrue(result.HardwareApplied);
        Assert.IsFalse(result.AppliedEnabled);
        Assert.AreEqual(1, fixture.Device.ApplyCount);
    }

    [TestMethod]
    public async Task ApplyAsync_CancelledDuringHardware_DoesNotReportAppliedHardware()
    {
        using var fixture = CoordinatorFixture.WithBlockedDevice();
        using var cancellation = new CancellationTokenSource();
        var pending = fixture.Coordinator.ApplyAsync(
            BacklightSettings.CreateDefault(), cancellation.Token);
        cancellation.Cancel();

        var result = await pending;

        Assert.IsFalse(result.Success);
        Assert.IsFalse(result.HardwareApplied);
        Assert.IsNull(result.AppliedEnabled);
        Assert.AreEqual(0, fixture.Store.SaveCount);
    }

    private sealed class CoordinatorFixture : IDisposable
    {
        private CoordinatorFixture(SettingsLoadResult loadResult)
        {
            Device = new FakeBacklightDevice();
            Store = new FakeSettingsStore(loadResult);
            Delay = new ControllableDelay();
            Logger = new FakeLogger();
            Coordinator = new BacklightCoordinator(Device, Store, Logger, Delay);
        }

        public BacklightCoordinator Coordinator { get; }

        public FakeBacklightDevice Device { get; }

        public FakeSettingsStore Store { get; }

        public ControllableDelay Delay { get; }

        public FakeLogger Logger { get; }

        public static CoordinatorFixture FirstLaunch() =>
            new(new SettingsLoadResult(BacklightSettings.CreateDefault(), false, null));

        public static CoordinatorFixture WithPersistedSettings() =>
            new(new SettingsLoadResult(BacklightSettings.CreateDefault(), true, null));

        public static CoordinatorFixture WithDeviceFailure(DeviceErrorKind kind)
        {
            var fixture = FirstLaunch();
            fixture.Device.FailureKind = kind;
            return fixture;
        }

        public static CoordinatorFixture WithBlockedDevice()
        {
            var fixture = FirstLaunch();
            fixture.Device.Block();
            return fixture;
        }

        public void Dispose() => Coordinator.Dispose();
    }

    private sealed class FakeBacklightDevice : IBacklightDevice, IStartupProfileDevice, IBacklightBrightnessDevice
    {
        public List<int> BrightnessRequests { get; } = [];
        public Task SetBrightnessAsync(int brightnessPercent, CancellationToken cancellationToken = default)
        {
            BrightnessRequests.Add(brightnessPercent);
            return FailureKind is { } kind
                ? Task.FromException(new BacklightDeviceException(kind, "Simulated dim failure")) : Task.CompletedTask;
        }
        public int ProfileWriteCount { get; private set; }
        public bool ProfileFailure { get; set; }
        public Task SaveStartupAsync(BacklightSettings settings, CancellationToken cancellationToken = default)
        {
            ProfileWriteCount++;
            return ProfileFailure ? Task.FromException(new IOException("Simulated profile failure")) : Task.CompletedTask;
        }
        private int _activeApplyCount;
        private int _applyCount;
        private int _maximumConcurrentApplyCount;
        private int _probeCount;
        private TaskCompletionSource? _blocker;

        public DeviceErrorKind? FailureKind { get; set; }

        public DeviceErrorKind? ProbeFailureKind { get; set; }

        public int ApplyCount => Volatile.Read(ref _applyCount);

        public int MaximumConcurrentApplyCount => Volatile.Read(ref _maximumConcurrentApplyCount);

        public int ProbeCount => Volatile.Read(ref _probeCount);

        public List<BacklightSettings> AppliedSettings { get; } = [];

        public DeviceProbeResult Probe()
        {
            Interlocked.Increment(ref _probeCount);
            if (ProbeFailureKind is { } kind)
            {
                return new DeviceProbeResult(false, kind, "模拟探测失败。");
            }

            return new DeviceProbeResult(true, null, "设备已就绪。");
        }

        public async Task ApplyAsync(
            BacklightSettings settings,
            CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _applyCount);
            AppliedSettings.Add(settings with { ZoneColors = [.. settings.ZoneColors] });
            var active = Interlocked.Increment(ref _activeApplyCount);
            UpdateMaximum(active);
            try
            {
                if (_blocker is not null)
                {
                    await _blocker.Task.WaitAsync(cancellationToken);
                }

                if (FailureKind is { } kind)
                {
                    throw new BacklightDeviceException(kind, "模拟设备失败。");
                }
            }
            finally
            {
                Interlocked.Decrement(ref _activeApplyCount);
            }
        }

        public void Block() =>
            _blocker = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Release() => _blocker?.TrySetResult();

        public void ResetCounts()
        {
            BrightnessRequests.Clear();
            Interlocked.Exchange(ref _applyCount, 0);
            Interlocked.Exchange(ref _maximumConcurrentApplyCount, 0);
            AppliedSettings.Clear();
        }

        private void UpdateMaximum(int candidate)
        {
            while (true)
            {
                var current = Volatile.Read(ref _maximumConcurrentApplyCount);
                if (candidate <= current ||
                    Interlocked.CompareExchange(
                        ref _maximumConcurrentApplyCount,
                        candidate,
                        current) == current)
                {
                    return;
                }
            }
        }
    }

    private sealed class FakeSettingsStore : ISettingsStore
    {
        private readonly SettingsLoadResult _loadResult;
        private int _saveCount;

        public FakeSettingsStore(SettingsLoadResult loadResult)
        {
            _loadResult = loadResult;
        }

        public int SaveCount => Volatile.Read(ref _saveCount);

        public BacklightSettings? SavedSettings { get; private set; }

        public Exception? SaveException { get; set; }

        public Task<SettingsLoadResult> LoadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(_loadResult);

        public Task SaveAsync(
            BacklightSettings settings,
            CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _saveCount);
            if (SaveException is not null)
            {
                return Task.FromException(SaveException);
            }

            SavedSettings = settings;
            return Task.CompletedTask;
        }
    }

    private sealed class ControllableDelay : IAsyncDelay
    {
        private readonly TaskCompletionSource _completion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken) =>
            _completion.Task.WaitAsync(cancellationToken);

        public void Release() => _completion.TrySetResult();
    }

    private sealed class FakeLogger : IAppLogger
    {
        public List<string> Events { get; } = [];

        public void Info(string eventName) => Events.Add(eventName);

        public void Error(string eventName, Exception exception) => Events.Add(eventName);
    }
}
