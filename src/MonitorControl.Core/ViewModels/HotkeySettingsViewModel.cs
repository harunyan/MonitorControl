using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MonitorControl.Models;
using MonitorControl.Services;

namespace MonitorControl.ViewModels;

/// <summary>
/// ショートカットのアクション選択肢を表します。
/// </summary>
public sealed partial class HotkeyActionOption(HotkeyActionType action, string labelKey) : ObservableObject
{
    /// <summary>アクション種別。</summary>
    public HotkeyActionType Action { get; } = action;

    /// <summary>ローカライズキー。</summary>
    public string LabelKey { get; } = labelKey;

    /// <summary>現在の言語に応じた表示名。</summary>
    public string Label => LocalizationService.Current[LabelKey];

    /// <summary>言語変更時に表示名の再評価を通知します。</summary>
    public void NotifyLabelChanged() => OnPropertyChanged(nameof(Label));
}

/// <summary>
/// ショートカットの対象モニター選択肢を表します。
/// </summary>
public sealed record HotkeyTargetOption(string? MonitorId, string Label);

/// <summary>
/// 全モニター一括入力切替時の個別入力選択肢を表します。
/// </summary>
public sealed record InputSourceChoice(uint? Code, string Label);

/// <summary>
/// 全モニター一括入力切替におけるモニター 1 台分の切り替え先選択行です。
/// </summary>
public sealed partial class MonitorInputMappingViewModel : ObservableObject
{
    [ObservableProperty]
    private InputSourceChoice _selectedChoice;

    /// <summary>
    /// MonitorInputMappingViewModel を初期化します。
    /// </summary>
    public MonitorInputMappingViewModel(
        string monitorId,
        string monitorDisplayName,
        IReadOnlyList<InputSourceItemViewModel> availableInputs)
    {
        MonitorId = monitorId;
        MonitorDisplayName = monitorDisplayName;

        var list = new List<InputSourceChoice> { new(null, LocalizationService.Current["HotkeyDoNotChange"]) };
        foreach (var input in availableInputs)
        {
            list.Add(new InputSourceChoice(input.Code, input.DisplayLabel));
        }

        Choices = list;
        _selectedChoice = list[0];
    }

    /// <summary>対象モニター ID。</summary>
    public string MonitorId { get; }

    /// <summary>対象モニター表示名。</summary>
    public string MonitorDisplayName { get; }

    /// <summary>このモニターで選択可能な入力候補一覧。</summary>
    public IReadOnlyList<InputSourceChoice> Choices { get; }
}

/// <summary>
/// グローバルショートカットの設定管理とトリガー時のアクション実行・OSD 表示を担う ViewModel です。
/// </summary>
public sealed partial class HotkeySettingsViewModel : ObservableObject
{
    private readonly IHotkeyService _hotkeyService;
    private readonly ISettingsService _settingsService;
    private readonly IOsdService _osdService;
    private readonly IDispatcherService _dispatcherService;
    private readonly IDisplayPowerService? _displayPowerService;
    private IReadOnlyList<MonitorItemViewModel> _availableMonitors = [];

    [ObservableProperty]
    private uint _capturedModifiers;

    [ObservableProperty]
    private uint _capturedVirtualKey;

    [ObservableProperty]
    private string _capturedKeyText = string.Empty;

    [ObservableProperty]
    private HotkeyActionOption _selectedActionOption;

    [ObservableProperty]
    private HotkeyTargetOption? _selectedTargetOption;

    [ObservableProperty]
    private int _selectedStepPercent = 10;

    [ObservableProperty]
    private InputSourceItemViewModel? _selectedInputOption;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private bool _applyTargetBrightness = true;

    [ObservableProperty]
    private int _targetBrightnessValue = 50;

    [ObservableProperty]
    private bool _applyTargetContrast = true;

    [ObservableProperty]
    private int _targetContrastValue = 50;

    /// <summary>選択可能なアクション一覧。</summary>
    public IReadOnlyList<HotkeyActionOption> ActionOptions { get; } = BuildActionOptions();

