namespace G15Backlight.Tests.TestSupport;

internal sealed class TemporaryDirectory : IDisposable
{
    private readonly string _normalizedTemporaryRoot;
    private bool _disposed;

    private TemporaryDirectory(string path, string normalizedTemporaryRoot)
    {
        Path = path;
        _normalizedTemporaryRoot = normalizedTemporaryRoot;
    }

    public string Path { get; }

    public static TemporaryDirectory Create()
    {
        var temporaryRoot = System.IO.Path.GetFullPath(System.IO.Path.GetTempPath())
            .TrimEnd(System.IO.Path.DirectorySeparatorChar) + System.IO.Path.DirectorySeparatorChar;
        var path = System.IO.Path.Combine(temporaryRoot, $"G15Backlight.Tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return new TemporaryDirectory(System.IO.Path.GetFullPath(path), temporaryRoot);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        var normalizedPath = System.IO.Path.GetFullPath(Path)
            .TrimEnd(System.IO.Path.DirectorySeparatorChar) + System.IO.Path.DirectorySeparatorChar;
        if (!normalizedPath.StartsWith(_normalizedTemporaryRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Refusing to delete a directory outside the system temporary directory.");
        }

        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
