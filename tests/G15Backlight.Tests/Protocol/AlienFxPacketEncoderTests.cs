using G15Backlight.Models;
using G15Backlight.Protocol;

namespace G15Backlight.Tests.Protocol;

[TestClass]
public sealed class AlienFxPacketEncoderTests
{
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(4)]
    [DataRow(6)]
    [DataRow(7)]
    public void StartupWrite_RequiresExplicitOptInAndRejectsEveryOtherSlot(int subcommand)
    {
        var payload = AlienFxPacketEncoder.BuildSavedProfileControl((byte)subcommand);
        Assert.ThrowsExactly<ArgumentException>(() => HidFeatureReportCodec.Wrap(payload));
        Assert.AreEqual(34, HidFeatureReportCodec.Wrap(payload, allowStartupProfile: true).Length);
        payload[5] = 0x62;
        Assert.ThrowsExactly<ArgumentException>(() => HidFeatureReportCodec.Wrap(payload, allowStartupProfile: true));
    }

    [TestMethod]
    public void MorphActions_RejectInvalidDurationModeHolesAndPadding()
    {
        Assert.ThrowsExactly<ArgumentException>(() => AlienFxPacketEncoder.BuildMorphActions([default], 0));
        Assert.ThrowsExactly<ArgumentException>(() => AlienFxPacketEncoder.BuildMorphActions([], 1000));
        var valid = AlienFxPacketEncoder.BuildMorphActions([new(1, 2, 3), default, new(4, 5, 6)], 750);
        Assert.AreEqual(34, HidFeatureReportCodec.Wrap(valid).Length);
        foreach (var index in new[] { 2, 5, 6, 26, 32 })
        {
            var invalid = (byte[])valid.Clone();
            invalid[index] = 255;
            Assert.ThrowsExactly<ArgumentException>(() => HidFeatureReportCodec.Wrap(invalid));
        }
        Array.Clear(valid, 10, 8);
        Assert.ThrowsExactly<ArgumentException>(() => HidFeatureReportCodec.Wrap(valid));
    }

    [TestMethod]
    public void StartRuntime_OnlyAllowsTheUnsavedSlot()
    {
        var packet = AlienFxPacketEncoder.BuildBeginStatic();
        CollectionAssert.AreEqual(new byte[] { 3, 0x21, 0, 1, 255, 255 }, packet[..6]);
        Assert.AreEqual(34, HidFeatureReportCodec.Wrap(packet).Length);
        foreach (var slot in new ushort[] { 0, 8, 0x61, 0xFF, 0xFFFE })
        {
            var invalid = (byte[])packet.Clone();
            invalid[4] = (byte)(slot >> 8);
            invalid[5] = (byte)slot;
            Assert.ThrowsExactly<ArgumentException>(() => HidFeatureReportCodec.Wrap(invalid));
        }
    }

    [TestMethod]
    public void RuntimeStaticPackets_TargetOnlyUnsavedSlotAndStaticAction()
    {
        CollectionAssert.AreEqual(
            new byte[] { 3, 0x21, 0, 1, 0xFF, 0xFF, 0, 0 },
            AlienFxPacketEncoder.BuildBeginStatic()[..8]);
        CollectionAssert.AreEqual(
            new byte[] { 3, 0x21, 0, 3, 0x00, 0xFF, 0, 0 },
            AlienFxPacketEncoder.BuildPlayStatic()[..8]);
        foreach (var packet in new[]
        {
            AlienFxPacketEncoder.BuildBeginStatic(),
            AlienFxPacketEncoder.BuildSelectZones([0, 1, 2, 3]),
            AlienFxPacketEncoder.BuildStaticAction(new RgbColor(255, 0, 0)),
            AlienFxPacketEncoder.BuildPlayStatic()
        })
        {
            Assert.AreEqual(33, packet.Length);
            Assert.AreEqual(34, HidFeatureReportCodec.Wrap(packet).Length);
        }
    }

    [TestMethod]
    public void RuntimeControlWhitelist_RequiresCapturedStartAndFinishIds()
    {
        var beginWithFinishId = AlienFxPacketEncoder.BuildBeginStatic();
        beginWithFinishId[4] = 0;
        var playWithStartId = AlienFxPacketEncoder.BuildPlayStatic();
        playWithStartId[4] = 0xFF;

        Assert.ThrowsExactly<ArgumentException>(() =>
            HidFeatureReportCodec.Wrap(beginWithFinishId));
        Assert.ThrowsExactly<ArgumentException>(() =>
            HidFeatureReportCodec.Wrap(playWithStartId));
    }

    [TestMethod]
    [DataRow(2)]
    [DataRow(4)]
    [DataRow(5)]
    [DataRow(6)]
    [DataRow(7)]
    public void RuntimeWhitelist_RejectsSavePlayStoredDefaultAndStartup(int subcommand)
    {
        var packet = AlienFxPacketEncoder.BuildBeginStatic();
        packet[3] = (byte)subcommand;
        Assert.ThrowsExactly<ArgumentException>(() => HidFeatureReportCodec.Wrap(packet));
    }

    [TestMethod]
    public void RuntimeWhitelist_RejectsSavedSlotsAndMalformedPadding()
    {
        var slot = AlienFxPacketEncoder.BuildBeginStatic();
        slot[4] = 0;
        slot[5] = 0x61;
        var padded = AlienFxPacketEncoder.BuildBeginStatic();
        padded[32] = 1;
        Assert.ThrowsExactly<ArgumentException>(() => HidFeatureReportCodec.Wrap(slot));
        Assert.ThrowsExactly<ArgumentException>(() => HidFeatureReportCodec.Wrap(padded));
    }

    [TestMethod]
    public void StaticAction_EncodesOnlyCapturedStaticParameters()
    {
        var select = AlienFxPacketEncoder.BuildSelectZones([0, 1, 2, 3]);
        var action = AlienFxPacketEncoder.BuildStaticAction(new RgbColor(0, 255, 0));
        CollectionAssert.AreEqual(new byte[] { 3, 0x23, 1, 0, 4, 0, 1, 2, 3 }, select[..9]);
        CollectionAssert.AreEqual(new byte[] { 3, 0x24, 0, 7, 0xD0, 0, 0x64, 0, 255, 0 }, action[..10]);
        Assert.AreEqual(34, HidFeatureReportCodec.Wrap(select).Length);
        Assert.AreEqual(34, HidFeatureReportCodec.Wrap(action).Length);
        select[5] = 4;
        action[2] = 3;
        Assert.ThrowsExactly<ArgumentException>(() => HidFeatureReportCodec.Wrap(select));
        Assert.ThrowsExactly<ArgumentException>(() => HidFeatureReportCodec.Wrap(action));
    }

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