    private static IReadOnlyList<HotkeyActionOption> BuildActionOptions()
    {
        var list = new List<HotkeyActionOption>
        {
            new(HotkeyActionType.BrightnessUp, "ActionBrightnessUp"),
            new(HotkeyActionType.BrightnessDown, "ActionBrightnessDown"),
            new(HotkeyActionType.ContrastUp, "ActionContrastUp"),
            new(HotkeyActionType.ContrastDown, "ActionContrastDown"),
            new(HotkeyActionType.SetBrightnessAndContrast, "ActionSetBrightnessAndContrast"),
            new(HotkeyActionType.SwitchInput, "ActionSwitchInput"),
            new(HotkeyActionType.CycleInput, "ActionCycleInput")
        };

        if (!OperatingSystem.IsMacOS())
        {
            list.Add(new(HotkeyActionType.ToggleHdr, "ActionToggleHdr"));
        }

        list.Add(new(HotkeyActionType.TurnOffDisplays, "ActionTurnOffDisplays"));
        return list;
    }

    /// <summary>輝度・コントラスト増減幅の選択肢（%）。</summary>
    public IReadOnlyList<int> StepOptions { get; } = [1, 2, 5, 10, 20];

    /// <summary>対象モニターの選択肢一覧。</summary>
    public ObservableCollection<HotkeyTargetOption> TargetOptions { get; } = [];

    /// <summary>単一モニター入力切替時に選択可能な入力ソース一覧。</summary>
    public ObservableCollection<InputSourceItemViewModel> AvailableInputOptions { get; } = [];

    /// <summary>全モニター一括入力切替時のモニター別入力指定一覧。</summary>
    public ObservableCollection<MonitorInputMappingViewModel> MonitorInputMappings { get; } = [];

    /// <summary>登録済みショートカット一覧。</summary>
    public ObservableCollection<HotkeyItemViewModel> Hotkeys { get; } = [];

    /// <summary>増減幅設定を表示するアクションかどうか。</summary>
    public bool IsStepAction => SelectedActionOption.Action is
        HotkeyActionType.BrightnessUp or
        HotkeyActionType.BrightnessDown or
        HotkeyActionType.ContrastUp or
        HotkeyActionType.ContrastDown;

    /// <summary>単一モニターの切り替え先入力選択を表示するかどうか。</summary>
    public bool IsSingleMonitorSwitchInput =>
        SelectedActionOption.Action == HotkeyActionType.SwitchInput
        && SelectedTargetOption?.MonitorId is not null;

    /// <summary>全モニター一括のモニター別切り替え先入力一覧を表示するかどうか。</summary>
    public bool IsAllMonitorsSwitchInput =>
        SelectedActionOption.Action == HotkeyActionType.SwitchInput
        && SelectedTargetOption?.MonitorId is null;

    /// <summary>輝度・コントラストの固定値設定UIを表示するかどうか。</summary>
    public bool IsSetBrightnessContrastAction =>
        SelectedActionOption.Action == HotkeyActionType.SetBrightnessAndContrast;

    /// <summary>
    /// HotkeySettingsViewModel を初期化し、保存済みホットキーをシステムへ登録します。
    /// </summary>
    public HotkeySettingsViewModel(
        IHotkeyService hotkeyService,
        ISettingsService settingsService,
        IOsdService osdService,
        IDispatcherService dispatcherService,
        IDisplayPowerService? displayPowerService = null)
    {
        _hotkeyService = hotkeyService;
        _settingsService = settingsService;
        _osdService = osdService;
        _dispatcherService = dispatcherService;
        _displayPowerService = displayPowerService;

        _selectedActionOption = ActionOptions[0];
        _statusMessage = LocalizationService.Current["HotkeyPromptPressKey"];
        _hotkeyService.HotkeyTriggered += OnHotkeyTriggered;

        TargetOptions.Add(new HotkeyTargetOption(null, LocalizationService.Current["HotkeyAllMonitors"]));
        _selectedTargetOption = TargetOptions[0];

        ReloadHotkeysFromSettings();
    }

    /// <summary>
    /// 表示言語切り替え時にアクション選択肢・対象一覧・登録済み一覧の表示を更新します。
    /// </summary>
    public void RefreshLocalizedText()
    {
        foreach (var option in ActionOptions)
        {
            option.NotifyLabelChanged();
        }

        UpdateMonitors(_availableMonitors);
    }

