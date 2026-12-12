using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MonitorControl.Models;
using MonitorControl.Services;

namespace MonitorControl.ViewModels;

/// <summary>
/// 輝度送信時のスケール補正オプションを表します。
/// </summary>
public sealed partial class BrightnessScaleOption(string labelKey, double multiplier, double step) : ObservableObject
{
    /// <summary>ローカライズキー。</summary>
    public string LabelKey { get; } = labelKey;

    /// <summary>現在の言語に応じた UI 表示名。</summary>
    public string Label => LocalizationService.Current[LabelKey];

    /// <summary>報告最大値に対する送信倍率（標準は 1.0）。</summary>
    public double Multiplier { get; } = multiplier;

    /// <summary>スライダーの刻み幅（%）。</summary>
    public double Step { get; } = step;

    /// <summary>言語変更時に Label の再評価を通知します。</summary>
    public void NotifyLabelChanged() => OnPropertyChanged(nameof(Label));
}

/// <summary>
/// 個別モニターの表示および DDC/CI 操作を扱う ViewModel です。
/// </summary>
public sealed partial class MonitorItemViewModel : ObservableObject
{
    private readonly IDdcCiService _ddcCiService;
    private readonly IWmiBrightnessService _wmiBrightnessService;
    private readonly ISettingsService _settingsService;
    private readonly IHdrService? _hdrService;
    private bool _isInitializing = true;
    private bool _isSyncingInputSelection;
    private bool _isRevertingHdr;
    private uint? _currentInputCode;

    [ObservableProperty]
    private int _index;

    [ObservableProperty]
    private double _brightness;

    [ObservableProperty]
    private int _contrast;

    [ObservableProperty]
    private string _statusText = string.Empty;

    [ObservableProperty]
    private BrightnessScaleOption _selectedScaleOption;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private double _canvasLeft;

    [ObservableProperty]
    private double _canvasTop;

    [ObservableProperty]
    private double _canvasWidth = 120;

    [ObservableProperty]
    private double _canvasHeight = 80;

    [ObservableProperty]
    private string _currentInputSourceLabel = string.Empty;

    [ObservableProperty]
    private string _currentInputSourceShort = string.Empty;

    [ObservableProperty]
    private InputSourceItemViewModel? _selectedInputSource;

    [ObservableProperty]
    private bool _isHdrEnabled;

    /// <summary>
    /// 選択可能な輝度スケール補正オプション一覧。
    /// </summary>
    public IReadOnlyList<BrightnessScaleOption> ScaleOptions { get; } =
    [
        new("ScaleStandard", 1.0, 1.0),
        new("ScaleHalf", 0.5, 2.0),
        new("ScaleDouble", 2.0, 0.5)
    ];

    /// <summary>
    /// 検出された入力ソース一覧（名称編集・切り替え対応）。
    /// </summary>
    public ObservableCollection<InputSourceItemViewModel> InputSources { get; } = [];

