using MonitorControl.Models;
using MonitorControl.Services;
using MonitorControl.ViewModels;

namespace MonitorControl.Tests;

/// <summary>
/// モニター個別の HDR ON/OFF 切り替えおよびホットキー連携を検証する単体テストです。
/// </summary>
public sealed class HdrControlTests
{
    [Fact]
    public async Task IsHdrEnabled_TogglesState_AndRevertsOnFailure()
    {
        var hdr = new FakeHdrService { Result = true };
        var info = CreateMonitor(@"\\.\DISPLAY1", hdrSupported: true, hdrEnabled: false);
        var vm = new MonitorItemViewModel(
            info,
            new FakeDdcCiService(),
            new FakeWmiBrightnessService(),
            new FakeSettingsService(),
            hdr);

        Assert.True(vm.IsHdrSupported);
        Assert.False(vm.IsHdrEnabled);

        vm.IsHdrEnabled = true;
        await Task.Delay(30);

        Assert.Equal((@"\\.\DISPLAY1", true), hdr.LastCall);
        Assert.True(info.IsHdrEnabled);

        // 失敗時は元の値へロールバックされる
        hdr.Result = false;
        vm.IsHdrEnabled = false;
        await Task.Delay(30);

        Assert.True(vm.IsHdrEnabled);
        Assert.True(info.IsHdrEnabled);
    }

    [Fact]
    public async Task HotkeyToggleHdr_TogglesOnlyHdrSupportedMonitors_AndShowsOsd()
    {
        var hdr = new FakeHdrService { Result = true };
        var osd = new FakeOsdService();
        var hotkeySvc = new FakeHotkeyService();
        var settings = new FakeSettingsService();

        var hdrMonitor = new MonitorItemViewModel(
            CreateMonitor(@"\\.\DISPLAY1", hdrSupported: true, hdrEnabled: false),
            new FakeDdcCiService(),
            new FakeWmiBrightnessService(),
            settings,
            hdr)
        { Index = 1 };

        var nonHdrMonitor = new MonitorItemViewModel(
            CreateMonitor(@"\\.\DISPLAY2", hdrSupported: false, hdrEnabled: false),
            new FakeDdcCiService(),
            new FakeWmiBrightnessService(),
            settings,
            hdr)
        { Index = 2 };

        var hotkeyVm = new HotkeySettingsViewModel(hotkeySvc, settings, osd, new ImmediateDispatcherService());
        hotkeyVm.UpdateMonitors([hdrMonitor, nonHdrMonitor]);

        hotkeySvc.RaiseTriggered(new HotkeyBinding
        {
            KeyDisplayText = "Ctrl + Alt + H",
            Action = HotkeyActionType.ToggleHdr,
            TargetMonitorId = hdrMonitor.Id
        });
        await Task.Delay(30);

        Assert.True(hdrMonitor.IsHdrEnabled);
        Assert.False(nonHdrMonitor.IsHdrEnabled);
        Assert.Equal(1, hdr.CallCount);
        Assert.Equal("HDR ON", osd.LastInputName);
    }

    private static DisplayMonitorInfo CreateMonitor(string deviceName, bool hdrSupported, bool hdrEnabled) => new()
    {
        Index = 1,
        Id = $"ID-{deviceName}",
        DeviceName = deviceName,
        FriendlyName = $"Display {deviceName}",
        PhysicalDescription = "Test",
        MonitorHandle = 1,
        PhysicalMonitorIndex = 0,
        Bounds = new MonitorBounds(0, 0, 1920, 1080),
        IsPrimary = true,
        IsDdcSupported = true,
        IsHdrSupported = hdrSupported,
        IsHdrEnabled = hdrEnabled,
        Brightness = new VcpFeatureValue(VcpCode.Brightness, 70, 100, true)
    };

    private sealed class ImmediateDispatcherService : IDispatcherService
    {
        public void InvokeAsync(Func<Task> action) => _ = action();
    }

    private sealed class FakeHdrService : IHdrService
    {
        public bool Result { get; set; } = true;
        public int CallCount { get; private set; }
        public (string DeviceName, bool Enable)? LastCall { get; private set; }

        public Task<bool> SetHdrEnabledAsync(string deviceName, bool enable, CancellationToken cancellationToken = default)
        {
            CallCount++;
            LastCall = (deviceName, enable);
            return Task.FromResult(Result);
        }
    }

    private sealed class FakeOsdService : IOsdService
    {
        public string? LastInputName { get; private set; }
        public void ShowLevel(string monitorName, string actionLabel, double value, OsdIconKind iconKind, MonitorBounds targetBounds) { }
        public void ShowInputSwitch(string monitorName, string inputName, MonitorBounds targetBounds) => LastInputName = inputName;
    }

    private sealed class FakeHotkeyService : IHotkeyService
    {
        public event EventHandler<HotkeyBinding>? HotkeyTriggered;
        public HotkeyRegistrationResult RegisterAll(IEnumerable<HotkeyBinding> bindings) => new(0, []);
        public void RaiseTriggered(HotkeyBinding binding) => HotkeyTriggered?.Invoke(this, binding);
        public void UnregisterAll() { }
        public void Dispose() { }
    }

    private sealed class FakeDdcCiService : IDdcCiService
    {
        public Task<MonitorDdcSnapshot> ReadInitialSnapshotAsync(nint monitorHandle, uint physicalMonitorIndex, CancellationToken cancellationToken = default)
            => Task.FromResult(new MonitorDdcSnapshot(null, null, null, null));
        public Task<VcpFeatureValue?> GetVcpFeatureAsync(nint monitorHandle, uint physicalMonitorIndex, byte vcpCode, CancellationToken cancellationToken = default)
            => Task.FromResult<VcpFeatureValue?>(null);
        public Task<bool> SetVcpFeatureAsync(nint monitorHandle, uint physicalMonitorIndex, byte vcpCode, uint newValue, CancellationToken cancellationToken = default)
            => Task.FromResult(true);
        public Task<bool> SetVcpFeatureDebouncedAsync(string monitorId, nint monitorHandle, uint physicalMonitorIndex, byte vcpCode, uint newValue, TimeSpan? delay = null, CancellationToken cancellationToken = default)
            => Task.FromResult(true);
        public Task<string?> GetCapabilitiesAsync(nint monitorHandle, uint physicalMonitorIndex, CancellationToken cancellationToken = default)
            => Task.FromResult<string?>(null);
        public void Dispose() { }
    }

    private sealed class FakeWmiBrightnessService : IWmiBrightnessService
    {
        public Task<IReadOnlyList<WmiBrightnessMonitorInfo>> GetBrightnessMonitorsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<WmiBrightnessMonitorInfo>>([]);
        public Task<bool> SetBrightnessDebouncedAsync(string monitorId, string instanceName, byte brightness, TimeSpan? delay = null, CancellationToken cancellationToken = default)
            => Task.FromResult(true);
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
