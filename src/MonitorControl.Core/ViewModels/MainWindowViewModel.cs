using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MonitorControl.Models;
using MonitorControl.Services;

namespace MonitorControl.ViewModels;

/// <summary>
/// 表示言語の選択肢を表します。
/// </summary>
public sealed partial class LanguageOption(AppLanguage language, string labelKey) : ObservableObject
{
    /// <summary>言語モード。</summary>
    public AppLanguage Language { get; } = language;

    /// <summary>ローカライズキー。</summary>
    public string LabelKey { get; } = labelKey;

    /// <summary>UI 表示ラベル。</summary>
    public string Label => LocalizationService.Current[LabelKey];

    /// <summary>言語変更時にラベルの再評価を通知します。</summary>
    public void NotifyLabelChanged() => OnPropertyChanged(nameof(Label));
}

/// <summary>
/// 表示テーマの選択肢を表します。
/// </summary>
public sealed partial class ThemeOption(AppThemeMode mode, string labelKey) : ObservableObject
{
    /// <summary>テーマモード。</summary>
    public AppThemeMode Mode { get; } = mode;

    /// <summary>ローカライズキー。</summary>
    public string LabelKey { get; } = labelKey;

    /// <summary>UI 表示ラベル。</summary>
    public string Label => LocalizationService.Current[LabelKey];

    /// <summary>言語変更時にラベルの再評価を通知します。</summary>
    public void NotifyLabelChanged() => OnPropertyChanged(nameof(Label));
}

