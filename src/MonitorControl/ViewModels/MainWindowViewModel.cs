using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MonitorControl.Services;

namespace MonitorControl.ViewModels;

/// <summary>
/// メインウィンドウの ViewModel です。
/// </summary>
public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly IMonitorService _monitorService;
    private readonly IDdcCiService _ddcCiService;
    private readonly IWmiBrightnessService _wmiBrightnessService;
    private readonly ISettingsService _settingsService;
    private readonly IStartupService _startupService;
    private readonly IUpdateService _updateService;
    private bool _isInitializingAutoStart = true;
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
    private string _statusMessage = "モニターを検出しています...";

    /// <summary>
    /// ディスプレイ情報の読み込み中かどうか。
    /// </summary>
    [ObservableProperty]
    private bool _isLoading = true;

    /// <summary>
    /// 配置図上で現在選択されているモニター。
    /// </summary>
    [ObservableProperty]
    private MonitorItemViewModel? _selectedMonitor;

    [ObservableProperty]
    private int _selectedTabIndex;

    [ObservableProperty]
    private bool _isAutoStartEnabled;

    [ObservableProperty]
    private UpdateInfo? _availableUpdate;

    [ObservableProperty]
    private bool _isUpdateAvailable;

    [ObservableProperty]
    private bool _isUpdating;

    [ObservableProperty]
    private string _updateMessage = string.Empty;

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
    /// MainWindowViewModel を初期化します。
    /// </summary>
    public MainWindowViewModel(
        IMonitorService monitorService,
        IDdcCiService ddcCiService,
        IWmiBrightnessService wmiBrightnessService,
        ISettingsService settingsService,
        IStartupService startupService,
        IUpdateService updateService,
        HotkeySettingsViewModel hotkeySettings)
    {
        _monitorService = monitorService;
        _ddcCiService = ddcCiService;
        _wmiBrightnessService = wmiBrightnessService;
        _settingsService = settingsService;
        _startupService = startupService;
        _updateService = updateService;
        HotkeySettings = hotkeySettings;

        _isAutoStartEnabled = _startupService.IsEnabled;
        _isInitializingAutoStart = false;

        _monitorService.MonitorsChanged += OnMonitorsChanged;
        _ = RefreshMonitorsAsync();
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
            StatusMessage = value
                ? "Windows サインイン時の自動起動（トレイ常駐）を有効にしました。"
                : "Windows サインイン時の自動起動を無効にしました。";
        }
        catch (Exception ex)
        {
            StatusMessage = $"自動起動設定の変更に失敗しました: {ex.Message}";
            _isInitializingAutoStart = true;
            IsAutoStartEnabled = !value;
            _isInitializingAutoStart = false;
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
                UpdateMessage = $"新バージョン v{update.TagName.TrimStart('v', 'V')} が GitHub に公開されています（現在: {AppVersion}）。";
                IsUpdateAvailable = true;
            }
        }
        finally
        {
            _isCheckingUpdate = false;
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
            UpdateMessage = $"更新に失敗しました: {ex.Message}";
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
    public async Task RefreshMonitorsAsync()
    {
        IsLoading = true;
        StatusMessage = "モニター構成と DDC/CI 状態を取得しています...";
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
                    _settingsService)
                {
                    Index = i + 1
                };
                Monitors.Add(vm);
            }

            UpdateLayout(_lastCanvasWidth, _lastCanvasHeight);

            // 以前選択していたモニター、または先頭モニターを選択状態にする
            SelectedMonitor = Monitors.FirstOrDefault(m => m.Id == previousSelectedId)
                ?? Monitors.FirstOrDefault();

            HotkeySettings.UpdateMonitors(Monitors);
            NotifyOrderCommandsCanExecute();

            var controllableCount = detected.Count(m => m.IsDdcSupported || m.IsWmiBrightnessSupported);
            StatusMessage = $"{detected.Count} 台のモニターを検出しました（輝度制御対応: {controllableCount} 台）。配置図または並び順バーから選択・制御できます。";
        }
        catch (Exception ex)
        {
            StatusMessage = $"モニター検出中にエラーが発生しました: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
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
        Application.Current?.Dispatcher.InvokeAsync(RefreshMonitorsAsync);
    }
}
