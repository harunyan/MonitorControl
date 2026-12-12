using MonitorControl.Models;
using MonitorControl.Services;
using MonitorControl.ViewModels;

namespace MonitorControl.Tests;

/// <summary>
/// 輝度の保存およびスリープ/休止復帰時の自動復元ロジックを検証する単体テストです。
/// </summary>
public sealed class MonitorBrightnessPersistenceTests
{
    [Fact]
    public async Task ChangingBrightness_SavesBrightnessToSettings()
    {
        var ddc = new FakeDdcCiService();
        var wmi = new FakeWmiBrightnessService();
        var settings = new InMemorySettingsService();

        var info = CreateMonitorInfo("TSB-1B63-37G31059#0", currentBrightness: 100);
        var vm = new MonitorItemViewModel(info, ddc, wmi, settings);

        vm.Brightness = 42;
        await Task.Delay(30);

        var saved = settings.GetOrCreateMonitorSettings(info.Id);
        Assert.Equal(42, saved.SavedBrightness);
        Assert.Contains(ddc.Writes, w => w.VcpCode == VcpCode.Brightness && w.NewValue == 42);
    }

    [Fact]
    public async Task RestoreSavedBrightnessIfNeeded_RestoresWhenMonitorResetsTo100()
    {
        var ddc = new FakeDdcCiService();
        var wmi = new FakeWmiBrightnessService();
        var settings = new InMemorySettingsService();
        settings.GetOrCreateMonitorSettings("TSB-1B63-37G31059#0").SavedBrightness = 35;

        var info = CreateMonitorInfo("TSB-1B63-37G31059#0", currentBrightness: 100);
        var vm = new MonitorItemViewModel(info, ddc, wmi, settings);

        Assert.Equal(100, vm.Brightness);

        var restored = vm.RestoreSavedBrightnessIfNeeded();
        await Task.Delay(30);

        Assert.True(restored);
        Assert.Equal(35, vm.Brightness);
        Assert.Contains(ddc.Writes, w => w.VcpCode == VcpCode.Brightness && w.NewValue == 35);
    }

    [Fact]
    public void RestoreSavedBrightnessIfNeeded_DoesNothing_WhenSavedBrightnessIsNull()
    {
        var ddc = new FakeDdcCiService();
        var wmi = new FakeWmiBrightnessService();
        var settings = new InMemorySettingsService();

        var info = CreateMonitorInfo("BNQ-7953-L2M00614019#0", currentBrightness: 100);
        var vm = new MonitorItemViewModel(info, ddc, wmi, settings);

        var restored = vm.RestoreSavedBrightnessIfNeeded();

        Assert.False(restored);
        Assert.Equal(100, vm.Brightness);
        Assert.Empty(ddc.Writes);
    }

    private static DisplayMonitorInfo CreateMonitorInfo(string id, uint currentBrightness) => new()
    {
        Index = 1,
        Id = id,
        DeviceName = @"\\.\DISPLAY2",
        FriendlyName = "RM-G277R",
        PhysicalDescription = "Generic PnP Monitor",
        MonitorHandle = 1,
        PhysicalMonitorIndex = 0,
        Bounds = new MonitorBounds(0, 0, 2560, 1440),
        IsPrimary = true,
        IsDdcSupported = true,
        Brightness = new VcpFeatureValue(VcpCode.Brightness, currentBrightness, 100, true)
    };

    private sealed class FakeDdcCiService : IDdcCiService
    {
        public List<(byte VcpCode, uint NewValue)> Writes { get; } = [];

        public Task<MonitorDdcSnapshot> ReadInitialSnapshotAsync(nint monitorHandle, uint physicalMonitorIndex, CancellationToken cancellationToken = default)
            => Task.FromResult(new MonitorDdcSnapshot(null, null, null, null));

        public Task<VcpFeatureValue?> GetVcpFeatureAsync(nint monitorHandle, uint physicalMonitorIndex, byte vcpCode, CancellationToken cancellationToken = default)
            => Task.FromResult<VcpFeatureValue?>(null);

        public Task<bool> SetVcpFeatureAsync(nint monitorHandle, uint physicalMonitorIndex, byte vcpCode, uint newValue, CancellationToken cancellationToken = default)
        {
            Writes.Add((vcpCode, newValue));
            return Task.FromResult(true);
        }

        public Task<bool> SetVcpFeatureDebouncedAsync(string monitorId, nint monitorHandle, uint physicalMonitorIndex, byte vcpCode, uint newValue, TimeSpan? delay = null, CancellationToken cancellationToken = default)
        {
            Writes.Add((vcpCode, newValue));
            return Task.FromResult(true);
        }

        public Task<string?> GetCapabilitiesAsync(nint monitorHandle, uint physicalMonitorIndex, CancellationToken cancellationToken = default)
            => Task.FromResult<string?>(null);

        public void Dispose()
        {
        }
    }

    private sealed class FakeWmiBrightnessService : IWmiBrightnessService
    {
        public Task<IReadOnlyList<WmiBrightnessMonitorInfo>> GetBrightnessMonitorsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<WmiBrightnessMonitorInfo>>([]);

        public Task<bool> SetBrightnessDebouncedAsync(string monitorId, string instanceName, byte brightness, TimeSpan? delay = null, CancellationToken cancellationToken = default)
            => Task.FromResult(true);

        public void Dispose()
        {
        }
    }

    private sealed class InMemorySettingsService : ISettingsService
    {
        public AppSettings Current { get; } = new();

        public MonitorSettings GetOrCreateMonitorSettings(string monitorId)
        {
            if (!Current.Monitors.TryGetValue(monitorId, out var settings))
            {
                settings = new MonitorSettings();
                Current.Monitors[monitorId] = settings;
            }

            return settings;
        }

        public void MigrateMonitorSettingsIfNeeded(string legacyMonitorId, string stableMonitorId)
        {
        }

        public void Save()
        {
        }

        public Task SaveAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