    /// <summary>
    /// 検出されたモニター一覧の変更に合わせて、対象選択肢と登録一覧の表示名を更新します。
    /// </summary>
    public void UpdateMonitors(IReadOnlyList<MonitorItemViewModel> monitors)
    {
        _availableMonitors = monitors;

        var previousTargetId = SelectedTargetOption?.MonitorId;
        TargetOptions.Clear();
        TargetOptions.Add(new HotkeyTargetOption(null, LocalizationService.Current["HotkeyAllMonitors"]));

        foreach (var monitor in monitors)
        {
            TargetOptions.Add(new HotkeyTargetOption(monitor.Id, $"{monitor.Index}. {monitor.FriendlyName}"));
        }

        SelectedTargetOption = TargetOptions.FirstOrDefault(t => t.MonitorId == previousTargetId)
            ?? TargetOptions[0];

        RefreshInputOptions();
        ReloadHotkeysFromSettings();
    }

    /// <summary>
    /// キーキャプチャ欄で取得したキー組み合わせを保持します。
    /// </summary>
    public void SetCapturedKey(uint modifiers, uint virtualKey, string displayText)
    {
        CapturedModifiers = modifiers;
        CapturedVirtualKey = virtualKey;
        CapturedKeyText = displayText;
    }

    /// <summary>
    /// キャプチャ中のキー入力をクリアします。
    /// </summary>
    [RelayCommand]
    private void ClearCapturedKey()
    {
        CapturedModifiers = 0;
        CapturedVirtualKey = 0;
        CapturedKeyText = string.Empty;
    }

    /// <summary>
    /// 新しいグローバルショートカットを登録して保存します。
    /// </summary>
    [RelayCommand]
    private async Task AddHotkeyAsync()
    {
        if (CapturedVirtualKey == 0 || string.IsNullOrWhiteSpace(CapturedKeyText))
        {
            StatusMessage = LocalizationService.Current["HotkeyPromptNeedKey"];
            return;
        }

        var targetMap = new Dictionary<string, uint?>(StringComparer.OrdinalIgnoreCase);

        if (IsSingleMonitorSwitchInput && SelectedInputOption is null)
        {
            StatusMessage = LocalizationService.Current["HotkeyPromptNeedInput"];
            return;
        }

        if (IsAllMonitorsSwitchInput)
        {
            foreach (var mapping in MonitorInputMappings)
            {
                if (mapping.SelectedChoice.Code is uint code)
                {
                    targetMap[mapping.MonitorId] = code;
                }
            }

            if (targetMap.Count == 0)
            {
                StatusMessage = LocalizationService.Current["HotkeyPromptNeedOneMonitor"];
                return;
            }
        }

        if (IsSetBrightnessContrastAction && !ApplyTargetBrightness && !ApplyTargetContrast)
        {
            StatusMessage = LocalizationService.Current["HotkeyPromptNeedBrightnessOrContrast"];
            return;
        }

        var binding = new HotkeyBinding
        {
            Modifiers = CapturedModifiers,
            VirtualKey = CapturedVirtualKey,
            KeyDisplayText = CapturedKeyText,
            Action = SelectedActionOption.Action,
            TargetMonitorId = SelectedActionOption.Action == HotkeyActionType.TurnOffDisplays
                ? null
                : SelectedTargetOption?.MonitorId,
            StepPercent = SelectedStepPercent,
            TargetInputCode = IsSingleMonitorSwitchInput ? SelectedInputOption?.Code : null,
            TargetInputsByMonitor = targetMap,
            TargetBrightness = IsSetBrightnessContrastAction && ApplyTargetBrightness
                ? Math.Clamp(TargetBrightnessValue, 0, 100)
                : null,
            TargetContrast = IsSetBrightnessContrastAction && ApplyTargetContrast
                ? Math.Clamp(TargetContrastValue, 0, 100)
                : null,
            IsEnabled = true
        };

        _settingsService.Current.Hotkeys.Add(binding);
        await _settingsService.SaveAsync();

        ReloadHotkeysFromSettings();
        ClearCapturedKey();
    }

