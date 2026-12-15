using MonitorControl.Models;
using MonitorControl.Services;
using MonitorControl.ViewModels;

namespace MonitorControl.Tests;

/// <summary>
/// MainWindowViewModel のモニター管理・並び替え・設定変更・更新チェックを検証する単体テストです。
/// </summary>
public sealed class MainWindowViewModelTests
{
    [Fact]
    public async Task Initialize_SortsMonitorsBySavedOrder_AndSelectsFirst()
    {
        var settings = new FakeSettingsService();
        settings.GetOrCreateMonitorSettings("MON-B").SortOrder = 0;
        settings.GetOrCreateMonitorSettings("MON-A").SortOrder = 1;

        var monitorService = new FakeMonitorService(
        [
            CreateMonitor("MON-A", "Monitor A", 0, 0, isPrimary: true, brightness: 80),
            CreateMonitor("MON-B", "Monitor B", 1920, 0, isPrimary: false, brightness: 60)
        ]);

        var vm = CreateViewModel(monitorService, settings);
        await Task.Delay(50);

        Assert.Equal(2, vm.Monitors.Count);
        Assert.Equal("MON-B", vm.Monitors[0].Id);
        Assert.Equal("MON-A", vm.Monitors[1].Id);
        Assert.Equal(1, vm.Monitors[0].Index);
        Assert.Equal(2, vm.Monitors[1].Index);
        Assert.Same(vm.Monitors[0], vm.SelectedMonitor);
        Assert.True(vm.Monitors[0].IsSelected);
        Assert.False(vm.Monitors[1].IsSelected);
    }

    [Fact]
    public async Task SelectAndMoveMonitorOrder_UpdatesIndicesAndSavesSortOrder()
    {
        var settings = new FakeSettingsService();
        var monitorService = new FakeMonitorService(
        [
            CreateMonitor("MON-1", "Monitor 1", 0, 0, isPrimary: true, brightness: 100),
            CreateMonitor("MON-2", "Monitor 2", 1920, 0, isPrimary: false, brightness: 100)
        ]);

        var vm = CreateViewModel(monitorService, settings);
        await Task.Delay(50);

        vm.SelectMonitorCommand.Execute(vm.Monitors[1]);
        Assert.Same(vm.Monitors[1], vm.SelectedMonitor);
        Assert.False(vm.Monitors[0].IsSelected);
        Assert.True(vm.Monitors[1].IsSelected);

        await vm.MoveSelectedMonitorEarlierCommand.ExecuteAsync(null);
        Assert.Equal("MON-2", vm.Monitors[0].Id);
        Assert.Equal("MON-1", vm.Monitors[1].Id);
        Assert.Equal(0, settings.GetOrCreateMonitorSettings("MON-2").SortOrder);
        Assert.Equal(1, settings.GetOrCreateMonitorSettings("MON-1").SortOrder);

        await vm.MoveSelectedMonitorLaterCommand.ExecuteAsync(null);
        Assert.Equal("MON-1", vm.Monitors[0].Id);
        Assert.Equal("MON-2", vm.Monitors[1].Id);
    }

    [Fact]
    public async Task UpdateLayout_UpdatesCanvasDimensions_AndIgnoresInvalidSize()
    {
        var monitorService = new FakeMonitorService(
        [
            CreateMonitor("MON-1", "Monitor 1", 0, 0, isPrimary: true, brightness: 100)
        ]);

        var vm = CreateViewModel(monitorService);
        await Task.Delay(50);

        vm.UpdateLayout(800, 200);
        var widthBefore = vm.Monitors[0].CanvasWidth;
        Assert.True(widthBefore > 0);

        vm.UpdateLayout(0, 200);
        Assert.Equal(widthBefore, vm.Monitors[0].CanvasWidth);
    }

