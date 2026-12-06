using System.IO;
using System.Text.Json;
using MonitorControl.Models;

namespace MonitorControl.Services;

/// <summary>
/// JSON ファイル（%LocalAppData%\MonitorControl\settings.json）へ設定を永続化するサービスです。
/// </summary>
public sealed class JsonSettingsService : ISettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _settingsFilePath;
    private readonly SemaphoreSlim _saveLock = new(1, 1);

    /// <summary>
    /// JsonSettingsService を初期化し、既存設定を読み込みます。
    /// </summary>
    public JsonSettingsService()
    {
        var appDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MonitorControl");
        _settingsFilePath = Path.Combine(appDataDir, "settings.json");
        Current = LoadFromDisk();
    }

    /// <inheritdoc />
    public AppSettings Current { get; }

    /// <inheritdoc />
    public MonitorSettings GetOrCreateMonitorSettings(string monitorId)
    {
        if (!Current.Monitors.TryGetValue(monitorId, out var settings))
        {
            settings = new MonitorSettings();
            Current.Monitors[monitorId] = settings;
        }

        return settings;
    }

    /// <inheritdoc />
    public async Task SaveAsync(CancellationToken cancellationToken = default)
    {
        await _saveLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var directory = Path.GetDirectoryName(_settingsFilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(Current, JsonOptions);
            await File.WriteAllTextAsync(_settingsFilePath, json, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _saveLock.Release();
        }
    }

    /// <inheritdoc />
    public void Save()
    {
        _saveLock.Wait();
        try
        {
            var directory = Path.GetDirectoryName(_settingsFilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(Current, JsonOptions);
            File.WriteAllText(_settingsFilePath, json);
        }
        finally
        {
            _saveLock.Release();
        }
    }

    private AppSettings LoadFromDisk()
    {
        try
        {
            if (!File.Exists(_settingsFilePath))
            {
                return new AppSettings();
            }

            var json = File.ReadAllText(_settingsFilePath);
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        }
        catch
        {
            // 設定ファイル破損時は既定値で起動を継続する
            return new AppSettings();
        }
    }
}
