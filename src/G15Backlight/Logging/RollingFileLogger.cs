using System.Text;

namespace G15Backlight.Logging;

public sealed class RollingFileLogger : IAppLogger
{
    private const long MaxLogBytes = 1024 * 1024;
    private const int HistoryFileCount = 3;
    private const int MaxEventNameLength = 128;
    private static readonly object ProcessLock = new();
    private static readonly UTF8Encoding Utf8WithoutBom = new(false);

    private readonly string _logDirectory;
    private readonly string _currentLogPath;

    public RollingFileLogger(string logDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(logDirectory);
        _logDirectory = Path.GetFullPath(logDirectory);
        _currentLogPath = Path.Combine(_logDirectory, "app.log");
    }

    public void Info(string eventName) =>
        WriteLine("INFO", NormalizeEventName(eventName), exception: null);

    public void Error(string eventName, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        WriteLine("ERROR", NormalizeEventName(eventName), exception);
    }

    private void WriteLine(string level, string eventName, Exception? exception)
    {
        lock (ProcessLock)
        {
            try
            {
                Directory.CreateDirectory(_logDirectory);
                RemoveExcessHistory();
                RotateIfNeeded();
                var exceptionMetadata = exception is null
                    ? string.Empty
                    : $" exception={exception.GetType().FullName ?? exception.GetType().Name} hresult=0x{exception.HResult:X8}";
                var line = $"{DateTimeOffset.UtcNow:O} {level} {eventName}{exceptionMetadata}{Environment.NewLine}";
                File.AppendAllText(_currentLogPath, line, Utf8WithoutBom);
            }
            catch (Exception loggingFailure) when (
                loggingFailure is IOException or UnauthorizedAccessException)
            {
                // Diagnostics must never make the lighting controller unusable.
            }
        }
    }

    private void RotateIfNeeded()
    {
        if (!File.Exists(_currentLogPath) || new FileInfo(_currentLogPath).Length < MaxLogBytes)
        {
            return;
        }

        var oldest = HistoricalPath(HistoryFileCount);
        if (File.Exists(oldest))
        {
            File.Delete(oldest);
        }

        for (var index = HistoryFileCount - 1; index >= 1; index--)
        {
            var source = HistoricalPath(index);
            if (File.Exists(source))
            {
                File.Move(source, HistoricalPath(index + 1), overwrite: true);
            }
        }

        File.Move(_currentLogPath, HistoricalPath(1), overwrite: true);
    }

    private string HistoricalPath(int index) =>
        Path.Combine(_logDirectory, $"app.{index}.log");

    private void RemoveExcessHistory()
    {
        foreach (var path in Directory.EnumerateFiles(
            _logDirectory,
            "app.*.log",
            SearchOption.TopDirectoryOnly))
        {
            var fileName = Path.GetFileName(path);
            const string prefix = "app.";
            const string suffix = ".log";
            var numberText = fileName[prefix.Length..^suffix.Length];
            if (int.TryParse(numberText, out var index) && index > HistoryFileCount)
            {
                File.Delete(path);
            }
        }
    }

    private static string NormalizeEventName(string eventName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventName);
        var normalized = eventName.Replace('\r', '_').Replace('\n', '_');
        return normalized.Length <= MaxEventNameLength
            ? normalized
            : normalized[..MaxEventNameLength];
    }
}