/// <summary>
/// メインウィンドウの ViewModel です。
/// </summary>
public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly IMonitorService _monitorService;
    private readonly IDdcCiService _ddcCiService;
    private readonly IWmiBrightnessService _wmiBrightnessService;
    private readonly ISettingsService _settingsService;
    private readonly IThemeService _themeService;
    private readonly IStartupService _startupService;
    private readonly IUpdateService _updateService;
    private readonly IDispatcherService _dispatcherService;
    private readonly IHdrService? _hdrService;
    private readonly IDisplayPowerService? _displayPowerService;
    private readonly IContextMenuService? _contextMenuService;
    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private bool _isInitializingAutoStart = true;
    private bool _isInitializingContextMenu = true;
    private bool _isInitializingLanguage = true;
    private bool _isInitializingTheme = true;
    private DateTimeOffset _lastUpdateCheck = DateTimeOffset.MinValue;
    private bool _isCheckingUpdate;

    private double _lastCanvasWidth = 800;
    private double _lastCanvasHeight = 220;

    /// <summary>
    /// ウィンドウタイトルを取得します。
    /// </summary>
    [ObservableProperty]
    private string _applicationTitle = "MonitorControl";

    /// <summary>
    /// 現在のステータス説明を取得します。
    /// </summary>
    [ObservableProperty]
    private string _statusMessage = string.Empty;

    /// <summary>
    /// 配置図上で現在選択されているモニター。
    /// </summary>
    [ObservableProperty]
    private MonitorItemViewModel? _selectedMonitor;

    /// <summary>
    /// 表示中のタブインデックス（0: モニター制御、1: ショートカット設定）。
    /// </summary>
    [ObservableProperty]
    private int _selectedTabIndex;

    /// <summary>
    /// Windows サインイン時の自動起動が有効かどうか。
    /// </summary>
    [ObservableProperty]
    private bool _isAutoStartEnabled;

    /// <summary>
    /// デスクトップ等の右クリックメニューへの登録が有効かどうか。
    /// </summary>
    [ObservableProperty]
    private bool _isContextMenuEnabled;

    /// <summary>
    /// ディスプレイ情報の読み込み中かどうか。
    /// </summary>
    [ObservableProperty]
    private bool _isLoading = true;

    /// <summary>
    /// 利用可能な更新情報。
    /// </summary>
    [ObservableProperty]
    private UpdateInfo? _availableUpdate;

    /// <summary>
    /// 更新通知バーを表示するかどうか。
    /// </summary>
    [ObservableProperty]
    private bool _isUpdateAvailable;

    /// <summary>
    /// 更新ダウンロード・適用処理を実行中かどうか。
    /// </summary>
    [ObservableProperty]
    private bool _isUpdating;

    /// <summary>
    /// 更新通知バーに表示するメッセージ。
    /// </summary>
    [ObservableProperty]
    private string _updateMessage = string.Empty;

    /// <summary>
    /// 現在選択中の表示言語オプション。
    /// </summary>
    [ObservableProperty]
    private LanguageOption _selectedLanguageOption;

    [ObservableProperty]
    private ThemeOption _selectedThemeOption;

    /// <summary>
    /// 選択可能な表示言語一覧。
    /// </summary>
    public IReadOnlyList<LanguageOption> LanguageOptions { get; } =
    [
        new(AppLanguage.System, "LangSystem"),
        new(AppLanguage.English, "LangEnglish"),
        new(AppLanguage.Japanese, "LangJapanese")
    ];

    /// <summary>
    /// 選択可能な表示テーマ一覧。
    /// </summary>
    public IReadOnlyList<ThemeOption> ThemeOptions { get; } =
    [
        new(AppThemeMode.System, "ThemeSystem"),
        new(AppThemeMode.Light, "ThemeLight"),
        new(AppThemeMode.Dark, "ThemeDark")
    ];

    /// <summary>
    /// 更新適用のためアプリケーション終了を要求するイベントです。
    /// </summary>
    public event EventHandler? ExitForUpdateRequested;

    /// <summary>
    /// グローバルショートカット設定用 ViewModel。
    /// </summary>
    public HotkeySettingsViewModel HotkeySettings { get; }

    /// <summary>
    /// 検出されたモニターの一覧（保存された並び順で管理）。
    /// </summary>
    public ObservableCollection<MonitorItemViewModel> Monitors { get; } = [];

    /// <summary>
    /// Directory.Build.props から取得したアプリバージョンを取得します。
    /// </summary>
    public string AppVersion { get; } = $"v{AppVersionProvider.GetVersion()}";

    /// <summary>
    /// 全ディスプレイ一括の画面 OFF 機能が利用可能かどうか。
    /// </summary>
    public bool IsDisplayPowerOffSupported => _displayPowerService?.IsSupported == true;

    /// <summary>
    /// 右クリックメニューへの登録機能が利用可能かどうか。
    /// </summary>
    public bool IsContextMenuSupported => _contextMenuService?.IsSupported == true;

    /// <summary>
    /// MainWindowViewModel を初期化します。
    /// </summary>
    public MainWindowViewModel(
        IMonitorService monitorService,
        IDdcCiService ddcCiService,
        IWmiBrightnessService wmiBrightnessService,
        ISettingsService settingsService,
        IThemeService themeService,
        IStartupService startupService,
        IUpdateService updateService,
        IDispatcherService dispatcherService,
        HotkeySettingsViewModel hotkeySettings,
        IHdrService? hdrService = null,
        IDisplayPowerService? displayPowerService = null,
        IContextMenuService? contextMenuService = null)
    {
        _monitorService = monitorService;
        _ddcCiService = ddcCiService;
        _wmiBrightnessService = wmiBrightnessService;
        _settingsService = settingsService;
        _themeService = themeService;
        _startupService = startupService;
        _updateService = updateService;
        _dispatcherService = dispatcherService;
        _hdrService = hdrService;
        _displayPowerService = displayPowerService;
        _contextMenuService = contextMenuService;
        HotkeySettings = hotkeySettings;

        _statusMessage = LocalizationService.Current["DetectingStatus"];
        _selectedLanguageOption = LanguageOptions.FirstOrDefault(
            l => l.Language == _settingsService.Current.Language) ?? LanguageOptions[0];
        _isInitializingLanguage = false;

        _selectedThemeOption = ThemeOptions.FirstOrDefault(
            t => t.Mode == _settingsService.Current.Theme) ?? ThemeOptions[0];
        _isInitializingTheme = false;

        _isAutoStartEnabled = _startupService.IsEnabled;
        _isInitializingAutoStart = false;

        _isContextMenuEnabled = _contextMenuService?.IsEnabled ?? false;
        _isInitializingContextMenu = false;

        LocalizationService.Current.LanguageChanged += OnLanguageChanged;
        _monitorService.MonitorsChanged += OnMonitorsChanged;
        _monitorService.PowerResumed += OnPowerResumed;
        _ = RefreshMonitorsInternalAsync(restoreSavedBrightness: true);
    }

    partial void OnSelectedLanguageOptionChanged(LanguageOption value)
    {
        if (_isInitializingLanguage)
        {
            return;
        }

        _settingsService.Current.Language = value.Language;
        _ = _settingsService.SaveAsync();
        LocalizationService.Current.SetLanguage(value.Language);
    }

    partial void OnSelectedThemeOptionChanged(ThemeOption value)
    {
        if (_isInitializingTheme)
        {
            return;
        }

        _settingsService.Current.Theme = value.Mode;
        _ = _settingsService.SaveAsync();
        _themeService.ApplyTheme(value.Mode);
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        foreach (var option in LanguageOptions)
        {
            option.NotifyLabelChanged();
        }

        foreach (var option in ThemeOptions)
        {
            option.NotifyLabelChanged();
        }

        foreach (var monitor in Monitors)
        {
            monitor.RefreshLocalizedText();
        }

        HotkeySettings.RefreshLocalizedText();

        if (!IsLoading)
        {
            var controllableCount = Monitors.Count(m => m.IsBrightnessSupported);
            StatusMessage = LocalizationService.Current.Format("DetectedSummary", Monitors.Count, controllableCount);
        }

        if (AvailableUpdate is not null && !IsUpdating)
        {
            UpdateMessage = LocalizationService.Current.Format(
                "UpdateAvailableMessage",
                AvailableUpdate.TagName.TrimStart('v', 'V'),
                AppVersion);
        }
    }

    partial void OnIsAutoStartEnabledChanged(bool value)
    {
        if (_isInitializingAutoStart)
        {
            return;
        }

        try
        {
            _startupService.SetEnabled(value);
            StatusMessage = LocalizationService.Current[value ? "AutoStartEnabled" : "AutoStartDisabled"];
        }
        catch (Exception ex)
        {
            StatusMessage = LocalizationService.Current.Format("AutoStartError", ex.Message);
            _isInitializingAutoStart = true;
            IsAutoStartEnabled = !value;
            _isInitializingAutoStart = false;
        }
    }

    partial void OnIsContextMenuEnabledChanged(bool value)
    {
        if (_isInitializingContextMenu || _contextMenuService is null)
        {
            return;
        }

        try
        {
            _contextMenuService.SetEnabled(value);
            StatusMessage = LocalizationService.Current[value ? "ContextMenuEnabled" : "ContextMenuDisabled"];
        }
        catch (Exception ex)
        {
            StatusMessage = LocalizationService.Current.Format("ContextMenuError", ex.Message);
            _isInitializingContextMenu = true;
            IsContextMenuEnabled = !value;
            _isInitializingContextMenu = false;
        }
    }

    /// <summary>
    /// 設定画面が開かれたタイミングで、必要であれば最新バージョンの確認を行います。
    /// </summary>
    public async Task CheckForUpdateIfNeededAsync()
    {
        if (_isCheckingUpdate || IsUpdating)
        {
            return;
        }

        if (DateTimeOffset.UtcNow - _lastUpdateCheck < TimeSpan.FromMinutes(10))
        {
            return;
        }

        _isCheckingUpdate = true;
        try
        {
            _lastUpdateCheck = DateTimeOffset.UtcNow;
            var update = await _updateService.CheckForUpdateAsync();
            if (update is not null)
            {
                AvailableUpdate = update;
                UpdateMessage = LocalizationService.Current.Format(
                    "UpdateAvailableMessage",
                    update.TagName.TrimStart('v', 'V'),
                    AppVersion);
                IsUpdateAvailable = true;
            }
        }
        finally
        {
            _isCheckingUpdate = false;
        }
    }

    /// <summary>
    /// すべてのディスプレイを省電力モード（画面 OFF）へ移行します。
    /// </summary>
    [RelayCommand]
    private async Task TurnOffDisplaysAsync()
    {
        if (_displayPowerService is { IsSupported: true })
        {
            await _displayPowerService.TurnOffDisplaysAsync();
        }
    }

    /// <summary>
    /// 新バージョンのダウンロードと再起動更新を実行します。
    /// </summary>
    [RelayCommand]
    private async Task InstallUpdateAsync()
    {
        if (AvailableUpdate is null || IsUpdating)
        {
            return;
        }

        IsUpdating = true;
        var progress = new Progress<string>(msg => UpdateMessage = msg);

        try
        {
            await _updateService.ApplyUpdateAndRestartAsync(AvailableUpdate, progress);
            ExitForUpdateRequested?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            IsUpdating = false;
            UpdateMessage = LocalizationService.Current.Format("UpdateFailed", ex.Message);
        }
    }

    /// <summary>
    /// GitHub Releases ページをブラウザで開きます。
    /// </summary>
    [RelayCommand]
    private void OpenReleasePage()
    {
        if (AvailableUpdate is null)
        {
            return;
        }

        Process.Start(new ProcessStartInfo(AvailableUpdate.ReleaseUrl)
        {
            UseShellExecute = true
        });
    }

    /// <summary>
    /// 更新通知バーを閉じます。
    /// </summary>
    [RelayCommand]
    private void DismissUpdate()
    {
        IsUpdateAvailable = false;
    }

    /// <summary>
    /// 表示タブ（0: モニター制御、1: ショートカット設定）を切り替えます。
    /// </summary>
    [RelayCommand]
    private void SelectTab(string indexText)
    {
        if (int.TryParse(indexText, out var index))
        {
            SelectedTabIndex = index;
        }
    }

    /// <summary>
    /// 配置図キャンバスまたは並び順バー上のモニターを選択します。
    /// </summary>
    [RelayCommand]
    private void SelectMonitor(MonitorItemViewModel? monitor)
    {
        if (monitor is null)
        {
            return;
        }

        SelectedMonitor = monitor;
    }

    /// <summary>
    /// 選択中モニターの並び順を 1 つ前へ移動し、設定を保存します。
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanMoveEarlier))]
    private async Task MoveSelectedMonitorEarlierAsync()
    {
        if (SelectedMonitor is null)
        {
            return;
        }

        var index = Monitors.IndexOf(SelectedMonitor);
        if (index <= 0)
        {
            return;
        }

        Monitors.Move(index, index - 1);
        await SaveMonitorOrderAsync();
    }

    /// <summary>
    /// 選択中モニターの並び順を 1 つ後へ移動し、設定を保存します。
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanMoveLater))]
    private async Task MoveSelectedMonitorLaterAsync()
    {
        if (SelectedMonitor is null)
        {
            return;
        }

        var index = Monitors.IndexOf(SelectedMonitor);
        if (index < 0 || index >= Monitors.Count - 1)
        {
            return;
        }

        Monitors.Move(index, index + 1);
        await SaveMonitorOrderAsync();
    }

    private bool CanMoveEarlier() => SelectedMonitor is not null && Monitors.IndexOf(SelectedMonitor) > 0;

    private bool CanMoveLater() => SelectedMonitor is not null
        && Monitors.IndexOf(SelectedMonitor) is >= 0 and var idx
        && idx < Monitors.Count - 1;

    partial void OnSelectedMonitorChanged(MonitorItemViewModel? oldValue, MonitorItemViewModel? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.IsSelected = false;
        }

        if (newValue is not null)
        {
            newValue.IsSelected = true;
        }

        NotifyOrderCommandsCanExecute();
    }

    /// <summary>
    /// キャンバスサイズに応じて各モニターの配置座標を再計算します。
    /// </summary>
    public void UpdateLayout(double canvasWidth, double canvasHeight)
    {
        if (canvasWidth <= 0 || canvasHeight <= 0)
        {
            return;
        }

        _lastCanvasWidth = canvasWidth;
        _lastCanvasHeight = canvasHeight;

        if (Monitors.Count == 0)
        {
            return;
        }

        var rawList = Monitors.Select(m => m.Info).ToList();
        var layout = MonitorLayoutCalculator.CalculateLayout(rawList, canvasWidth, canvasHeight);

        foreach (var monitor in Monitors)
        {
            if (layout.TryGetValue(monitor.Id, out var rect))
            {
                monitor.UpdateCanvasRect(rect);
            }
        }
    }

    /// <summary>
    /// 接続中のモニターを再検出して一覧および配置図を更新します。
    /// </summary>
    [RelayCommand]
    public Task RefreshMonitorsAsync() => RefreshMonitorsInternalAsync(restoreSavedBrightness: false);

    private async Task RefreshMonitorsInternalAsync(bool restoreSavedBrightness)
    {
        await _refreshGate.WaitAsync();
        IsLoading = true;
        StatusMessage = LocalizationService.Current["FetchingStatus"];
        var previousSelectedId = SelectedMonitor?.Id;

        try
        {
            var detected = await _monitorService.GetMonitorsAsync();

            // 旧 ID（\\.\DISPLAYx#0）で保存された設定があれば新しい EDID ID へ引き継ぐ
            foreach (var info in detected)
            {
                var legacyId = $"{info.DeviceName}#{info.PhysicalMonitorIndex}";
                _settingsService.MigrateMonitorSettingsIfNeeded(legacyId, info.Id);
            }

            await _settingsService.SaveAsync();

            // 保存された SortOrder に従って並び替え（未保存のものは元の検出順を維持）
            var ordered = detected
                .Select((info, originalIndex) => new
                {
                    Info = info,
                    SortKey = _settingsService.GetOrCreateMonitorSettings(info.Id).SortOrder ?? (1000 + originalIndex),
                    OriginalIndex = originalIndex
                })
                .OrderBy(x => x.SortKey)
                .ThenBy(x => x.OriginalIndex)
                .ToList();

            Monitors.Clear();
            for (var i = 0; i < ordered.Count; i++)
            {
                var vm = new MonitorItemViewModel(
                    ordered[i].Info,
                    _ddcCiService,
                    _wmiBrightnessService,
                    _settingsService,
                    _hdrService)
                {
                    Index = i + 1
                };
                Monitors.Add(vm);

                if (restoreSavedBrightness)
                {
                    vm.RestoreSavedBrightnessIfNeeded();
                }
            }

            UpdateLayout(_lastCanvasWidth, _lastCanvasHeight);

            // 以前選択していたモニター、または先頭モニターを選択状態にする
            SelectedMonitor = Monitors.FirstOrDefault(m => m.Id == previousSelectedId)
                ?? Monitors.FirstOrDefault();

            HotkeySettings.UpdateMonitors(Monitors);
            NotifyOrderCommandsCanExecute();

            var controllableCount = detected.Count(m => m.IsDdcSupported || m.IsWmiBrightnessSupported);
            StatusMessage = LocalizationService.Current.Format("DetectedSummary", detected.Count, controllableCount);
        }
        catch (Exception ex)
        {
            StatusMessage = LocalizationService.Current.Format("DetectionError", ex.Message);
        }
        finally
        {
            IsLoading = false;
            _refreshGate.Release();
        }
    }

    private async Task SaveMonitorOrderAsync()
    {
        for (var i = 0; i < Monitors.Count; i++)
        {
            Monitors[i].Index = i + 1;
            var settings = _settingsService.GetOrCreateMonitorSettings(Monitors[i].Id);
            settings.SortOrder = i;
        }

        NotifyOrderCommandsCanExecute();
        await _settingsService.SaveAsync();
    }

    private void NotifyOrderCommandsCanExecute()
    {
        MoveSelectedMonitorEarlierCommand.NotifyCanExecuteChanged();
        MoveSelectedMonitorLaterCommand.NotifyCanExecuteChanged();
    }

    private void OnMonitorsChanged(object? sender, EventArgs e)
    {
        // SystemEvents は別スレッドから通知される場合があるため UI スレッドへディスパッチ
        _dispatcherService.InvokeAsync(() => RefreshMonitorsInternalAsync(restoreSavedBrightness: true));
    }

    private void OnPowerResumed(object? sender, EventArgs e)
    {
        // 休止・スリープ復帰直後はパネル電源および DDC/CI 応答が不安定なため少し待機してから復元する
        _ = Task.Run(async () =>
        {
            await Task.Delay(2000).ConfigureAwait(false);
            _dispatcherService.InvokeAsync(() => RefreshMonitorsInternalAsync(restoreSavedBrightness: true));
        });
    }
}
