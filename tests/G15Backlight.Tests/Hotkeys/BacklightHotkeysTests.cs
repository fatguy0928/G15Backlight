using G15Backlight.Hotkeys;

namespace G15Backlight.Tests.Hotkeys;

[TestClass]
public sealed class BacklightHotkeysTests
{
    [TestMethod]
    public void RegisteredShortcuts_RequestToggle_WithoutCapturingPlainF5()
    {
        var native = new FakeRegistrar();
        using var hotkeys = new BacklightHotkeys(native);
        var toggles = 0;
        hotkeys.ToggleRequested += (_, _) => toggles++;
        hotkeys.Attach(100);

        Assert.IsTrue(Dispatch(hotkeys, native, 0x81, 0));
        Assert.IsTrue(Dispatch(hotkeys, native, 0x74, 3));
        Assert.IsFalse(Dispatch(hotkeys, native, 0x74, 0));
        Assert.AreEqual(2, toggles);
        Assert.IsTrue(native.Registrations.All(item => (item.Modifiers & 0x4000) != 0));
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, true)]
    public void UnreadyOrBusy_DropsHotkeyWithoutQueuing(bool ready, bool busy)
    {
        var native = new FakeRegistrar();
        using var hotkeys = new BacklightHotkeys(native);
        var toggles = 0;
        hotkeys.ToggleRequested += (_, _) => toggles++;
        hotkeys.Attach(100);

        Dispatch(hotkeys, native, 0x81, 0, ready, busy);
        Assert.AreEqual(0, toggles);
        Dispatch(hotkeys, native, 0x81, 0);
        Assert.AreEqual(1, toggles);
    }

    [TestMethod]
    public void FailedFnRegistration_DoesNotRouteFn_ButBackupStillWorks()
    {
        var native = new FakeRegistrar { FailingKey = 0x81 };
        using var hotkeys = new BacklightHotkeys(native);
        var toggles = 0;
        hotkeys.ToggleRequested += (_, _) => toggles++;
        hotkeys.Attach(100);

        Assert.IsFalse(hotkeys.FnRegistered);
        Assert.AreEqual(1409, hotkeys.FnRegistrationError);
        Assert.IsTrue(hotkeys.BackupRegistered);
        Assert.IsFalse(Dispatch(hotkeys, native, 0x81, 0));
        Assert.IsTrue(Dispatch(hotkeys, native, 0x74, 3));
        Assert.AreEqual(1, toggles);
    }

    [TestMethod]
    public void ReattachingWindow_ReleasesOldRegistrations_AndDisposeStopsRouting()
    {
        var native = new FakeRegistrar();
        using var hotkeys = new BacklightHotkeys(native);
        hotkeys.Attach(100);
        hotkeys.Detach();
        Assert.IsFalse(Dispatch(hotkeys, native, 0x81, 0));
        hotkeys.Attach(200);
        Assert.IsTrue(Dispatch(hotkeys, native, 0x81, 0));
        hotkeys.Dispose();

        Assert.HasCount(4, native.Unregistrations);
        Assert.AreEqual((nint)100, native.Unregistrations[0].Window);
        Assert.AreEqual((nint)200, native.Unregistrations[2].Window);
        Assert.IsFalse(Dispatch(hotkeys, native, 0x81, 0));
    }

    [TestMethod]
    public void UnrelatedOrMalformedMessage_DoesNotRequestToggle()
    {
        var native = new FakeRegistrar();
        using var hotkeys = new BacklightHotkeys(native);
        var toggles = 0;
        hotkeys.ToggleRequested += (_, _) => toggles++;
        hotkeys.Attach(100);
        var fnId = native.Registrations.Single(item => item.Key == 0x81).Id;

        Assert.IsFalse(hotkeys.TryHandleMessage(0x100, fnId, 0x810000, true, false));
        Assert.IsFalse(hotkeys.TryHandleMessage(0x312, 999, 0x810000, true, false));
        Assert.IsFalse(hotkeys.TryHandleMessage(0x312, fnId, 0x740000, true, false));
        Assert.AreEqual(0, toggles);
    }

    private static bool Dispatch(BacklightHotkeys hotkeys, FakeRegistrar native,
        uint key, uint modifiers, bool ready = true, bool busy = false)
    {
        var registration = native.Registrations.LastOrDefault(item =>
            item.Key == key && (item.Modifiers & ~0x4000u) == modifiers);
        return hotkeys.TryHandleMessage(0x312, registration?.Id ?? 999,
            (nint)((key << 16) | modifiers), ready, busy);
    }

    private sealed class FakeRegistrar : IHotkeyRegistrar
    {
        public uint? FailingKey { get; init; }
        public List<Registration> Registrations { get; } = [];
        public List<(nint Window, int Id)> Unregistrations { get; } = [];

        public int Register(nint window, int id, uint modifiers, uint key)
        {
            Registrations.Add(new(window, id, modifiers, key));
            return key == FailingKey ? 1409 : 0;
        }

        public void Unregister(nint window, int id) => Unregistrations.Add((window, id));
    }

    private sealed record Registration(nint Window, int Id, uint Modifiers, uint Key);
}
