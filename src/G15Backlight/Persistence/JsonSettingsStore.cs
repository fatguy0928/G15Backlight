using System.Text;
using System.Text.Json;
using G15Backlight.Models;

namespace G15Backlight.Persistence;

public sealed class JsonSettingsStore : ISettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _settingsPath;

    public JsonSettingsStore(string settingsPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(settingsPath);
        _settingsPath = Path.GetFullPath(settingsPath);
    }

    public async Task<SettingsLoadResult> LoadAsync(
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_settingsPath))
        {
            return Defaults(warning: null);
        }

        try
        {
            await using var stream = new FileStream(
                _settingsPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 4096,
                useAsync: true);
            var document = await JsonSerializer.DeserializeAsync<SettingsDocument>(
                stream,
                SerializerOptions,
                cancellationToken);

            if (!TryMapDocument(document, out var settings))
            {
                return Defaults("设置文件内容无效，已使用安全默认值；原文件未改动。");
            }

            return new SettingsLoadResult(settings, true, null);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is JsonException or NotSupportedException or IOException or UnauthorizedAccessException)
        {
            return Defaults("无法读取设置文件，已使用安全默认值；原文件未改动。");
        }
    }

    public async Task SaveAsync(
        BacklightSettings settings,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.IsValid())
        {
            throw new ArgumentException("Backlight settings are invalid.", nameof(settings));
        }

        var directory = Path.GetDirectoryName(_settingsPath)
            ?? throw new InvalidOperationException("The settings path has no parent directory.");
        Directory.CreateDirectory(directory);
        var temporaryPath = Path.Combine(
            directory,
            $"{Path.GetFileName(_settingsPath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            var json = JsonSerializer.Serialize(SettingsDocument.FromSettings(settings), SerializerOptions);
            await File.WriteAllTextAsync(
                temporaryPath,
                json,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                cancellationToken);
            File.Move(temporaryPath, _settingsPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private static SettingsLoadResult Defaults(string? warning) =>
        new(BacklightSettings.CreateDefault(), false, warning);

    private static bool TryMapDocument(
        SettingsDocument? document,
        out BacklightSettings settings)
    {
        settings = BacklightSettings.CreateDefault();
        if (document is null ||
            document.Version is null ||
            document.IsEnabled is null ||
            document.Mode is null ||
            document.UniformColor is null ||
            document.ZoneColors is not { Length: 4 } ||
            document.BrightnessPercent is null ||
            !TryMapColor(document.UniformColor, out var uniformColor))
        {
            return false;
        }

        var zoneColors = new RgbColor[4];
        for (var index = 0; index < zoneColors.Length; index++)
        {
            if (!TryMapColor(document.ZoneColors[index], out zoneColors[index]))
            {
                return false;
            }
        }

        var candidate = new BacklightSettings
        {
            Version = document.Version.Value,
            IsEnabled = document.IsEnabled.Value,
            Mode = (LightingMode)document.Mode.Value,
            UniformColor = uniformColor,
            ZoneColors = zoneColors,
            BrightnessPercent = document.BrightnessPercent.Value,
            Effect = (LightingEffect)(document.Effect ?? 0),
            EffectSpeed = document.EffectSpeed ?? 3,
            ReverseDirection = document.ReverseDirection ?? false
        };

        if (!candidate.IsValid())
        {
            return false;
        }

        settings = candidate;
        return true;
    }

    private static bool TryMapColor(
        ColorDocument? document,
        out RgbColor color)
    {
        color = default;
        if (document?.Red is not int red ||
            document.Green is not int green ||
            document.Blue is not int blue ||
            red is < byte.MinValue or > byte.MaxValue ||
            green is < byte.MinValue or > byte.MaxValue ||
            blue is < byte.MinValue or > byte.MaxValue)
        {
            return false;
        }

        color = new RgbColor((byte)red, (byte)green, (byte)blue);
        return true;
    }

    private sealed class SettingsDocument
    {
        public int? Effect { get; init; }
        public int? EffectSpeed { get; init; }
        public bool? ReverseDirection { get; init; }
        public int? Version { get; init; }

        public bool? IsEnabled { get; init; }

        public int? Mode { get; init; }

        public ColorDocument? UniformColor { get; init; }

        public ColorDocument[]? ZoneColors { get; init; }

        public int? BrightnessPercent { get; init; }

        public static SettingsDocument FromSettings(BacklightSettings settings) => new()
        {
            Version = settings.Version,
            IsEnabled = settings.IsEnabled,
            Mode = (int)settings.Mode,
            UniformColor = ColorDocument.FromColor(settings.UniformColor),
            ZoneColors = settings.ZoneColors.Select(ColorDocument.FromColor).ToArray(),
            BrightnessPercent = settings.BrightnessPercent,
            Effect = (int)settings.Effect,
            EffectSpeed = settings.EffectSpeed,
            ReverseDirection = settings.ReverseDirection
        };
    }

    private sealed class ColorDocument
    {
        public int? Red { get; init; }

        public int? Green { get; init; }

        public int? Blue { get; init; }

        public static ColorDocument FromColor(RgbColor color) => new()
        {
            Red = color.Red,
            Green = color.Green,
            Blue = color.Blue
        };
    }
}