    /// <summary>
    /// DisplayMonitorInfo から MonitorItemViewModel を生成し、保存済み設定を復元します。
    /// </summary>
    public MonitorItemViewModel(
        DisplayMonitorInfo info,
        IDdcCiService ddcCiService,
        IWmiBrightnessService wmiBrightnessService,
        ISettingsService settingsService,
        IHdrService? hdrService = null)
    {
        Info = info;
        _ddcCiService = ddcCiService;
        _wmiBrightnessService = wmiBrightnessService;
        _settingsService = settingsService;
        _hdrService = hdrService;
        _index = info.Index;
        _isHdrEnabled = info.IsHdrEnabled;

        var saved = _settingsService.GetOrCreateMonitorSettings(info.Id);

        ReportedMaxBrightness = info.Brightness?.MaximumValue ?? 100;
        _selectedScaleOption = ScaleOptions.FirstOrDefault(
            o => Math.Abs(o.Multiplier - saved.BrightnessScaleMultiplier) < 0.01) ?? ScaleOptions[0];

        // 保存されたスケール補正に合わせて初期輝度表示を計算
        var effectiveMax = ReportedMaxBrightness * _selectedScaleOption.Multiplier;
        if (info.Brightness is not null && effectiveMax > 0)
        {
            var rawPercent = info.Brightness.CurrentValue / effectiveMax * 100.0;
            _brightness = Math.Clamp(
                Math.Round(rawPercent / _selectedScaleOption.Step) * _selectedScaleOption.Step,
                0.0,
                100.0);
        }
        else
        {
            _brightness = 0;
        }

        _contrast = info.Contrast?.Percentage ?? 0;
        _statusText = BuildDefaultStatusText();

        _currentInputCode = info.InputSource?.CurrentValue;

        // 既知機種（REGZA RM-G277R 等）の独自入力コード上書きがある場合は、古いダミーキャッシュを破棄して上書き定義のみを採用する
        List<InputSourceOption> mergedOptions;
        var cacheUpdated = false;

        if (VcpCapabilitiesParser.TryGetMonitorInputOverrides(info.Id, info.FriendlyName, out var overriddenInputs))
        {
            mergedOptions = overriddenInputs.ToList();
            var expectedCodes = overriddenInputs.Select(o => o.Code).ToList();
            if (!saved.CachedInputCodes.SequenceEqual(expectedCodes))
            {
                saved.CachedInputCodes.Clear();
                saved.CachedInputCodes.AddRange(expectedCodes);
                cacheUpdated = true;
            }
        }
        else
        {
            // Capabilities で取得した候補とキャッシュ済み入力コードを統合する
            mergedOptions = info.SupportedInputSources.ToList();

            foreach (var opt in mergedOptions)
            {
                if (!saved.CachedInputCodes.Contains(opt.Code))
                {
                    saved.CachedInputCodes.Add(opt.Code);
                    cacheUpdated = true;
                }
            }

            // 一時的に Capabilities 取得に失敗した場合は、キャッシュ・保存順・カスタム名から候補を復元する
            var fallbackCodes = saved.CachedInputCodes
                .Concat(saved.InputOrder)
                .Concat(saved.InputCustomNames.Keys)
                .Distinct();

            foreach (var cachedCode in fallbackCodes)
            {
                if (mergedOptions.All(o => o.Code != cachedCode))
                {
                    mergedOptions.Add(new InputSourceOption(
                        cachedCode,
                        VcpCapabilitiesParser.GetInputSourceName(cachedCode)));
                }
            }
        }

        if (cacheUpdated)
        {
            _ = _settingsService.SaveAsync();
        }

        // 保存された InputOrder に従って入力ソースを並び替える（未登録コードは末尾へ）
        var orderedInputs = mergedOptions
            .Select((opt, idx) => new
            {
                Option = opt,
                Order = saved.InputOrder.IndexOf(opt.Code) is >= 0 and var pos ? pos : 1000 + idx
            })
            .OrderBy(x => x.Order)
            .Select(x => x.Option);

        foreach (var option in orderedInputs)
        {
            var isCurrent = _currentInputCode.HasValue && option.Code == _currentInputCode.Value;
            var item = new InputSourceItemViewModel(
                option,
                isCurrent,
                () => OnInputNameEdited(option.Code));

            if (saved.InputCustomNames.TryGetValue(option.Code, out var customName)
                && !string.IsNullOrWhiteSpace(customName))
            {
                item.CustomName = customName;
            }

            InputSources.Add(item);
        }

        RefreshInputSourceDisplay();
        _isInitializing = false;
    }

    /// <summary>元のモニター構成情報。</summary>
    public DisplayMonitorInfo Info { get; }

    /// <summary>一意なモニター識別子。</summary>
    public string Id => Info.Id;

    /// <summary>モニター表示名。</summary>
    public string FriendlyName => Info.FriendlyName;

    /// <summary>デバイス名と配置座標の概要。</summary>
    public string GeometrySummary =>
        $"{Info.DeviceName} | {Info.Bounds.Width}×{Info.Bounds.Height} @ ({Info.Bounds.Left}, {Info.Bounds.Top})";

    /// <summary>解像度の簡潔表示。</summary>
    public string ResolutionText => $"{Info.Bounds.Width}×{Info.Bounds.Height}";

    /// <summary>プライマリモニターかどうか。</summary>
    public bool IsPrimary => Info.IsPrimary;

    /// <summary>DDC/CI による輝度・入力制御が有効かどうか。</summary>
    public bool IsDdcSupported => Info.IsDdcSupported;

    /// <summary>WMI による内蔵ディスプレイ輝度制御が有効かどうか。</summary>
    public bool IsWmiBrightnessSupported => Info.IsWmiBrightnessSupported;

    /// <summary>輝度制御（DDC/CI または WMI）が有効かどうか。</summary>
    public bool IsBrightnessSupported => Info.IsDdcSupported || Info.IsWmiBrightnessSupported;

    /// <summary>DDC/CI によるコントラスト制御が有効かどうか。</summary>
    public bool IsContrastSupported => Info.IsDdcSupported && Info.Contrast is not null;

    /// <summary>OS 上で HDR ON/OFF 切り替えに対応しているかどうか。</summary>
    public bool IsHdrSupported => Info.IsHdrSupported && _hdrService is not null;