    /// <summary>
    /// 指定したショートカットを削除して保存・再登録します。
    /// </summary>
    [RelayCommand]
    private async Task RemoveHotkeyAsync(HotkeyItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        _settingsService.Current.Hotkeys.RemoveAll(h => h.Id == item.Model.Id);
        await _settingsService.SaveAsync();
        ReloadHotkeysFromSettings();
    }

    /// <summary>
    /// 登録済みショートカットのアクションをテスト実行します。
    /// </summary>
    [RelayCommand]
    private void TestHotkey(HotkeyItemViewModel? item)
    {
        if (item is not null)
        {
            _ = ExecuteHotkeyAsync(item.Model);
        }
    }

    partial void OnSelectedActionOptionChanged(HotkeyActionOption value)
    {
        OnPropertyChanged(nameof(IsStepAction));
        OnPropertyChanged(nameof(IsSingleMonitorSwitchInput));
        OnPropertyChanged(nameof(IsAllMonitorsSwitchInput));
        OnPropertyChanged(nameof(IsSetBrightnessContrastAction));
        RefreshInputOptions();
    }

    partial void OnSelectedTargetOptionChanged(HotkeyTargetOption? value)
    {
        OnPropertyChanged(nameof(IsSingleMonitorSwitchInput));
        OnPropertyChanged(nameof(IsAllMonitorsSwitchInput));
        RefreshInputOptions();
    }

    private void RefreshInputOptions()
    {
        AvailableInputOptions.Clear();
        MonitorInputMappings.Clear();

        if (SelectedTargetOption?.MonitorId is null)
        {
            SelectedInputOption = null;

            foreach (var monitor in _availableMonitors.Where(m => m.IsDdcSupported))
            {
                MonitorInputMappings.Add(new MonitorInputMappingViewModel(
                    monitor.Id,
                    $"{monitor.Index}. {monitor.FriendlyName}",
                    monitor.InputSources));
            }

            return;
        }

        var targetMonitor = _availableMonitors.FirstOrDefault(m => m.Id == SelectedTargetOption.MonitorId);
        if (targetMonitor is null)
        {
            SelectedInputOption = null;
            return;
        }

        foreach (var input in targetMonitor.InputSources)
        {
            AvailableInputOptions.Add(input);
        }

        SelectedInputOption = AvailableInputOptions.FirstOrDefault();
    }

    private void ReloadHotkeysFromSettings()
    {
        Hotkeys.Clear();
        foreach (var binding in _settingsService.Current.Hotkeys)
        {
            Hotkeys.Add(new HotkeyItemViewModel(
                binding,
                ResolveTargetName(binding.TargetMonitorId),
                FormatActionText(binding),
                OnHotkeyToggleChanged));
        }

        ApplyRegistrations();
    }

    private void OnHotkeyToggleChanged()
    {
        _ = _settingsService.SaveAsync();
        ApplyRegistrations();
    }

    private void ApplyRegistrations()
    {
        var result = _hotkeyService.RegisterAll(_settingsService.Current.Hotkeys);
        if (result.FailedBindings.Count > 0)
        {
            var failedKeys = string.Join(", ", result.FailedBindings.Select(b => b.KeyDisplayText));
            StatusMessage = LocalizationService.Current.Format("HotkeyConflictWarning", failedKeys);
        }
        else
        {
            StatusMessage = LocalizationService.Current.Format("HotkeyActiveCount", result.RegisteredCount);
        }
    }

    private void OnHotkeyTriggered(object? sender, HotkeyBinding binding)
    {
        _dispatcherService.InvokeAsync(() => ExecuteHotkeyAsync(binding));
    }

