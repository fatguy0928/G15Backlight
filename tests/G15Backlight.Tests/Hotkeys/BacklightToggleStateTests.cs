using G15Backlight.Application;
using G15Backlight.Hotkeys;
using G15Backlight.Models;

namespace G15Backlight.Tests.Hotkeys;

[TestClass]
public sealed class BacklightToggleStateTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void UnknownInitialState_FirstShortcutEnablesRegardlessOfDraft(bool draftEnabled)
    {
        var state = new BacklightToggleState(initialEnabled: null);
        var draft = BacklightSettings.CreateDefault() with { IsEnabled = draftEnabled };

        Assert.IsTrue(state.CreateToggleSettings(draft).IsEnabled);
    }

    [TestMethod]
    public void UnknownInitialState_ConfirmedEnableMakesNextShortcutDisable()
    {
        var state = new BacklightToggleState(initialEnabled: null);
        state.ObserveHardwareResult(OperationResult.Successful("applied", appliedEnabled: true));

        Assert.IsFalse(state.CreateToggleSettings(BacklightSettings.CreateDefault()).IsEnabled);
    }

    [TestMethod]
    public void UnknownInitialState_FailedEnableKeepsNextShortcutTargetEnabled()
    {
        var state = new BacklightToggleState(initialEnabled: null);
        state.ObserveHardwareResult(OperationResult.Failed("device failed"));

        Assert.IsTrue(state.CreateToggleSettings(BacklightSettings.CreateDefault()).IsEnabled);
    }

    [TestMethod]
    public void Toggle_IgnoresUnappliedCheckboxDraft_PreservingOtherDraftSettings()
    {
        var state = new BacklightToggleState(initialEnabled: true);
        var draft = BacklightSettings.CreateDefault() with
        {
            IsEnabled = false,
            BrightnessPercent = 65,
            UniformColor = new RgbColor(255, 0, 0)
        };

        var requested = state.CreateToggleSettings(draft);

        Assert.IsFalse(requested.IsEnabled);
        Assert.AreEqual(65, requested.BrightnessPercent);
        Assert.AreEqual(new RgbColor(255, 0, 0), requested.UniformColor);
        Assert.IsFalse(draft.IsEnabled);
    }

    [TestMethod]
    public void SuccessfulApply_AdvancesToggleBaseline_EvenWhenDraftStillDiffers()
    {
        var state = new BacklightToggleState(initialEnabled: true);
        state.ObserveHardwareResult(
            OperationResult.Successful("saved") with { HardwareApplied = true, AppliedEnabled = false });

        var requested = state.CreateToggleSettings(BacklightSettings.CreateDefault());

        Assert.IsTrue(requested.IsEnabled);
    }

    [TestMethod]
    public void FailedApply_DoesNotAdvanceBaseline_AndNextHotkeyRetriesSameTarget()
    {
        var state = new BacklightToggleState(initialEnabled: false);
        var requested = state.CreateToggleSettings(BacklightSettings.CreateDefault());
        state.ObserveHardwareResult(OperationResult.Failed("device failed"));

        var retry = state.CreateToggleSettings(BacklightSettings.CreateDefault());

        Assert.IsTrue(requested.IsEnabled);
        Assert.IsTrue(retry.IsEnabled);
    }

    [TestMethod]
    public void SaveFailureAfterHardwareSuccess_AdvancesBaseline_WithoutReportingSaved()
    {
        var state = new BacklightToggleState(initialEnabled: false);
        var requested = state.CreateToggleSettings(BacklightSettings.CreateDefault());
        var result = OperationResult.Failed("save failed") with
        {
            HardwareApplied = true,
            AppliedEnabled = true
        };
        state.ObserveHardwareResult(result);

        var next = state.CreateToggleSettings(BacklightSettings.CreateDefault());

        Assert.IsFalse(result.Success);
        Assert.IsFalse(next.IsEnabled);
    }

    [TestMethod]
    public void SuccessfulNotificationWithoutHardware_DoesNotAdvanceBaseline()
    {
        var state = new BacklightToggleState(initialEnabled: false);
        state.ObserveHardwareResult(OperationResult.Successful("queued"));

        Assert.IsTrue(state.CreateToggleSettings(BacklightSettings.CreateDefault()).IsEnabled);
    }

    [TestMethod]
    public void ResumeAfterSaveFailure_UsesRestoredHardwareStateForNextToggle()
    {
        var state = new BacklightToggleState(initialEnabled: false);
        state.ObserveHardwareResult(OperationResult.Failed("save failed") with
        {
            HardwareApplied = true,
            AppliedEnabled = true
        });
        state.ObserveHardwareResult(OperationResult.Successful("restored saved settings") with
        {
            HardwareApplied = true,
            AppliedEnabled = false
        });

        Assert.IsTrue(state.CreateToggleSettings(BacklightSettings.CreateDefault()).IsEnabled);
    }
}