    [Fact]
    public async Task SettingsChanges_UpdateServicesAndHandleAutoStartError()
    {
        var settings = new FakeSettingsService();
        var theme = new FakeThemeService();
        var startup = new FakeStartupService();
        var monitorService = new FakeMonitorService([]);

        var vm = CreateViewModel(monitorService, settings, themeService: theme, startupService: startup);
        await Task.Delay(30);

        vm.SelectTabCommand.Execute("1");
        Assert.Equal(1, vm.SelectedTabIndex);

        vm.SelectedThemeOption = vm.ThemeOptions.First(t => t.Mode == AppThemeMode.Dark);
        Assert.Equal(AppThemeMode.Dark, theme.AppliedMode);
        Assert.Equal(AppThemeMode.Dark, settings.Current.Theme);

        vm.SelectedLanguageOption = vm.LanguageOptions.First(l => l.Language == AppLanguage.English);
        Assert.Equal(AppLanguage.English, settings.Current.Language);

        vm.IsAutoStartEnabled = true;
        Assert.True(startup.IsEnabled);

        startup.ThrowOnSet = true;
        vm.IsAutoStartEnabled = false;
        Assert.True(vm.IsAutoStartEnabled);

        LocalizationService.Current.SetLanguage(AppLanguage.System);
    }

    [Fact]
    public async Task UpdateCheck_DetectsUpdate_RespectsCooldown_AndInstalls()
    {
        var update = new FakeUpdateService
        {
            NextUpdate = new UpdateInfo(new Version(9, 9, 9), "9.9.9", "https://example.com/app.zip", "https://example.com/release")
        };
        var monitorService = new FakeMonitorService([]);
        var vm = CreateViewModel(monitorService, updateService: update);
        var exitRequested = false;
        vm.ExitForUpdateRequested += (_, _) => exitRequested = true;
        await Task.Delay(30);

        await vm.CheckForUpdateIfNeededAsync();
        Assert.True(vm.IsUpdateAvailable);
        Assert.Equal(1, update.CheckCount);

        // クールダウン期間内は再チェックされない
        await vm.CheckForUpdateIfNeededAsync();
        Assert.Equal(1, update.CheckCount);

        vm.DismissUpdateCommand.Execute(null);
        Assert.False(vm.IsUpdateAvailable);

        await vm.InstallUpdateCommand.ExecuteAsync(null);
        Assert.True(update.Applied);
        Assert.True(exitRequested);
    }

    [Fact]
    public async Task MonitorsChanged_RefreshesAndRestoresSavedBrightness()
    {
        var settings = new FakeSettingsService();
        settings.GetOrCreateMonitorSettings("MON-1").SavedBrightness = 40;
        var ddc = new FakeDdcCiService();
        var monitorService = new FakeMonitorService(
        [
            CreateMonitor("MON-1", "REGZA RM-G277R", 0, 0, isPrimary: true, brightness: 100)
        ]);

        var vm = CreateViewModel(monitorService, settings, ddc);
        await Task.Delay(60);

        Assert.Equal(40, vm.Monitors[0].Brightness);
        ddc.Writes.Clear();

        // 再接続でモニターが 100% を報告しても保存値 40 に復元される
        monitorService.Monitors =
        [
            CreateMonitor("MON-1", "REGZA RM-G277R", 0, 0, isPrimary: true, brightness: 100)
        ];
        monitorService.RaiseMonitorsChanged();
        await Task.Delay(80);

        Assert.Equal(40, vm.Monitors[0].Brightness);
        Assert.Contains(ddc.Writes, w => w.VcpCode == VcpCode.Brightness && w.NewValue == 40);
    }

