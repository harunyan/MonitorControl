using MonitorControl.Models;
using MonitorControl.Services;
using MonitorControl.ViewModels;

namespace MonitorControl.Tests;

/// <summary>
/// HotkeySettingsViewModel の登録・削除・テスト実行・OSD 連携を検証する単体テストです。
/// </summary>
public sealed class HotkeySettingsViewModelTests
{
    [Fact]
    public async Task AddAndRemoveHotkey_UpdatesSettingsAndRegistrations()
    {
        var hotkeySvc = new FakeHotkeyService();
        var settings = new FakeSettingsService();
        var osd = new FakeOsdService();
        var vm = new HotkeySettingsViewModel(hotkeySvc, settings, osd, new ImmediateDispatcherService());

        // キー未入力時は追加されない
        await vm.AddHotkeyCommand.ExecuteAsync(null);
        Assert.Empty(vm.Hotkeys);

        vm.SetCapturedKey(0x0002, 0x26, "Ctrl + Up");
        vm.SelectedStepPercent = 20;
        await vm.AddHotkeyCommand.ExecuteAsync(null);

        Assert.Single(vm.Hotkeys);
        Assert.Single(settings.Current.Hotkeys);
        Assert.Equal(string.Empty, vm.CapturedKeyText);
        Assert.True(hotkeySvc.RegisterCount >= 2);

        // トグル無効化で再登録が走る
        var countBeforeToggle = hotkeySvc.RegisterCount;
        vm.Hotkeys[0].IsEnabled = false;
        Assert.False(settings.Current.Hotkeys[0].IsEnabled);
        Assert.True(hotkeySvc.RegisterCount > countBeforeToggle);

        await vm.RemoveHotkeyCommand.ExecuteAsync(vm.Hotkeys[0]);
        Assert.Empty(vm.Hotkeys);
        Assert.Empty(settings.Current.Hotkeys);
    }

    [Fact]
    public async Task TriggeredHotkeys_AdjustBrightnessContrastAndSwitchInputs()
    {
        var hotkeySvc = new FakeHotkeyService();
        var settings = new FakeSettingsService();
        var osd = new FakeOsdService();
        var ddc = new FakeDdcCiService();
        var wmi = new FakeWmiBrightnessService();

        var monitorInfo = new DisplayMonitorInfo
        {
            Index = 1,
            Id = "MON-1",
            DeviceName = @"\\.\DISPLAY1",
            FriendlyName = "Test Display",
            PhysicalDescription = "Test",
            MonitorHandle = 1,
            PhysicalMonitorIndex = 0,
            Bounds = new MonitorBounds(0, 0, 1920, 1080),
            IsPrimary = true,
            IsDdcSupported = true,
            Brightness = new VcpFeatureValue(VcpCode.Brightness, 50, 100, true),
            Contrast = new VcpFeatureValue(VcpCode.Contrast, 50, 100, true),
            InputSource = new VcpFeatureValue(VcpCode.InputSource, 0x11, 100, false),
            SupportedInputSources =
            [
                new InputSourceOption(0x11, "HDMI-1"),
                new InputSourceOption(0x12, "HDMI-2")
            ]
        };

        var monitorVm = new MonitorItemViewModel(monitorInfo, ddc, wmi, settings) { Index = 1 };
        var vm = new HotkeySettingsViewModel(hotkeySvc, settings, osd, new ImmediateDispatcherService());
        vm.UpdateMonitors([monitorVm]);

        // 輝度アップ (+10)
        hotkeySvc.RaiseTriggered(new HotkeyBinding
        {
            KeyDisplayText = "Ctrl + Up",
            Action = HotkeyActionType.BrightnessUp,
            StepPercent = 10
        });
        await Task.Delay(30);
        Assert.Equal(60, monitorVm.Brightness);
        Assert.Equal(OsdIconKind.Brightness, osd.LastLevelIcon);

        // コントラストダウン (-10)
        hotkeySvc.RaiseTriggered(new HotkeyBinding
        {
            KeyDisplayText = "Ctrl + Down",
            Action = HotkeyActionType.ContrastDown,
            StepPercent = 10
        });
        await Task.Delay(30);
        Assert.Equal(40, monitorVm.Contrast);
        Assert.Equal(OsdIconKind.Contrast, osd.LastLevelIcon);

        // 入力サイクル切替 (0x11 -> 0x12)
        hotkeySvc.RaiseTriggered(new HotkeyBinding
        {
            KeyDisplayText = "Ctrl + Tab",
            Action = HotkeyActionType.CycleInput
        });
        await Task.Delay(30);
        Assert.Contains(ddc.Writes, w => w.VcpCode == VcpCode.InputSource && w.NewValue == 0x12);
        Assert.Equal("HDMI-2", osd.LastInputName);
    }