    /// <summary>入力ソースが 2 つ以上あり切り替え可能かどうか。</summary>
    public bool CanSwitchInput => IsDdcSupported && InputSources.Count > 1;

    /// <summary>モニターが報告した輝度の最大値（生値）。</summary>
    public uint ReportedMaxBrightness { get; }

    /// <summary>現在選択中のスケールに応じたスライダーの刻み幅。</summary>
    public double BrightnessStep => SelectedScaleOption.Step;

    /// <summary>ページ単位（キー操作等）の大きな移動幅。</summary>
    public double BrightnessLargeStep => SelectedScaleOption.Step * 5.0;

    /// <summary>
    /// 表示言語切り替え時にこのモニターのローカライズ済み文言を更新します。
    /// </summary>
    public void RefreshLocalizedText()
    {
        foreach (var option in ScaleOptions)
        {
            option.NotifyLabelChanged();
        }

        StatusText = BuildDefaultStatusText();
        RefreshInputSourceDisplay();
    }

    private string BuildDefaultStatusText()
    {
        if (Info.IsDdcSupported)
        {
            return FormatStatusText(Info.Brightness?.CurrentValue ?? 0, ReportedMaxBrightness);
        }

        if (Info.IsWmiBrightnessSupported)
        {
            return LocalizationService.Current.Format("WmiStatusFormat", Info.Brightness?.CurrentValue ?? 0);
        }

        return LocalizationService.Current["DdcNotSupported"];
    }

    /// <summary>
    /// 配置図キャンバス上の矩形座標を更新します。
    /// </summary>
    public void UpdateCanvasRect(CanvasRect rect)
    {
        CanvasLeft = rect.Left;
        CanvasTop = rect.Top;
        CanvasWidth = rect.Width;
        CanvasHeight = rect.Height;
    }

    /// <summary>
    /// 指定された入力ソースへ切り替えます (VCP 0x60)。
    /// </summary>
    [RelayCommand]
    private async Task SwitchInputSourceAsync(InputSourceItemViewModel? target)
    {
        if (target is null || !IsDdcSupported)
        {
            return;
        }

        try
        {
            // 無駄なブラックアウト（再同期）を防ぐため、送信前に現在の入力コードを確認する
            var latestInput = await _ddcCiService.GetVcpFeatureAsync(
                Info.MonitorHandle,
                Info.PhysicalMonitorIndex,
                VcpCode.InputSource);

            var activeCode = latestInput?.CurrentValue ?? _currentInputCode;
            if (activeCode.HasValue && activeCode.Value == target.Code)
            {
                _currentInputCode = target.Code;
                foreach (var item in InputSources)
                {
                    item.IsCurrent = item.Code == target.Code;
                }

                RefreshInputSourceDisplay();
                StatusText = LocalizationService.Current.Format("InputAlreadyActive", target.DisplayLabel);
                return;
            }

            var success = await _ddcCiService.SetVcpFeatureAsync(
                Info.MonitorHandle,
                Info.PhysicalMonitorIndex,
                VcpCode.InputSource,
                target.Code);

            if (!success)
            {
                StatusText = LocalizationService.Current.Format("InputSwitchFailed", target.DisplayLabel);
                return;
            }

            _currentInputCode = target.Code;
            foreach (var item in InputSources)
            {
                item.IsCurrent = item.Code == target.Code;
            }

            RefreshInputSourceDisplay();
            StatusText = LocalizationService.Current.Format("InputSwitched", target.DisplayLabel);
        }
        catch (Exception ex)
        {
            StatusText = LocalizationService.Current.Format("InputSwitchError", ex.Message);
        }
    }

    /// <summary>
    /// ドラッグ操作で入力ソースの並び順をリアルタイムに変更します。
    /// </summary>
    public void MoveInputSource(InputSourceItemViewModel source, InputSourceItemViewModel target, bool saveImmediately = false)
    {
        if (ReferenceEquals(source, target))
        {
            return;
        }

        var oldIndex = InputSources.IndexOf(source);
        var newIndex = InputSources.IndexOf(target);
        if (oldIndex < 0 || newIndex < 0 || oldIndex == newIndex)
        {
            return;
        }

        InputSources.Move(oldIndex, newIndex);
        if (saveImmediately)
        {
            SaveInputOrder();
        }
    }

    /// <summary>
    /// 現在の入力ソースの並び順を設定ファイルへ保存します。
    /// </summary>
    public void SaveInputOrder()
    {
        var saved = _settingsService.GetOrCreateMonitorSettings(Info.Id);
        saved.InputOrder = InputSources.Select(s => s.Code).ToList();
        _ = _settingsService.SaveAsync();
    }

