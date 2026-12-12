using System.IO;
using MonitorControl.Models;
using MonitorControl.Resources;
using MonitorControl.Services;

namespace MonitorControl.Tests;

/// <summary>
/// ローカライズ辞書の一貫性および設定マイグレーションの単体テストです。
/// </summary>
public sealed class LocalizationAndSettingsTests
{
    [Fact]
    public void AppStrings_EnglishAndJapaneseDictionariesHaveIdenticalKeys()
    {
        var enKeys = AppStrings.English.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
        var jaKeys = AppStrings.Japanese.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();

        Assert.Equal(enKeys, jaKeys);
    }

    [Fact]
    public void LocalizationService_SwitchesBetweenEnglishAndJapanese()
    {
        var original = LocalizationService.Current.LanguageSetting;
        try
        {
            LocalizationService.Current.SetLanguage(AppLanguage.English);
            Assert.Equal("Refresh", LocalizationService.Current["RefreshButton"]);

            LocalizationService.Current.SetLanguage(AppLanguage.Japanese);
            Assert.Equal("再検出", LocalizationService.Current["RefreshButton"]);
        }
        finally
        {
            LocalizationService.Current.SetLanguage(original);
        }
    }

    [Fact]
    public void JsonSettingsService_MigrateMonitorSettingsIfNeeded_MergesLegacySettingsAndHotkeys()
    {
        var service = new JsonSettingsService();
        var legacyId = $@"\\.\TEST_DISPLAY_{Guid.NewGuid():N}#0";
        var newId = $"BNQ-7953-{Guid.NewGuid():N}#0";

        try
        {
            service.Current.Monitors[legacyId] = new MonitorSettings
            {
                SortOrder = 1,
                BrightnessScaleMultiplier = 0.5,
                InputCustomNames = new Dictionary<uint, string> { [0x10] = "USB-C-1" },
                InputOrder = [0x10, 0x0F],
                CachedInputCodes = [0x0F, 0x10, 0x11]
            };

            // 新 ID に 1 件だけキャッシュが存在する状態でも旧設定がマージされること
            service.Current.Monitors[newId] = new MonitorSettings
            {
                CachedInputCodes = [0x0F]
            };

            var hotkey = new HotkeyBinding
            {
                TargetMonitorId = legacyId,
                TargetInputsByMonitor = new Dictionary<string, uint?> { [legacyId] = 0x10 }
            };
            service.Current.Hotkeys.Add(hotkey);

            service.MigrateMonitorSettingsIfNeeded(legacyId, newId);

            Assert.False(service.Current.Monitors.ContainsKey(legacyId));
            var migrated = service.Current.Monitors[newId];
            Assert.Equal(1, migrated.SortOrder);
            Assert.Equal(0.5, migrated.BrightnessScaleMultiplier);
            Assert.Equal("USB-C-1", migrated.InputCustomNames[0x10]);
            Assert.Equal([0x10u, 0x0Fu], migrated.InputOrder);
            Assert.Contains(0x11u, migrated.CachedInputCodes);
            Assert.Equal(newId, hotkey.TargetMonitorId);
            Assert.Equal(0x10u, hotkey.TargetInputsByMonitor[newId]);
        }
        finally
        {
            service.Current.Monitors.Remove(legacyId);
            service.Current.Monitors.Remove(newId);
            service.Current.Hotkeys.RemoveAll(h => h.TargetMonitorId == newId || h.TargetMonitorId == legacyId);
        }
    }

    [Fact]
    public async Task JsonSettingsService_SavesLoadsAndRecoversFromCorruptedFile()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "mc-settings-" + Guid.NewGuid().ToString("N"));
        var filePath = Path.Combine(tempDir, "settings.json");
        try
        {
            var svc1 = new JsonSettingsService(filePath);
            svc1.Current.Language = AppLanguage.Japanese;
            svc1.Current.Theme = AppThemeMode.Dark;
            svc1.GetOrCreateMonitorSettings("MON-1").SavedBrightness = 45;
            await svc1.SaveAsync();

            Assert.True(File.Exists(filePath));

            var svc2 = new JsonSettingsService(filePath);
            Assert.Equal(AppLanguage.Japanese, svc2.Current.Language);
            Assert.Equal(AppThemeMode.Dark, svc2.Current.Theme);
            Assert.Equal(45, svc2.GetOrCreateMonitorSettings("MON-1").SavedBrightness);

            svc2.Save();

            // 破損 JSON でも例外を投げずに既定値へフォールバックする
            File.WriteAllText(filePath, "{ invalid json");
            var svc3 = new JsonSettingsService(filePath);
            Assert.NotNull(svc3.Current);
            Assert.Empty(svc3.Current.Monitors);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