    private async Task ExecuteHotkeyAsync(HotkeyBinding binding)
    {
        if (binding.Action == HotkeyActionType.TurnOffDisplays)
        {
            if (_displayPowerService is { IsSupported: true })
            {
                await _displayPowerService.TurnOffDisplaysAsync();
            }

            return;
        }

        var isBrightnessAction = binding.Action is HotkeyActionType.BrightnessUp or HotkeyActionType.BrightnessDown;
        var isSetValuesAction = binding.Action == HotkeyActionType.SetBrightnessAndContrast;
        var isHdrAction = binding.Action == HotkeyActionType.ToggleHdr;

        bool IsMonitorEligible(MonitorItemViewModel m)
        {
            if (isHdrAction)
            {
                return m.IsHdrSupported;
            }

            if (isSetValuesAction)
            {
                return (binding.TargetBrightness.HasValue && m.IsBrightnessSupported)
                    || (binding.TargetContrast.HasValue && m.IsContrastSupported);
            }

            return isBrightnessAction ? m.IsBrightnessSupported : m.IsDdcSupported;
        }

        var targets = string.IsNullOrEmpty(binding.TargetMonitorId)
            ? _availableMonitors.Where(IsMonitorEligible).ToList()
            : _availableMonitors.Where(m => m.Id == binding.TargetMonitorId && IsMonitorEligible(m)).ToList();

        if (targets.Count == 0)
        {
            return;
        }

        switch (binding.Action)
        {
            case HotkeyActionType.BrightnessUp:
            case HotkeyActionType.BrightnessDown:
                AdjustBrightness(targets, binding.Action == HotkeyActionType.BrightnessUp ? 1 : -1, binding.StepPercent);
                break;

            case HotkeyActionType.ContrastUp:
            case HotkeyActionType.ContrastDown:
                AdjustContrast(targets, binding.Action == HotkeyActionType.ContrastUp ? 1 : -1, binding.StepPercent);
                break;

            case HotkeyActionType.SwitchInput:
                await SwitchInputAsync(binding, targets);
                break;

            case HotkeyActionType.CycleInput:
                await CycleInputAsync(targets);
                break;

            case HotkeyActionType.ToggleHdr:
                await ToggleHdrAsync(targets);
                break;

            case HotkeyActionType.SetBrightnessAndContrast:
                SetBrightnessAndContrast(binding, targets);
                break;
        }
    }

    private void SetBrightnessAndContrast(HotkeyBinding binding, IReadOnlyList<MonitorItemViewModel> targets)
    {
        foreach (var monitor in targets)
        {
            if (binding.TargetBrightness is int targetB && monitor.IsBrightnessSupported)
            {
                var unit = monitor.BrightnessStep;
                var next = Math.Clamp(Math.Round(targetB / unit) * unit, 0.0, 100.0);
                monitor.Brightness = next;
            }

            if (binding.TargetContrast is int targetC && monitor.IsContrastSupported)
            {
                monitor.Contrast = Math.Clamp(targetC, 0, 100);
            }
        }

        var osdTarget = targets.FirstOrDefault(m => m.IsPrimary) ?? targets[0];
        var label = targets.Count > 1 ? LocalizationService.Current["OsdAllMonitors"] : osdTarget.FriendlyName;

        if (binding.TargetBrightness.HasValue && !binding.TargetContrast.HasValue)
        {
            _osdService.ShowLevel(
                label,
                LocalizationService.Current["BrightnessLabel"],
                osdTarget.Brightness,
                OsdIconKind.Brightness,
                osdTarget.Info.Bounds);
        }
        else if (!binding.TargetBrightness.HasValue && binding.TargetContrast.HasValue)
        {
            _osdService.ShowLevel(
                label,
                LocalizationService.Current["ContrastLabel"],
                osdTarget.Contrast,
                OsdIconKind.Contrast,
                osdTarget.Info.Bounds);
        }
        else
        {
            _osdService.ShowInputSwitch(label, FormatSetBrightnessAndContrastAction(binding), osdTarget.Info.Bounds);
        }
    }

    private async Task ToggleHdrAsync(IReadOnlyList<MonitorItemViewModel> targets)
    {
        var anyEnabled = targets.Any(m => m.IsHdrEnabled);
        var nextState = !anyEnabled;
        var succeeded = false;

        foreach (var monitor in targets)
        {
            if (await monitor.SetHdrEnabledAsync(nextState))
            {
                succeeded = true;
            }
        }

        if (succeeded)
        {
            var osdTarget = targets.FirstOrDefault(m => m.IsPrimary) ?? targets[0];
            var monitorLabel = targets.Count > 1 ? LocalizationService.Current["OsdAllMonitors"] : osdTarget.FriendlyName;
            _osdService.ShowInputSwitch(monitorLabel, LocalizationService.Current[nextState ? "HdrOn" : "HdrOff"], osdTarget.Info.Bounds);
        }
    }

