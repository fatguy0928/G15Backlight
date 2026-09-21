using G15Backlight.Models;
using G15Backlight.Protocol;

namespace G15Backlight.Tests.Protocol;

[TestClass]
public sealed class AlienFxPacketEncoderTests
{
    [TestMethod]
    public void BuildSetColor_EncodesAllFourZones()
    {
        var report = AlienFxPacketEncoder.BuildSetColor(
            new RgbColor(0x11, 0x22, 0x33), [0, 1, 2, 3]);

        CollectionAssert.AreEqual(
            new byte[] { 0x03, 0x27, 0x11, 0x22, 0x33, 0x00, 0x04, 0x00, 0x01, 0x02, 0x03 },
            report[..11]);
        Assert.AreEqual(33, report.Length);
        Assert.IsTrue(report[11..].All(value => value == 0));
    }

    [TestMethod]
    public void BuildBrightness_ConvertsTwentyFivePercentToSeventyFivePercentDimming()
    {
        var report = AlienFxPacketEncoder.BuildBrightness(25, [0, 1, 2, 3]);

        CollectionAssert.AreEqual(
            new byte[] { 0x03, 0x26, 75, 0x00, 0x04, 0x00, 0x01, 0x02, 0x03 },
            report[..9]);
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(101)]
    public void BuildBrightness_RejectsOutOfRangeValues(int brightness)
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => AlienFxPacketEncoder.BuildBrightness(brightness, [0]));
    }

    [TestMethod]
    public void BuildSetColor_RejectsUnknownOrDuplicateZones()
    {
        Assert.ThrowsExactly<ArgumentException>(
            () => AlienFxPacketEncoder.BuildSetColor(new RgbColor(1, 2, 3), [0, 4]));
        Assert.ThrowsExactly<ArgumentException>(
            () => AlienFxPacketEncoder.BuildSetColor(new RgbColor(1, 2, 3), [1, 1]));
    }

    [TestMethod]
    public void FeatureReportCodec_AddsAndRemovesZeroReportId()
    {
        var payload = AlienFxPacketEncoder.BuildBrightness(50, [0, 1, 2, 3]);

        var featureReport = HidFeatureReportCodec.Wrap(payload);
        var roundTrip = HidFeatureReportCodec.Unwrap(featureReport);

        Assert.AreEqual(34, featureReport.Length);
        Assert.AreEqual(0x00, featureReport[0]);
        CollectionAssert.AreEqual(payload, roundTrip);
        Assert.AreNotSame(payload, roundTrip);
    }

    [TestMethod]
    public void FeatureReportCodec_UnwrapAcceptsControllerAckWithDifferentCommandByte()
    {
        var featureReport = new byte[34];
        featureReport[0] = 0x00;
        featureReport[1] = 0x03;
        featureReport[2] = 0x00;

        var response = HidFeatureReportCodec.Unwrap(featureReport);

        Assert.AreEqual(0x03, response[0]);
        Assert.AreEqual(0x00, response[1]);
    }

    [TestMethod]
    public void FeatureReportCodec_WrapRejectsOutOfRangeDimming()
    {
        var malformed = AlienFxPacketEncoder.BuildBrightness(0, [0, 1, 2, 3]);
        malformed[2] = 101;

        Assert.ThrowsExactly<ArgumentException>(() => HidFeatureReportCodec.Wrap(malformed));
    }

    [TestMethod]
    public void FeatureReportCodec_WrapRejectsInvalidZonesAndNonzeroPadding()
    {
        var invalidZone = AlienFxPacketEncoder.BuildSetColor(new RgbColor(1, 2, 3), [0]);
        invalidZone[7] = 4;
        var nonzeroPadding = AlienFxPacketEncoder.BuildBrightness(50, [0]);
        nonzeroPadding[^1] = 1;

        Assert.ThrowsExactly<ArgumentException>(() => HidFeatureReportCodec.Wrap(invalidZone));
        Assert.ThrowsExactly<ArgumentException>(() => HidFeatureReportCodec.Wrap(nonzeroPadding));
    }

    [TestMethod]
    public void FeatureReportCodec_WrapRejectsCommandOutsideWhitelist()
    {
        var payload = new byte[AlienFxPacketEncoder.ReportLength];
        payload[0] = 0x03;
        payload[1] = 0x99;

        Assert.ThrowsExactly<ArgumentException>(() => HidFeatureReportCodec.Wrap(payload));
    }

    [TestMethod]
    public void FeatureReportCodec_UnwrapRejectsWrongLengthAndReportId()
    {
        Assert.ThrowsExactly<ArgumentException>(
            () => HidFeatureReportCodec.Unwrap(new byte[33]));

        var wrongReportId = new byte[34];
        wrongReportId[0] = 0x01;
        wrongReportId[1] = 0x03;
        Assert.ThrowsExactly<ArgumentException>(
            () => HidFeatureReportCodec.Unwrap(wrongReportId));
    }
}
