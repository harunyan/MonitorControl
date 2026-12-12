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
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MonitorControl",
            "settings.json"))
    {
    }

    /// <summary>
    /// 指定された設定ファイルパスを使用して JsonSettingsService を初期化します（テスト用）。
    /// </summary>
    internal JsonSettingsService(string settingsFilePath)
    {
        _settingsFilePath = settingsFilePath;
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
    public void MigrateMonitorSettingsIfNeeded(string legacyMonitorId, string newMonitorId)
    {
        if (string.Equals(legacyMonitorId, newMonitorId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (!Current.Monitors.TryGetValue(legacyMonitorId, out var legacy))
        {
            return;
        }

        var target = GetOrCreateMonitorSettings(newMonitorId);

        // 新 ID に未設定の項目があれば旧 ID からマージして引き継ぐ
        target.SortOrder ??= legacy.SortOrder;

        if (Math.Abs(target.BrightnessScaleMultiplier - 1.0) < 0.001
            && Math.Abs(legacy.BrightnessScaleMultiplier - 1.0) >= 0.001)
        {
            target.BrightnessScaleMultiplier = legacy.BrightnessScaleMultiplier;
        }

        foreach (var (code, name) in legacy.InputCustomNames)
        {
            target.InputCustomNames.TryAdd(code, name);
        }

        if (target.InputOrder.Count == 0 && legacy.InputOrder.Count > 0)
        {
            target.InputOrder = [.. legacy.InputOrder];
        }

        foreach (var code in legacy.CachedInputCodes)
        {
            if (!target.CachedInputCodes.Contains(code))
            {
                target.CachedInputCodes.Add(code);
            }
        }

        // ホットキー設定内の旧モニター ID 参照も新 ID へ移行する
        foreach (var hotkey in Current.Hotkeys)
        {
            if (string.Equals(hotkey.TargetMonitorId, legacyMonitorId, StringComparison.OrdinalIgnoreCase))
            {
                hotkey.TargetMonitorId = newMonitorId;
            }

            if (hotkey.TargetInputsByMonitor.TryGetValue(legacyMonitorId, out var targetInput))
            {
                hotkey.TargetInputsByMonitor.Remove(legacyMonitorId);
                hotkey.TargetInputsByMonitor.TryAdd(newMonitorId, targetInput);
            }
        }

        Current.Monitors.Remove(legacyMonitorId);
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