    private void AdjustBrightness(IReadOnlyList<MonitorItemViewModel> targets, int direction, int stepPercent)
    {
        foreach (var monitor in targets)
        {
            var unit = monitor.BrightnessStep;
            var delta = Math.Max(unit, Math.Round(stepPercent / unit) * unit) * direction;
            var next = Math.Clamp(Math.Round((monitor.Brightness + delta) / unit) * unit, 0.0, 100.0);
            monitor.Brightness = next;
        }

        var osdTarget = targets.FirstOrDefault(m => m.IsPrimary) ?? targets[0];
        var label = targets.Count > 1 ? LocalizationService.Current["OsdAllMonitors"] : osdTarget.FriendlyName;
        _osdService.ShowLevel(
            label,
            LocalizationService.Current["BrightnessLabel"],
            osdTarget.Brightness,
            OsdIconKind.Brightness,
            osdTarget.Info.Bounds);
    }

    private void AdjustContrast(IReadOnlyList<MonitorItemViewModel> targets, int direction, int stepPercent)
    {
        var contrastTargets = targets.Where(m => m.IsContrastSupported).ToList();
        if (contrastTargets.Count == 0)
        {
            return;
        }

        foreach (var monitor in contrastTargets)
        {
            monitor.Contrast = Math.Clamp(monitor.Contrast + stepPercent * direction, 0, 100);
        }

        var osdTarget = contrastTargets.FirstOrDefault(m => m.IsPrimary) ?? contrastTargets[0];
        var label = contrastTargets.Count > 1 ? LocalizationService.Current["OsdAllMonitors"] : osdTarget.FriendlyName;
        _osdService.ShowLevel(
            label,
            LocalizationService.Current["ContrastLabel"],
            osdTarget.Contrast,
            OsdIconKind.Contrast,
            osdTarget.Info.Bounds);
    }

    private async Task SwitchInputAsync(HotkeyBinding binding, IReadOnlyList<MonitorItemViewModel> targets)
    {
        var switchedLabels = new List<string>();

        foreach (var monitor in targets)
        {
            uint? code = binding.TargetInputsByMonitor.Count > 0
                ? binding.TargetInputsByMonitor.GetValueOrDefault(monitor.Id)
                : binding.TargetInputCode;

            if (code is null)
            {
                continue;
            }

            var item = monitor.InputSources.FirstOrDefault(s => s.Code == code.Value);
            if (item is null)
            {
                continue;
            }

            await monitor.SwitchInputSourceCommand.ExecuteAsync(item);
            switchedLabels.Add(targets.Count > 1 ? $"{monitor.Index}:{item.EffectiveName}" : item.EffectiveName);
        }

        if (switchedLabels.Count > 0)
        {
            var osdTarget = targets.FirstOrDefault(m => m.IsPrimary) ?? targets[0];
            var monitorLabel = targets.Count > 1 ? LocalizationService.Current["OsdAllMonitors"] : osdTarget.FriendlyName;
            _osdService.ShowInputSwitch(monitorLabel, string.Join(" / ", switchedLabels), osdTarget.Info.Bounds);
        }
    }

    private async Task CycleInputAsync(IReadOnlyList<MonitorItemViewModel> targets)
    {
        InputSourceItemViewModel? lastSwitched = null;
        foreach (var monitor in targets)
        {
            if (monitor.InputSources.Count == 0)
            {
                continue;
            }

            var currentIndex = -1;
            for (var i = 0; i < monitor.InputSources.Count; i++)
            {
                if (monitor.InputSources[i].IsCurrent)
                {
                    currentIndex = i;
                    break;
                }
            }

            var nextIndex = (currentIndex + 1) % monitor.InputSources.Count;
            var nextItem = monitor.InputSources[nextIndex];
            lastSwitched = nextItem;

            await monitor.SwitchInputSourceCommand.ExecuteAsync(nextItem);
        }

        if (lastSwitched is not null)
        {
            var osdTarget = targets.FirstOrDefault(m => m.IsPrimary) ?? targets[0];
            var monitorLabel = targets.Count > 1 ? LocalizationService.Current["OsdAllMonitors"] : osdTarget.FriendlyName;
            var osdInputName = targets.Count > 1 ? LocalizationService.Current["OsdNextInput"] : lastSwitched.EffectiveName;
            _osdService.ShowInputSwitch(monitorLabel, osdInputName, osdTarget.Info.Bounds);
        }
    }