    [Fact]
    public async Task UpdateInstallFailureAndLanguageChange_UpdateStatusMessage()
    {
        var update = new FakeUpdateService
        {
            NextUpdate = new UpdateInfo(new Version(9, 9, 9), "v9.9.9", "https://example.com/app.zip", "https://example.com/release"),
            ThrowOnApply = true
        };
        var monitorService = new FakeMonitorService([]);
        var vm = CreateViewModel(monitorService, updateService: update);
        await Task.Delay(30);

        // AvailableUpdate が null の場合は安全に無視される
        await vm.InstallUpdateCommand.ExecuteAsync(null);
        vm.OpenReleasePageCommand.Execute(null);
        Assert.False(vm.IsUpdating);

        await vm.CheckForUpdateIfNeededAsync();
        Assert.True(vm.IsUpdateAvailable);

        // 言語変更時に UpdateMessage が更新される
        vm.SelectedLanguageOption = vm.LanguageOptions.First(l => l.Language == AppLanguage.English);
        Assert.Contains("9.9.9", vm.UpdateMessage);

        // 更新適用が失敗したら IsUpdating が戻りエラーメッセージが表示される
        await vm.InstallUpdateCommand.ExecuteAsync(null);
        Assert.False(vm.IsUpdating);
        Assert.Contains("apply error", vm.UpdateMessage);

        LocalizationService.Current.SetLanguage(AppLanguage.System);
    }

    [Fact]
    public async Task RefreshMonitors_HandlesException_AndOrderBoundaryGuards()
    {
        var monitorService = new FakeMonitorService([]) { ThrowOnGet = true };
        var vm = CreateViewModel(monitorService);
        await Task.Delay(40);

        Assert.Contains("scan failed", vm.StatusMessage);

        // モニター未選択時のガード
        vm.SelectMonitorCommand.Execute(null);
        await vm.MoveSelectedMonitorEarlierCommand.ExecuteAsync(null);
        await vm.MoveSelectedMonitorLaterCommand.ExecuteAsync(null);

        // 1台のみでは先頭/末尾移動が無効
        monitorService.ThrowOnGet = false;
        monitorService.Monitors = [CreateMonitor("MON-1", "Monitor 1", 0, 0, isPrimary: true, brightness: 50)];
        await vm.RefreshMonitorsCommand.ExecuteAsync(null);
        Assert.False(vm.MoveSelectedMonitorEarlierCommand.CanExecute(null));
        Assert.False(vm.MoveSelectedMonitorLaterCommand.CanExecute(null));
    }

    [Fact]
    public async Task ContextMenuToggle_UpdatesServiceAndRevertsOnError()
    {
        var contextMenu = new FakeContextMenuService();
        var monitorService = new FakeMonitorService([]);
        var vm = CreateViewModel(monitorService, contextMenuService: contextMenu);
        await Task.Delay(30);

        Assert.True(vm.IsContextMenuSupported);
        Assert.False(vm.IsContextMenuEnabled);

        vm.IsContextMenuEnabled = true;
        Assert.True(contextMenu.IsEnabled);
        Assert.Equal(LocalizationService.Current["ContextMenuEnabled"], vm.StatusMessage);

        contextMenu.ThrowOnSet = true;
        vm.IsContextMenuEnabled = false;
        Assert.True(vm.IsContextMenuEnabled);
        Assert.Contains("Registry error", vm.StatusMessage);
    }

    private static MainWindowViewModel CreateViewModel(
        FakeMonitorService monitorService,
        FakeSettingsService? settingsService = null,
        FakeDdcCiService? ddcCiService = null,
        FakeThemeService? themeService = null,
        FakeStartupService? startupService = null,
        FakeUpdateService? updateService = null,
        FakeContextMenuService? contextMenuService = null)
    {
        var settings = settingsService ?? new FakeSettingsService();
        var ddc = ddcCiService ?? new FakeDdcCiService();
        var wmi = new FakeWmiBrightnessService();
        var theme = themeService ?? new FakeThemeService();
        var startup = startupService ?? new FakeStartupService();
        var update = updateService ?? new FakeUpdateService();
        var dispatcher = new ImmediateDispatcherService();
        var hotkeySettings = new HotkeySettingsViewModel(
            new FakeHotkeyService(),
            settings,
            new FakeOsdService(),
            dispatcher);

        return new MainWindowViewModel(
            monitorService,
            ddc,
            wmi,
            settings,
            theme,
            startup,
            update,
            dispatcher,
            hotkeySettings,
            contextMenuService: contextMenuService);
    }