    [Fact]
    public async Task SingleMonitorAndAllMonitorsSwitchInput_ValidatesAndExecutes()
    {
        var hotkeySvc = new FakeHotkeyService();
        var settings = new FakeSettingsService();
        var osd = new FakeOsdService();
        var ddc = new FakeDdcCiService();
        var wmi = new FakeWmiBrightnessService();

        var monitorInfo = new DisplayMonitorInfo
        {
            Index = 1,
            Id = "MON-1",
            DeviceName = @"\\.\DISPLAY1",
            FriendlyName = "Test Display",
            PhysicalDescription = "Test",
            MonitorHandle = 1,
            PhysicalMonitorIndex = 0,
            Bounds = new MonitorBounds(0, 0, 1920, 1080),
            IsPrimary = true,
            IsDdcSupported = true,
            Brightness = new VcpFeatureValue(VcpCode.Brightness, 50, 100, true),
            SupportedInputSources =
            [
                new InputSourceOption(0x11, "HDMI-1"),
                new InputSourceOption(0x12, "HDMI-2")
            ]
        };

        var monitorVm = new MonitorItemViewModel(monitorInfo, ddc, wmi, settings) { Index = 1 };
        var vm = new HotkeySettingsViewModel(hotkeySvc, settings, osd, new ImmediateDispatcherService());
        vm.UpdateMonitors([monitorVm]);

        vm.SelectedActionOption = vm.ActionOptions.First(a => a.Action == HotkeyActionType.SwitchInput);
        Assert.True(vm.IsAllMonitorsSwitchInput);
        Assert.Single(vm.MonitorInputMappings);

        // 全モニター切替で入力未選択時は追加されない
        vm.SetCapturedKey(0x0002, 0x31, "Ctrl + 1");
        await vm.AddHotkeyCommand.ExecuteAsync(null);
        Assert.Empty(vm.Hotkeys);

        // モニター別入力を選択して追加 -> TestHotkeyCommand で実行
        vm.MonitorInputMappings[0].SelectedChoice = vm.MonitorInputMappings[0].Choices[2];
        await vm.AddHotkeyCommand.ExecuteAsync(null);
        Assert.Single(vm.Hotkeys);

        vm.TestHotkeyCommand.Execute(vm.Hotkeys[0]);
        await Task.Delay(30);
        Assert.Contains(ddc.Writes, w => w.VcpCode == VcpCode.InputSource && w.NewValue == 0x12);
    }