    private string ResolveTargetName(string? monitorId)
    {
        if (string.IsNullOrEmpty(monitorId))
        {
            return LocalizationService.Current["HotkeyAllMonitors"];
        }

        var found = _availableMonitors.FirstOrDefault(m => m.Id == monitorId);
        return found is not null ? $"{found.Index}. {found.FriendlyName}" : monitorId;
    }

    private string FormatActionText(HotkeyBinding binding)
    {
        return binding.Action switch
        {
            HotkeyActionType.BrightnessUp => LocalizationService.Current.Format("ActionFormatBrightnessUp", binding.StepPercent),
            HotkeyActionType.BrightnessDown => LocalizationService.Current.Format("ActionFormatBrightnessDown", binding.StepPercent),
            HotkeyActionType.ContrastUp => LocalizationService.Current.Format("ActionFormatContrastUp", binding.StepPercent),
            HotkeyActionType.ContrastDown => LocalizationService.Current.Format("ActionFormatContrastDown", binding.StepPercent),
            HotkeyActionType.SwitchInput => FormatSwitchInputAction(binding),
            HotkeyActionType.CycleInput => LocalizationService.Current["ActionCycleInput"],
            HotkeyActionType.ToggleHdr => LocalizationService.Current["ActionToggleHdr"],
            HotkeyActionType.TurnOffDisplays => LocalizationService.Current["ActionTurnOffDisplays"],
            HotkeyActionType.SetBrightnessAndContrast => FormatSetBrightnessAndContrastAction(binding),
            _ => binding.Action.ToString()
        };
    }

    private static string FormatSetBrightnessAndContrastAction(HotkeyBinding binding)
    {
        return (binding.TargetBrightness, binding.TargetContrast) switch
        {
            (int b, int c) => LocalizationService.Current.Format("ActionFormatSetBrightnessAndContrast", b, c),
            (int b, null) => LocalizationService.Current.Format("ActionFormatSetBrightness", b),
            (null, int c) => LocalizationService.Current.Format("ActionFormatSetContrast", c),
            _ => LocalizationService.Current["ActionSetBrightnessAndContrast"]
        };
    }

    private string FormatSwitchInputAction(HotkeyBinding binding)
    {
        if (binding.TargetInputsByMonitor.Count > 0)
        {
            var parts = new List<string>();
            foreach (var (monitorId, code) in binding.TargetInputsByMonitor)
            {
                if (code is null)
                {
                    continue;
                }

                var monitor = _availableMonitors.FirstOrDefault(m => m.Id == monitorId);
                var inputItem = monitor?.InputSources.FirstOrDefault(s => s.Code == code.Value);
                var inputName = inputItem?.EffectiveName ?? VcpCapabilitiesParser.GetInputSourceName(code.Value);
                var monitorPrefix = monitor is not null
                    ? LocalizationService.Current.Format("MonitorPrefixFormat", monitor.Index)
                    : monitorId;
                parts.Add($"{monitorPrefix}: {inputName}");
            }

            return parts.Count > 0 ? string.Join(" / ", parts) : LocalizationService.Current["ActionInputSwitchFallback"];
        }

        if (binding.TargetInputCode is null)
        {
            return LocalizationService.Current["ActionInputSwitchFallback"];
        }

        var singleMonitor = _availableMonitors.FirstOrDefault(m => m.Id == binding.TargetMonitorId);
        var singleItem = singleMonitor?.InputSources.FirstOrDefault(s => s.Code == binding.TargetInputCode.Value);
        var name = singleItem?.EffectiveName ?? VcpCapabilitiesParser.GetInputSourceName(binding.TargetInputCode.Value);
        return LocalizationService.Current.Format("ActionFormatSwitchInput", name);
    }
}