    private void OnInputNameEdited(uint code)
    {
        RefreshInputSourceDisplay();

        if (_isInitializing)
        {
            return;
        }

        var item = InputSources.FirstOrDefault(s => s.Code == code);
        if (item is null)
        {
            return;
        }

        var saved = _settingsService.GetOrCreateMonitorSettings(Info.Id);
        if (string.IsNullOrWhiteSpace(item.CustomName) || item.CustomName == item.DefaultName)
        {
            saved.InputCustomNames.Remove(code);
        }
        else
        {
            saved.InputCustomNames[code] = item.CustomName.Trim();
        }

        _ = _settingsService.SaveAsync();
    }

    partial void OnSelectedInputSourceChanged(InputSourceItemViewModel? value)
    {
        if (_isInitializing || _isSyncingInputSelection || value is null || value.IsCurrent)
        {
            return;
        }

        _ = SwitchInputSourceAsync(value);
    }

    private void RefreshInputSourceDisplay()
    {
        _isSyncingInputSelection = true;
        try
        {
            if (_currentInputCode is null)
            {
                CurrentInputSourceLabel = Info.IsDdcSupported
                    ? LocalizationService.Current["InputUnavailable"]
                    : LocalizationService.Current["DdcNotSupported"];
                CurrentInputSourceShort = string.Empty;
                SelectedInputSource = null;
                return;
            }

            var currentItem = InputSources.FirstOrDefault(s => s.Code == _currentInputCode.Value);
            SelectedInputSource = currentItem;

            if (currentItem is not null)
            {
                CurrentInputSourceLabel = currentItem.DisplayLabel;
                CurrentInputSourceShort = currentItem.EffectiveName;
            }
            else
            {
                var fallbackName = VcpCapabilitiesParser.GetInputSourceName(_currentInputCode.Value);
                CurrentInputSourceLabel = $"{fallbackName} (0x{_currentInputCode.Value:X2})";
                CurrentInputSourceShort = fallbackName;
            }
        }
        finally
        {
            _isSyncingInputSelection = false;
        }
    }

    partial void OnSelectedScaleOptionChanged(BrightnessScaleOption value)
    {
        OnPropertyChanged(nameof(BrightnessStep));
        OnPropertyChanged(nameof(BrightnessLargeStep));

        if (_isInitializing)
        {
            return;
        }

        var saved = _settingsService.GetOrCreateMonitorSettings(Info.Id);
        saved.BrightnessScaleMultiplier = value.Multiplier;
        _ = _settingsService.SaveAsync();

        if (!IsDdcSupported || Info.Brightness is null)
        {
            return;
        }

        // 補正倍率の変更に合わせて、現在の送信生値から UI 表示値を再計算し、新しい刻み幅へ丸める
        var effectiveMax = ReportedMaxBrightness * value.Multiplier;
        if (effectiveMax <= 0)
        {
            return;
        }

        var rawPercent = Info.Brightness.CurrentValue / effectiveMax * 100.0;
        var snapped = Math.Clamp(Math.Round(rawPercent / value.Step) * value.Step, 0.0, 100.0);

        _isInitializing = true;
        Brightness = snapped;
        _isInitializing = false;
    }

    partial void OnBrightnessChanged(double value)
    {
        if (_isInitializing || !IsBrightnessSupported)
        {
            return;
        }

        var saved = _settingsService.GetOrCreateMonitorSettings(Info.Id);
        saved.SavedBrightness = value;

        if (Info.IsWmiBrightnessSupported && !string.IsNullOrWhiteSpace(Info.WmiInstanceName))
        {
            var level = (byte)Math.Clamp(Math.Round(value), 0, 100);
            _ = SendWmiBrightnessAsync(level);
            return;
        }

        var effectiveMax = Math.Max(1.0, ReportedMaxBrightness * SelectedScaleOption.Multiplier);
        var rawValue = (uint)Math.Clamp(Math.Round(value / 100.0 * effectiveMax), 0, ReportedMaxBrightness);
        _ = SendVcpAsync(VcpCode.Brightness, rawValue, updateBrightnessStatus: true);
    }

    /// <summary>
    /// 保存済みの輝度設定が存在し、現在のモニター読み取り値と異なる場合に元の輝度を復元します。
    /// </summary>
    public bool RestoreSavedBrightnessIfNeeded()
    {
        if (!IsBrightnessSupported)
        {
            return false;
        }

        var saved = _settingsService.GetOrCreateMonitorSettings(Info.Id);
        if (saved.SavedBrightness is not { } targetBrightness)
        {
            return false;
        }

        var clamped = Math.Clamp(targetBrightness, 0.0, 100.0);
        if (Math.Abs(Brightness - clamped) < 0.5)
        {
            return false;
        }

        Brightness = clamped;
        return true;
    }

