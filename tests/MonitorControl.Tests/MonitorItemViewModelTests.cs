using MonitorControl.Models;
using MonitorControl.Services;
using MonitorControl.ViewModels;

namespace MonitorControl.Tests;

/// <summary>
/// MonitorItemViewModel のスケール補正・入力並び替え・カスタム名・WMI 輝度制御を検証する単体テストです。
/// </summary>
public sealed class MonitorItemViewModelTests
{
    [Fact]
    public void ScaleOptionChange_RecalculatesBrightnessAndPersistsMultiplier()
    {
        var ddc = new FakeDdcCiService();
        var wmi = new FakeWmiBrightnessService();
        var settings = new FakeSettingsService();

        var info = new DisplayMonitorInfo
        {
            Index = 1,
            Id = "IOD-1B20",
            DeviceName = @"\\.\DISPLAY1",
            FriendlyName = "IODATA",
            PhysicalDescription = "IODATA",
            MonitorHandle = 1,
            PhysicalMonitorIndex = 0,
            Bounds = new MonitorBounds(0, 0, 1920, 1080),
            IsPrimary = true,
            IsDdcSupported = true,
            Brightness = new VcpFeatureValue(VcpCode.Brightness, 25, 100, true)
        };

        var vm = new MonitorItemViewModel(info, ddc, wmi, settings);
        Assert.Equal(25, vm.Brightness);

        // 0.5倍（実質最大 50）へ切り替えると UI 上は 50% になる
        vm.SelectedScaleOption = vm.ScaleOptions.First(o => Math.Abs(o.Multiplier - 0.5) < 0.01);
        Assert.Equal(0.5, settings.GetOrCreateMonitorSettings(info.Id).BrightnessScaleMultiplier);
        Assert.Equal(50, vm.Brightness);
    }

    [Fact]
    public async Task SwitchInputSource_SkipsWrite_WhenAlreadyActive()
    {
        var ddc = new FakeDdcCiService { CurrentInput = new VcpFeatureValue(VcpCode.InputSource, 0x11, 100, false) };
        var wmi = new FakeWmiBrightnessService();
        var settings = new FakeSettingsService();

        var info = new DisplayMonitorInfo
        {
            Index = 1,
            Id = "BNQ-1",
            DeviceName = @"\\.\DISPLAY1",
            FriendlyName = "BenQ",
            PhysicalDescription = "BenQ",
            MonitorHandle = 1,
            PhysicalMonitorIndex = 0,
            Bounds = new MonitorBounds(0, 0, 1920, 1080),
            IsPrimary = true,
            IsDdcSupported = true,
            Brightness = new VcpFeatureValue(VcpCode.Brightness, 70, 100, true),
            InputSource = new VcpFeatureValue(VcpCode.InputSource, 0x11, 100, false),
            SupportedInputSources =
            [
                new InputSourceOption(0x11, "HDMI-1"),
                new InputSourceOption(0x12, "HDMI-2")
            ]
        };

        var vm = new MonitorItemViewModel(info, ddc, wmi, settings);
        await vm.SwitchInputSourceCommand.ExecuteAsync(vm.InputSources[0]);
        Assert.Empty(ddc.Writes);

        await vm.SwitchInputSourceCommand.ExecuteAsync(vm.InputSources[1]);
        Assert.Contains(ddc.Writes, w => w.VcpCode == VcpCode.InputSource && w.NewValue == 0x12);
        Assert.True(vm.InputSources[1].IsCurrent);
    }