    [Fact]
    public async Task RemoveToggleAndConflict_UpdatesCollectionAndStatus()
    {
        var hotkeySvc = new FakeHotkeyService();
        var settings = new FakeSettingsService();
        var osd = new FakeOsdService();
        var vm = new HotkeySettingsViewModel(hotkeySvc, settings, osd, new ImmediateDispatcherService());

        vm.SetCapturedKey(0x0002, 0x31, "Ctrl + 1");
        await vm.AddHotkeyCommand.ExecuteAsync(null);
        Assert.Single(vm.Hotkeys);

        // トグル無効化すると登録数が減る
        vm.Hotkeys[0].IsEnabled = false;
        Assert.Contains("0", vm.StatusMessage);

        // 登録競合時は警告メッセージが表示される
        hotkeySvc.FailFirstBinding = true;
        vm.Hotkeys[0].IsEnabled = true;
        Assert.Contains("Ctrl + 1", vm.StatusMessage);

        // 削除すると設定からも消える
        hotkeySvc.FailFirstBinding = false;
        await vm.RemoveHotkeyCommand.ExecuteAsync(vm.Hotkeys[0]);
        Assert.Empty(vm.Hotkeys);
        Assert.Empty(settings.Current.Hotkeys);

        await vm.RemoveHotkeyCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task SingleMonitorSwitchInput_Contrast_AndCycleInput_WorkCorrectly()
    {
        var hotkeySvc = new FakeHotkeyService();
        var settings = new FakeSettingsService();
        var osd = new FakeOsdService();
        var ddc = new FakeDdcCiService();
        var wmi = new FakeWmiBrightnessService();

        var monitorInfo = new DisplayMonitorInfo
        {
            Index = 1,
            Id = "MON-1",
            DeviceName = @"\\.\DISPLAY1",
            FriendlyName = "Test Display",
            PhysicalDescription = "Test",
            MonitorHandle = 1,
            PhysicalMonitorIndex = 0,
            Bounds = new MonitorBounds(0, 0, 1920, 1080),
            IsPrimary = true,
            IsDdcSupported = true,
            Brightness = new VcpFeatureValue(VcpCode.Brightness, 50, 100, true),
            Contrast = new VcpFeatureValue(VcpCode.Contrast, 50, 100, true),
            InputSource = new VcpFeatureValue(VcpCode.InputSource, 0x11, 100, false),
            SupportedInputSources =
            [
                new InputSourceOption(0x11, "HDMI-1"),
                new InputSourceOption(0x12, "HDMI-2")
            ]
        };

        var monitorVm = new MonitorItemViewModel(monitorInfo, ddc, wmi, settings) { Index = 1 };
        var vm = new HotkeySettingsViewModel(hotkeySvc, settings, osd, new ImmediateDispatcherService());
        vm.UpdateMonitors([monitorVm]);

        // 単一モニター指定で SwitchInput を追加・実行
        vm.SelectedTargetOption = vm.TargetOptions.First(t => t.MonitorId == "MON-1");
        vm.SelectedActionOption = vm.ActionOptions.First(a => a.Action == HotkeyActionType.SwitchInput);
        Assert.Equal(2, vm.AvailableInputOptions.Count);
        vm.SelectedInputOption = vm.AvailableInputOptions[1];
        vm.SetCapturedKey(0x0002, 0x32, "Ctrl + 2");
        await vm.AddHotkeyCommand.ExecuteAsync(null);

        // ContrastDown / CycleInput を追加・実行
        vm.SelectedActionOption = vm.ActionOptions.First(a => a.Action == HotkeyActionType.ContrastDown);
        vm.SetCapturedKey(0x0002, 0x33, "Ctrl + 3");
        await vm.AddHotkeyCommand.ExecuteAsync(null);

        vm.SelectedActionOption = vm.ActionOptions.First(a => a.Action == HotkeyActionType.CycleInput);
        vm.SetCapturedKey(0x0002, 0x34, "Ctrl + 4");
        await vm.AddHotkeyCommand.ExecuteAsync(null);

        vm.RefreshLocalizedText();
        Assert.Equal(3, vm.Hotkeys.Count);

        vm.TestHotkeyCommand.Execute(vm.Hotkeys[1]); // ContrastDown
        await Task.Delay(30);
        Assert.Equal(OsdIconKind.Contrast, osd.LastLevelIcon);

        vm.TestHotkeyCommand.Execute(vm.Hotkeys[2]); // CycleInput (0x11 -> 0x12)
        await Task.Delay(30);
        Assert.Equal("HDMI-2", osd.LastInputName);

        // 対象モニターが存在しない場合は安全にスキップされる
        hotkeySvc.RaiseTriggered(new HotkeyBinding
        {
            TargetMonitorId = "UNKNOWN",
            Action = HotkeyActionType.BrightnessUp,
            StepPercent = 10
        });
        await Task.Delay(20);
    }

    [Fact]
    public async Task SetBrightnessAndContrast_AppliesSpecifiedValuesToTargetMonitor()
    {
        var hotkeySvc = new FakeHotkeyService();
        var settings = new FakeSettingsService();
        var osd = new FakeOsdService();
        var ddc = new FakeDdcCiService();
        var wmi = new FakeWmiBrightnessService();

        var mon1 = new MonitorItemViewModel(new DisplayMonitorInfo
        {
            Index = 1,
            Id = "MON-1",
            DeviceName = @"\\.\DISPLAY1",
            FriendlyName = "Display 1",
            PhysicalDescription = "Display 1",
            MonitorHandle = 1,
            PhysicalMonitorIndex = 0,
            Bounds = new MonitorBounds(0, 0, 1920, 1080),
            IsPrimary = true,
            IsDdcSupported = true,
            Brightness = new VcpFeatureValue(VcpCode.Brightness, 80, 100, true),
            Contrast = new VcpFeatureValue(VcpCode.Contrast, 80, 100, true)
        }, ddc, wmi, settings) { Index = 1 };

        var mon2 = new MonitorItemViewModel(new DisplayMonitorInfo
        {
            Index = 2,
            Id = "MON-2",
            DeviceName = @"\\.\DISPLAY2",
            FriendlyName = "Display 2",
            PhysicalDescription = "Display 2",
            MonitorHandle = 2,
            PhysicalMonitorIndex = 0,
            Bounds = new MonitorBounds(1920, 0, 1920, 1080),
            IsPrimary = false,
            IsDdcSupported = true,
            Brightness = new VcpFeatureValue(VcpCode.Brightness, 90, 100, true),
            Contrast = new VcpFeatureValue(VcpCode.Contrast, 90, 100, true)
        }, ddc, wmi, settings) { Index = 2 };

        var vm = new HotkeySettingsViewModel(hotkeySvc, settings, osd, new ImmediateDispatcherService());
        vm.UpdateMonitors([mon1, mon2]);

        vm.SelectedTargetOption = vm.TargetOptions.First(t => t.MonitorId == "MON-1");
        vm.SelectedActionOption = vm.ActionOptions.First(a => a.Action == HotkeyActionType.SetBrightnessAndContrast);
        Assert.True(vm.IsSetBrightnessContrastAction);

        // 両方無効時は追加できない
        vm.ApplyTargetBrightness = false;
        vm.ApplyTargetContrast = false;
        vm.SetCapturedKey(0x0002, 0x35, "Ctrl + 5");
        await vm.AddHotkeyCommand.ExecuteAsync(null);
        Assert.Empty(vm.Hotkeys);

        // 輝度 35%・コントラスト 65% で登録して実行
        vm.ApplyTargetBrightness = true;
        vm.TargetBrightnessValue = 35;
        vm.ApplyTargetContrast = true;
        vm.TargetContrastValue = 65;
        await vm.AddHotkeyCommand.ExecuteAsync(null);
        Assert.Single(vm.Hotkeys);

        vm.TestHotkeyCommand.Execute(vm.Hotkeys[0]);
        await Task.Delay(30);

        Assert.Equal(35, mon1.Brightness);
        Assert.Equal(65, mon1.Contrast);
        Assert.Equal(90, mon2.Brightness);
        Assert.Equal(90, mon2.Contrast);

        // コントラストのみ変更するホットキー
        vm.ApplyTargetBrightness = false;
        vm.ApplyTargetContrast = true;
        vm.TargetContrastValue = 40;
        vm.SetCapturedKey(0x0002, 0x36, "Ctrl + 6");
        await vm.AddHotkeyCommand.ExecuteAsync(null);
        vm.TestHotkeyCommand.Execute(vm.Hotkeys[1]);
        await Task.Delay(30);
        Assert.Equal(35, mon1.Brightness);
        Assert.Equal(40, mon1.Contrast);
        Assert.Equal(OsdIconKind.Contrast, osd.LastLevelIcon);
    }

    private sealed class ImmediateDispatcherService : IDispatcherService
    {
        public void InvokeAsync(Func<Task> action) => _ = action();
    }

    private sealed class FakeHotkeyService : IHotkeyService
    {
        public int RegisterCount { get; private set; }
        public bool FailFirstBinding { get; set; }
        public event EventHandler<HotkeyBinding>? HotkeyTriggered;

        public HotkeyRegistrationResult RegisterAll(IEnumerable<HotkeyBinding> bindings)
        {
            RegisterCount++;
            var list = bindings.ToList();
            if (FailFirstBinding && list.Count > 0)
            {
                return new HotkeyRegistrationResult(0, [list[0]]);
            }

            return new HotkeyRegistrationResult(list.Count(b => b.IsEnabled), []);
        }

        public void RaiseTriggered(HotkeyBinding binding) => HotkeyTriggered?.Invoke(this, binding);
        public void UnregisterAll() { }
        public void Dispose() { }
    }

    private sealed class FakeOsdService : IOsdService
    {
        public OsdIconKind? LastLevelIcon { get; private set; }
        public string? LastInputName { get; private set; }

        public void ShowLevel(string monitorName, string actionLabel, double value, OsdIconKind iconKind, MonitorBounds targetBounds)
            => LastLevelIcon = iconKind;

        public void ShowInputSwitch(string monitorName, string inputName, MonitorBounds targetBounds)
            => LastInputName = inputName;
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