    private static DisplayMonitorInfo CreateMonitor(
        string id,
        string name,
        int left,
        int top,
        bool isPrimary,
        uint brightness) => new()
        {
            Index = 1,
            Id = id,
            DeviceName = @"\\.\DISPLAY1",
            FriendlyName = name,
            PhysicalDescription = "Test Monitor",
            MonitorHandle = 1,
            PhysicalMonitorIndex = 0,
            Bounds = new MonitorBounds(left, top, 1920, 1080),
            IsPrimary = isPrimary,
            IsDdcSupported = true,
            Brightness = new VcpFeatureValue(VcpCode.Brightness, brightness, 100, true),
            Contrast = new VcpFeatureValue(VcpCode.Contrast, 50, 100, true)
        };

    private sealed class ImmediateDispatcherService : IDispatcherService
    {
        public void InvokeAsync(Func<Task> action) => _ = action();
    }

    private sealed class FakeMonitorService(IReadOnlyList<DisplayMonitorInfo> initialMonitors) : IMonitorService
    {
        public IReadOnlyList<DisplayMonitorInfo> Monitors { get; set; } = initialMonitors;
        public bool ThrowOnGet { get; set; }
        public event EventHandler? MonitorsChanged;
        public event EventHandler? PowerResumed { add { } remove { } }

        public Task<IReadOnlyList<DisplayMonitorInfo>> GetMonitorsAsync(CancellationToken cancellationToken = default)
        {
            if (ThrowOnGet)
            {
                throw new InvalidOperationException("scan failed");
            }

            return Task.FromResult(Monitors);
        }

        public void RaiseMonitorsChanged() => MonitorsChanged?.Invoke(this, EventArgs.Empty);

        public void Dispose()
        {
        }
    }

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

        public void MigrateMonitorSettingsIfNeeded(string legacyMonitorId, string stableMonitorId)
        {
        }

        public void Save()
        {
        }

        public Task SaveAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeThemeService : IThemeService
    {
        public AppThemeMode? AppliedMode { get; private set; }

        public void ApplyTheme(AppThemeMode mode) => AppliedMode = mode;
    }

    private sealed class FakeStartupService : IStartupService
    {
        public bool IsEnabled { get; private set; }
        public bool ThrowOnSet { get; set; }

        public void SetEnabled(bool enabled)
        {
            if (ThrowOnSet)
            {
                throw new InvalidOperationException("Access denied");
            }

            IsEnabled = enabled;
        }
    }

    private sealed class FakeUpdateService : IUpdateService
    {
        public UpdateInfo? NextUpdate { get; set; }
        public int CheckCount { get; private set; }
        public bool Applied { get; private set; }
        public bool ThrowOnApply { get; set; }

        public Task<UpdateInfo?> CheckForUpdateAsync(CancellationToken cancellationToken = default)
        {
            CheckCount++;
            return Task.FromResult(NextUpdate);
        }

        public Task ApplyUpdateAndRestartAsync(UpdateInfo updateInfo, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
        {
            if (ThrowOnApply)
            {
                throw new InvalidOperationException("apply error");
            }

            Applied = true;
            return Task.CompletedTask;
        }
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

    private sealed class FakeContextMenuService : IContextMenuService
    {
        public bool IsSupported => true;
        public bool IsEnabled { get; private set; }
        public bool ThrowOnSet { get; set; }

        public void SetEnabled(bool enabled)
        {
            if (ThrowOnSet)
            {
                throw new InvalidOperationException("Registry error");
            }

            IsEnabled = enabled;
        }
    }
}
