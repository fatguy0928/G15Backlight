using G15Backlight.Models;
using G15Backlight.Persistence;
using G15Backlight.Tests.TestSupport;

namespace G15Backlight.Tests.Persistence;

[TestClass]
public sealed class JsonSettingsStoreTests
{
    [TestMethod]
    public async Task LoadAsync_MissingFile_ReturnsDefaultsWithoutPersistedFlag()
    {
        using var directory = TemporaryDirectory.Create();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));

        var result = await store.LoadAsync();

        Assert.IsFalse(result.HasPersistedSettings);
        Assert.IsTrue(result.Settings.IsValid());
    }

    [TestMethod]
    public async Task LoadAsync_InvalidJson_ReturnsDefaultsAndKeepsOriginalFile()
    {
        using var directory = TemporaryDirectory.Create();
        var settingsPath = Path.Combine(directory.Path, "settings.json");
        await File.WriteAllTextAsync(settingsPath, "{not-json");
        var store = new JsonSettingsStore(settingsPath);

        var result = await store.LoadAsync();

        Assert.IsFalse(result.HasPersistedSettings);
        Assert.IsNotNull(result.Warning);
        Assert.AreEqual("{not-json", await File.ReadAllTextAsync(settingsPath));
    }

    [TestMethod]
    public async Task LoadAsync_EmptyObject_IsNotTreatedAsPersistedSettings()
    {
        using var directory = TemporaryDirectory.Create();
        var settingsPath = Path.Combine(directory.Path, "settings.json");
        await File.WriteAllTextAsync(settingsPath, "{}");
        var store = new JsonSettingsStore(settingsPath);

        var result = await store.LoadAsync();

        Assert.IsFalse(result.HasPersistedSettings);
        Assert.IsNotNull(result.Warning);
        Assert.AreEqual(30, result.Settings.BrightnessPercent);
    }

    [TestMethod]
    public async Task LoadAsync_MissingZoneColors_IsNotTreatedAsPersistedSettings()
    {
        using var directory = TemporaryDirectory.Create();
        var settingsPath = Path.Combine(directory.Path, "settings.json");
        await File.WriteAllTextAsync(settingsPath, """
            {
              "Version": 1,
              "IsEnabled": true,
              "Mode": 0,
              "UniformColor": { "Red": 1, "Green": 2, "Blue": 3 },
              "BrightnessPercent": 30
            }
            """);
        var store = new JsonSettingsStore(settingsPath);

        var result = await store.LoadAsync();

        Assert.IsFalse(result.HasPersistedSettings);
        Assert.IsNotNull(result.Warning);
    }

    [TestMethod]
    public async Task LoadAsync_InvalidValues_ReturnsDefaultsWithoutPersistedFlag()
    {
        using var directory = TemporaryDirectory.Create();
        var settingsPath = Path.Combine(directory.Path, "settings.json");
        await File.WriteAllTextAsync(settingsPath, """
            {
              "Version": 1,
              "IsEnabled": true,
              "Mode": 0,
              "UniformColor": { "Red": 1, "Green": 2, "Blue": 3 },
              "ZoneColors": [
                { "Red": 1, "Green": 2, "Blue": 3 },
                { "Red": 1, "Green": 2, "Blue": 3 },
                { "Red": 1, "Green": 2, "Blue": 3 },
                { "Red": 1, "Green": 2, "Blue": 3 }
              ],
              "BrightnessPercent": 101
            }
            """);
        var store = new JsonSettingsStore(settingsPath);

        var result = await store.LoadAsync();

        Assert.IsFalse(result.HasPersistedSettings);
        Assert.IsNotNull(result.Warning);
        Assert.AreEqual(30, result.Settings.BrightnessPercent);
    }

    [TestMethod]
    public async Task SaveAsync_ReplacesFileAndLeavesNoTemporaryFile()
    {
        using var directory = TemporaryDirectory.Create();
        var settingsPath = Path.Combine(directory.Path, "settings.json");
        var store = new JsonSettingsStore(settingsPath);
        await store.SaveAsync(BacklightSettings.CreateDefault());
        var replacement = BacklightSettings.CreateDefault() with { BrightnessPercent = 67 };

        await store.SaveAsync(replacement);
        var loaded = await store.LoadAsync();

        Assert.IsTrue(File.Exists(settingsPath));
        Assert.AreEqual(0, Directory.GetFiles(directory.Path, "*.tmp").Length);
        Assert.IsTrue(loaded.HasPersistedSettings);
        Assert.AreEqual(67, loaded.Settings.BrightnessPercent);
    }

    [TestMethod]
    public async Task SaveAsync_InvalidSettings_DoesNotCreateFile()
    {
        using var directory = TemporaryDirectory.Create();
        var settingsPath = Path.Combine(directory.Path, "settings.json");
        var store = new JsonSettingsStore(settingsPath);
        var invalid = BacklightSettings.CreateDefault() with { BrightnessPercent = -1 };

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => store.SaveAsync(invalid));

        Assert.IsFalse(File.Exists(settingsPath));
    }
}
