using G15Backlight.Models;

namespace G15Backlight.Tests.Models;

[TestClass]
public sealed class BacklightSettingsTests
{
    [TestMethod]
    public void DefaultSettings_AreValidAndSafe()
    {
        var settings = BacklightSettings.CreateDefault();

        Assert.IsTrue(settings.IsValid());
        Assert.HasCount(4, settings.ZoneColors);
        Assert.AreEqual(30, settings.BrightnessPercent);
    }

    [TestMethod]
    public void IsValid_RejectsBrightnessAboveOneHundred()
    {
        var settings = BacklightSettings.CreateDefault() with { BrightnessPercent = 101 };

        Assert.IsFalse(settings.IsValid());
    }

    [TestMethod]
    public void IsValid_RejectsAnyZoneCountOtherThanFour()
    {
        var settings = BacklightSettings.CreateDefault() with
        {
            ZoneColors = [new RgbColor(1, 2, 3)]
        };

        Assert.IsFalse(settings.IsValid());
    }
}