    [Fact]
    public void MoveInputSourceAndRename_PersistsOrderAndCustomNames()
    {
        var ddc = new FakeDdcCiService();
        var wmi = new FakeWmiBrightnessService();
        var settings = new FakeSettingsService();

        var info = new DisplayMonitorInfo
        {
            Index = 1,
            Id = "MON-1",
            DeviceName = @"\\.\DISPLAY1",
            FriendlyName = "Monitor",
            PhysicalDescription = "Monitor",
            MonitorHandle = 1,
            PhysicalMonitorIndex = 0,
            Bounds = new MonitorBounds(0, 0, 1920, 1080),
            IsPrimary = true,
            IsDdcSupported = true,
            Brightness = new VcpFeatureValue(VcpCode.Brightness, 70, 100, true),
            InputSource = new VcpFeatureValue(VcpCode.InputSource, 0x11, 100, false),
            SupportedInputSources =
            [
                new InputSourceOption(0x11, "HDMI-1"),
                new InputSourceOption(0x12, "HDMI-2"),
                new InputSourceOption(0x0F, "DisplayPort-1")
            ]
        };

        var vm = new MonitorItemViewModel(info, ddc, wmi, settings);
        vm.InputSources[0].CustomName = "PS5";
        Assert.Equal("PS5", settings.GetOrCreateMonitorSettings(info.Id).InputCustomNames[0x11]);

        vm.MoveInputSource(vm.InputSources[2], vm.InputSources[0], saveImmediately: true);
        Assert.Equal(0x0Fu, vm.InputSources[0].Code);
        Assert.Equal([0x0Fu, 0x11u, 0x12u], settings.GetOrCreateMonitorSettings(info.Id).InputOrder);
    }

    [Fact]
    public async Task WmiMonitor_BrightnessChange_CallsWmiServiceAndSavesBrightness()
    {
        var ddc = new FakeDdcCiService();
        var wmi = new FakeWmiBrightnessService();
        var settings = new FakeSettingsService();

        var info = new DisplayMonitorInfo
        {
            Index = 1,
            Id = "LEN-4037",
            DeviceName = @"\\.\DISPLAY1",
            FriendlyName = "Built-in",
            PhysicalDescription = "Internal",
            MonitorHandle = 1,
            PhysicalMonitorIndex = 0,
            Bounds = new MonitorBounds(0, 0, 1920, 1080),
            IsPrimary = true,
            IsDdcSupported = false,
            IsWmiBrightnessSupported = true,
            WmiInstanceName = @"DISPLAY\LEN4037\0",
            Brightness = new VcpFeatureValue(VcpCode.Brightness, 80, 100, true)
        };

        var vm = new MonitorItemViewModel(info, ddc, wmi, settings);
        vm.Brightness = 55;
        await Task.Delay(30);

        Assert.Equal((byte)55, wmi.LastBrightness);
        Assert.Equal(55, settings.GetOrCreateMonitorSettings(info.Id).SavedBrightness);
    }

    private sealed class FakeDdcCiService : IDdcCiService
    {
        public VcpFeatureValue? CurrentInput { get; set; }
        public List<(byte VcpCode, uint NewValue)> Writes { get; } = [];

        public Task<MonitorDdcSnapshot> ReadInitialSnapshotAsync(nint monitorHandle, uint physicalMonitorIndex, CancellationToken cancellationToken = default)
            => Task.FromResult(new MonitorDdcSnapshot(null, null, null, null));

        public Task<VcpFeatureValue?> GetVcpFeatureAsync(nint monitorHandle, uint physicalMonitorIndex, byte vcpCode, CancellationToken cancellationToken = default)
            => Task.FromResult(vcpCode == VcpCode.InputSource ? CurrentInput : null);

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

        public void Dispose() { }
    }

    private sealed class FakeWmiBrightnessService : IWmiBrightnessService
    {
        public byte? LastBrightness { get; private set; }

        public Task<IReadOnlyList<WmiBrightnessMonitorInfo>> GetBrightnessMonitorsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<WmiBrightnessMonitorInfo>>([]);

        public Task<bool> SetBrightnessDebouncedAsync(string monitorId, string instanceName, byte brightness, TimeSpan? delay = null, CancellationToken cancellationToken = default)
        {
            LastBrightness = brightness;
            return Task.FromResult(true);
        }

        public void Dispose() { }
    }

    private sealed class FakeSettingsService : ISettingsService
    {
        public AppSettings Current { get; } = new();

        public MonitorSettings GetOrCreateMonitorSettings(string monitorId)
        {
            if (!Current.Monitors.TryGetValue(monitorId, out var s))
            {
                s = new MonitorSettings();
                Current.Monitors[monitorId] = s;
            }

            return s;
        }

        public void MigrateMonitorSettingsIfNeeded(string legacyMonitorId, string stableMonitorId) { }
        public void Save() { }
        public Task SaveAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
