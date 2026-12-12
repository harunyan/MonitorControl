using MonitorControl.Models;
using MonitorControl.Services;
using MonitorControl.ViewModels;

namespace MonitorControl.Tests;

/// <summary>
/// 全ディスプレイ一括 OFF（省電力）機能のコマンドおよびホットキー実行を検証する単体テストです。
/// </summary>
public sealed class DisplayPowerTests
{
    [Fact]
    public async Task MainWindowViewModel_TurnOffDisplaysCommand_CallsDisplayPowerService()
    {
        var powerSvc = new FakeDisplayPowerService { IsSupported = true };
        var settings = new FakeSettingsService();
        var dispatcher = new ImmediateDispatcherService();
        var hotkeySettings = new HotkeySettingsViewModel(
            new FakeHotkeyService(),
            settings,
            new FakeOsdService(),
            dispatcher,
            powerSvc);

        var vm = new MainWindowViewModel(
            new FakeMonitorService(),
            new FakeDdcCiService(),
            new FakeWmiBrightnessService(),
            settings,
            new FakeThemeService(),
            new FakeStartupService(),
            new FakeUpdateService(),
            dispatcher,
            hotkeySettings,
            displayPowerService: powerSvc);

        Assert.True(vm.IsDisplayPowerOffSupported);
        await vm.TurnOffDisplaysCommand.ExecuteAsync(null);
        Assert.Equal(1, powerSvc.CallCount);
    }

    [Fact]
    public async Task HotkeySettingsViewModel_TurnOffDisplays_AddsAndExecutesEvenWithoutMonitors()
    {
        var powerSvc = new FakeDisplayPowerService { IsSupported = true };
        var hotkeySvc = new FakeHotkeyService();
        var settings = new FakeSettingsService();
        var vm = new HotkeySettingsViewModel(
            hotkeySvc,
            settings,
            new FakeOsdService(),
            new ImmediateDispatcherService(),
            powerSvc);

        vm.SelectedActionOption = vm.ActionOptions.First(a => a.Action == HotkeyActionType.TurnOffDisplays);
        vm.SetCapturedKey(0x0003, 0x4F, "Ctrl + Alt + O");
        await vm.AddHotkeyCommand.ExecuteAsync(null);

        Assert.Single(vm.Hotkeys);
        Assert.Null(vm.Hotkeys[0].Model.TargetMonitorId);
        Assert.Equal(LocalizationService.Current["ActionTurnOffDisplays"], vm.Hotkeys[0].ActionDisplayText);

        vm.TestHotkeyCommand.Execute(vm.Hotkeys[0]);
        await Task.Delay(30);
        Assert.Equal(1, powerSvc.CallCount);
    }

    private sealed class FakeDisplayPowerService : IDisplayPowerService
    {
        public bool IsSupported { get; set; }
        public int CallCount { get; private set; }

        public Task TurnOffDisplaysAsync(TimeSpan? delay = null, CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class ImmediateDispatcherService : IDispatcherService
    {
        public void InvokeAsync(Func<Task> action) => _ = action();
    }

    private sealed class FakeMonitorService : IMonitorService
    {
        public event EventHandler? MonitorsChanged { add { } remove { } }
        public event EventHandler? PowerResumed { add { } remove { } }
        public Task<IReadOnlyList<DisplayMonitorInfo>> GetMonitorsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<DisplayMonitorInfo>>([]);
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
        public MonitorSettings GetOrCreateMonitorSettings(string monitorId) => new();
        public void MigrateMonitorSettingsIfNeeded(string legacyMonitorId, string stableMonitorId) { }
        public void Save() { }
        public Task SaveAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeThemeService : IThemeService
    {
        public void ApplyTheme(AppThemeMode mode) { }
    }

    private sealed class FakeStartupService : IStartupService
    {
        public bool IsEnabled => false;
        public void SetEnabled(bool enabled) { }
    }

    private sealed class FakeUpdateService : IUpdateService
    {
        public Task<UpdateInfo?> CheckForUpdateAsync(CancellationToken cancellationToken = default) => Task.FromResult<UpdateInfo?>(null);
        public Task ApplyUpdateAndRestartAsync(UpdateInfo updateInfo, IProgress<string>? progress = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeHotkeyService : IHotkeyService
    {
        public event EventHandler<HotkeyBinding>? HotkeyTriggered { add { } remove { } }
        public HotkeyRegistrationResult RegisterAll(IEnumerable<HotkeyBinding> bindings) => new(0, []);
        public void UnregisterAll() { }
        public void Dispose() { }
    }

    private sealed class FakeOsdService : IOsdService
    {
        public void ShowLevel(string monitorName, string actionLabel, double value, OsdIconKind iconKind, MonitorBounds targetBounds) { }
        public void ShowInputSwitch(string monitorName, string inputName, MonitorBounds targetBounds) { }
    }
}
