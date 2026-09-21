using G15Backlight.Models;
using G15Backlight.UI;

namespace G15Backlight.Tests.UI;

[TestClass]
public sealed class UiStateMapperTests
{
    [TestMethod]
    public void ToSettings_PerZone_PreservesVisualLeftToRightOrder()
    {
        var state = new UiState(
            true,
            LightingMode.PerZone,
            new RgbColor(9, 9, 9),
            [new(1, 0, 0), new(2, 0, 0), new(3, 0, 0), new(4, 0, 0)],
            60);

        var settings = UiStateMapper.ToSettings(state);

        CollectionAssert.AreEqual(
            new byte[] { 1, 2, 3, 4 },
            settings.ZoneColors.Select(color => color.Red).ToArray());
    }

    [TestMethod]
    public void ToSettings_Disabled_PreservesSelectedBrightness()
    {
        var state = new UiState(
            false,
            LightingMode.Uniform,
            new RgbColor(1, 2, 3),
            [new(1, 2, 3), new(1, 2, 3), new(1, 2, 3), new(1, 2, 3)],
            70);

        var settings = UiStateMapper.ToSettings(state);

        Assert.IsFalse(settings.IsEnabled);
        Assert.AreEqual(70, settings.BrightnessPercent);
    }

    [TestMethod]
    public void FromSettings_ThenToSettings_PreservesAllUserChoices()
    {
        var original = BacklightSettings.CreateDefault() with
        {
            IsEnabled = false,
            Mode = LightingMode.PerZone,
            UniformColor = new RgbColor(10, 20, 30),
            ZoneColors = [new(1, 2, 3), new(4, 5, 6), new(7, 8, 9), new(10, 11, 12)],
            BrightnessPercent = 88
        };

        var roundTrip = UiStateMapper.ToSettings(UiStateMapper.FromSettings(original));

        Assert.AreEqual(original.IsEnabled, roundTrip.IsEnabled);
        Assert.AreEqual(original.Mode, roundTrip.Mode);
        Assert.AreEqual(original.UniformColor, roundTrip.UniformColor);
        CollectionAssert.AreEqual(original.ZoneColors, roundTrip.ZoneColors);
        Assert.AreEqual(original.BrightnessPercent, roundTrip.BrightnessPercent);
    }
}
