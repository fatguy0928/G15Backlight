using G15Backlight.Logging;
using G15Backlight.Tests.TestSupport;

namespace G15Backlight.Tests.Logging;

[TestClass]
public sealed class RollingFileLoggerTests
{
    [TestMethod]
    public void Info_WhenCurrentLogIsOneMiB_RotatesAndKeepsAtMostThreeHistoryFiles()
    {
        using var directory = TemporaryDirectory.Create();
        var current = Path.Combine(directory.Path, "app.log");
        File.WriteAllBytes(current, new byte[1024 * 1024]);
        File.WriteAllText(Path.Combine(directory.Path, "app.1.log"), "one");
        File.WriteAllText(Path.Combine(directory.Path, "app.2.log"), "two");
        File.WriteAllText(Path.Combine(directory.Path, "app.3.log"), "three");
        var logger = new RollingFileLogger(directory.Path);

        logger.Info("rotation_test");

        Assert.IsTrue(File.Exists(current));
        Assert.IsTrue(File.Exists(Path.Combine(directory.Path, "app.1.log")));
        Assert.IsTrue(File.Exists(Path.Combine(directory.Path, "app.2.log")));
        Assert.IsTrue(File.Exists(Path.Combine(directory.Path, "app.3.log")));
        Assert.IsFalse(File.Exists(Path.Combine(directory.Path, "app.4.log")));
        StringAssert.Contains(File.ReadAllText(current), "rotation_test");
    }

    [TestMethod]
    public void Error_WritesOnlyPrivacySafeExceptionMetadata()
    {
        using var directory = TemporaryDirectory.Create();
        var logger = new RollingFileLogger(directory.Path);
        var secretMessage = $"user={Environment.UserName}; path=\\\\?\\hid#secret-device";
        var exception = new IOException(secretMessage);

        logger.Error("feature_exchange_failed", exception);
        var contents = File.ReadAllText(Path.Combine(directory.Path, "app.log"));

        StringAssert.Contains(contents, "feature_exchange_failed");
        StringAssert.Contains(contents, typeof(IOException).FullName!);
        StringAssert.Contains(contents, $"0x{exception.HResult:X8}");
        Assert.DoesNotContain(secretMessage, contents);
        Assert.DoesNotContain(Environment.UserName, contents);
        Assert.DoesNotContain("secret-device", contents);
        Assert.DoesNotContain(" at ", contents);
    }

    [TestMethod]
    public void Rotation_RemovesApplicationHistoryBeyondThreeAndBoundsEventName()
    {
        using var directory = TemporaryDirectory.Create();
        File.WriteAllBytes(Path.Combine(directory.Path, "app.log"), new byte[1024 * 1024]);
        File.WriteAllText(Path.Combine(directory.Path, "app.4.log"), "stale");
        File.WriteAllText(Path.Combine(directory.Path, "app.9.log"), "stale");
        var logger = new RollingFileLogger(directory.Path);

        logger.Info(new string('x', 10_000));

        Assert.IsFalse(File.Exists(Path.Combine(directory.Path, "app.4.log")));
        Assert.IsFalse(File.Exists(Path.Combine(directory.Path, "app.9.log")));
        Assert.IsLessThan(1024, new FileInfo(Path.Combine(directory.Path, "app.log")).Length);
    }
}