    private async Task SendWmiBrightnessAsync(byte level)
    {
        try
        {
            var success = await _wmiBrightnessService.SetBrightnessDebouncedAsync(
                Info.Id,
                Info.WmiInstanceName!,
                level);

            if (success && Info.Brightness is not null)
            {
                Info.Brightness = Info.Brightness with { CurrentValue = level };
                StatusText = LocalizationService.Current.Format("WmiStatusFormat", level);
                await _settingsService.SaveAsync();
            }
            else
            {
                StatusText = LocalizationService.Current["WmiSetFailed"];
            }
        }
        catch (Exception ex)
        {
            StatusText = LocalizationService.Current.Format("WmiError", ex.Message);
        }
    }

    partial void OnContrastChanged(int value)
    {
        if (_isInitializing || !IsContrastSupported || Info.Contrast is null)
        {
            return;
        }

        var max = Info.Contrast.MaximumValue == 0 ? 100u : Info.Contrast.MaximumValue;
        var rawValue = (uint)Math.Clamp(Math.Round(value / 100.0 * max), 0, max);
        _ = SendVcpAsync(VcpCode.Contrast, rawValue, updateBrightnessStatus: false);
    }

    private async Task SendVcpAsync(byte vcpCode, uint rawValue, bool updateBrightnessStatus)
    {
        try
        {
            var success = await _ddcCiService.SetVcpFeatureDebouncedAsync(
                Info.Id,
                Info.MonitorHandle,
                Info.PhysicalMonitorIndex,
                vcpCode,
                rawValue);

            if (success)
            {
                if (updateBrightnessStatus && Info.Brightness is not null)
                {
                    Info.Brightness = Info.Brightness with { CurrentValue = rawValue };
                    StatusText = FormatStatusText(rawValue, ReportedMaxBrightness);
                    await _settingsService.SaveAsync();
                }
                else if (vcpCode == VcpCode.Contrast && Info.Contrast is not null)
                {
                    Info.Contrast = Info.Contrast with { CurrentValue = rawValue };
                }
            }
            else
            {
                StatusText = LocalizationService.Current["DdcSetFailed"];
            }
        }
        catch (Exception ex)
        {
            StatusText = LocalizationService.Current.Format("DdcError", ex.Message);
        }
    }

    partial void OnIsHdrEnabledChanged(bool value)
    {
        if (_isInitializing || _isRevertingHdr || !IsHdrSupported)
        {
            return;
        }

        _ = ApplyHdrEnabledAsync(value);
    }

    /// <summary>
    /// 指定された HDR 状態（ON/OFF）を OS へ適用します。
    /// </summary>
    public async Task<bool> SetHdrEnabledAsync(bool enable)
    {
        if (!IsHdrSupported || _hdrService is null)
        {
            return false;
        }

        var success = await ApplyHdrEnabledCoreAsync(enable).ConfigureAwait(true);
        if (success && IsHdrEnabled != enable)
        {
            _isRevertingHdr = true;
            IsHdrEnabled = enable;
            _isRevertingHdr = false;
        }

        return success;
    }

    private async Task ApplyHdrEnabledAsync(bool enable)
    {
        await ApplyHdrEnabledCoreAsync(enable).ConfigureAwait(true);
    }

    private async Task<bool> ApplyHdrEnabledCoreAsync(bool enable)
    {
        if (_hdrService is null)
        {
            return false;
        }

        try
        {
            var success = await _hdrService.SetHdrEnabledAsync(Info.DeviceName, enable).ConfigureAwait(true);
            if (success)
            {
                Info.IsHdrEnabled = enable;
                StatusText = LocalizationService.Current[enable ? "HdrOn" : "HdrOff"];
                return true;
            }

            RevertHdrState(!enable, LocalizationService.Current["HdrSetFailed"]);
            return false;
        }
        catch (Exception ex)
        {
            RevertHdrState(!enable, LocalizationService.Current.Format("HdrError", ex.Message));
            return false;
        }
    }

    private void RevertHdrState(bool previousValue, string message)
    {
        _isRevertingHdr = true;
        IsHdrEnabled = previousValue;
        _isRevertingHdr = false;
        Info.IsHdrEnabled = previousValue;
        StatusText = message;
    }

    private static string FormatStatusText(uint currentRaw, uint reportedMax) =>
        LocalizationService.Current.Format("DdcStatusFormat", currentRaw, reportedMax);
}
