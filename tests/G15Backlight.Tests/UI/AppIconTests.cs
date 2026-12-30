using System.Drawing;
using G15Backlight.UI;

namespace G15Backlight.Tests.UI;

[TestClass]
public sealed class AppIconTests
{
    [TestMethod]
    [DataRow(16)]
    [DataRow(20)]
    [DataRow(24)]
    [DataRow(32)]
    [DataRow(40)]
    [DataRow(48)]
    [DataRow(64)]
    [DataRow(128)]
    public void EmbeddedIcon_RendersAtWindowsDisplaySizes_WithTransparencyAndColor(int size)
    {
        using var stream = typeof(MainForm).Assembly.GetManifestResourceStream("G15Backlight.Assets.AppIcon.ico");
        Assert.IsNotNull(stream, "The icon must be embedded so published apps need no external image file.");
        using var icon = new Icon(stream, size, size);
        using var bitmap = icon.ToBitmap();

        Assert.AreEqual(new Size(size, size), bitmap.Size);
        Assert.AreEqual(0, bitmap.GetPixel(0, 0).A);
        var colorfulPixels = 0;
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var pixel = bitmap.GetPixel(x, y);
            if (pixel.A > 128 && Math.Max(pixel.R, Math.Max(pixel.G, pixel.B)) -
                Math.Min(pixel.R, Math.Min(pixel.G, pixel.B)) > 80)
                colorfulPixels++;
        }
        Assert.IsGreaterThan(size * size / 20, colorfulPixels, "The RGB keyboard must remain visible at small sizes.");
    }

    [TestMethod]
    public void EmbeddedIcon_ContainsFullResolutionPreviewForExplorer()
    {
        using var stream = typeof(MainForm).Assembly.GetManifestResourceStream("G15Backlight.Assets.AppIcon.ico");
        Assert.IsNotNull(stream);
        using var reader = new BinaryReader(stream);
        Assert.AreEqual((ushort)0, reader.ReadUInt16());
        Assert.AreEqual((ushort)1, reader.ReadUInt16());
        var count = reader.ReadUInt16();
        for (var index = 0; index < count; index++)
        {
            var width = reader.ReadByte();
            var height = reader.ReadByte();
            reader.ReadBytes(6);
            var length = reader.ReadUInt32();
            var offset = reader.ReadUInt32();
            // ICO encodes 256 as zero; .NET 8 Icon's best-fit selector treats it as zero.
            // Decode this frame directly to verify the full-size Explorer asset.
            if (width != 0 || height != 0) continue;
            stream.Position = offset;
            using var frame = new MemoryStream(reader.ReadBytes(checked((int)length)));
            using var bitmap = new Bitmap(frame);
            Assert.AreEqual(new Size(256, 256), bitmap.Size);
            Assert.AreEqual(0, bitmap.GetPixel(0, 0).A);
            return;
        }
        Assert.Fail("A 256px preview frame is required for Explorer large icons.");
    }
}
