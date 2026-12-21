namespace MonitorControl.Resources;

/// <summary>
/// アプリケーション全体で使用する英語・日本語のローカライズ文字列定義です。
/// </summary>
internal static class AppStrings
{
    public static readonly IReadOnlyDictionary<string, string> English = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        // 共通・ヘッダー
        ["AppTitle"] = "MonitorControl",
        ["AutoStartToggle"] = OperatingSystem.IsMacOS() ? "Start at login" : "Start on Windows sign-in",
        ["ContextMenuToggle"] = "Context Menu",
        ["ContextMenuTooltip"] = "Add \"Open MoniCon\" to the desktop/folder background context menu (Shift + Right Click)",
        ["ContextMenuOpenTitle"] = "Open MoniCon",
        ["ContextMenuEnabled"] = "Added \"Open MoniCon\" to the context menu.",
        ["ContextMenuDisabled"] = "Removed \"Open MoniCon\" from the context menu.",
        ["ContextMenuError"] = "Context menu error: {0}",
        ["LanguageLabel"] = "Language:",
        ["LangSystem"] = "System",
        ["LangEnglish"] = "English",
        ["LangJapanese"] = "日本語",
        ["ThemeLabel"] = "Theme:",
        ["ThemeSystem"] = "System",
        ["ThemeLight"] = "Light",
        ["ThemeDark"] = "Dark",
        ["TabMonitorControl"] = "Monitors",
        ["TabShortcutSettings"] = "Shortcuts",
        ["RefreshButton"] = "Refresh",

        // 更新バー
        ["UpdateAvailableMessage"] = "New version v{0} is available on GitHub (Current: {1}).",
        ["UpdateReleaseDetails"] = "Release Notes",
        ["UpdateInstallNow"] = "Update Now",
        ["UpdateCloseTooltip"] = "Dismiss",
        ["UpdateDownloading"] = "Downloading v{0}...",
        ["UpdateExtracting"] = "Extracting update package...",
        ["UpdateRestarting"] = "Applying update and restarting...",
        ["UpdateFailed"] = "Update failed: {0}",

        // 配置図・読み込み
        ["LoadingMonitors"] = "Detecting displays and reading DDC/CI...",
        ["OrderLabel"] = "Order:",
        ["MoveEarlier"] = "◀ Earlier",
        ["MoveLater"] = "Later ▶",
        ["PrimaryBadge"] = "Primary",
        ["DetectingStatus"] = "Detecting monitors...",
        ["FetchingStatus"] = "Reading monitor layout and DDC/CI state...",
        ["DetectedSummary"] = "Detected {0} monitor(s) (Brightness control: {1}). Click a monitor in the layout or order bar.",
        ["DetectionError"] = "Error detecting monitors: {0}",

        // モニター詳細パネル
        ["ScaleCorrectionLabel"] = "Brightness scale:",
        ["ScaleStandard"] = "Standard (×1.0)",
        ["ScaleHalf"] = "Half (×0.5 / for 2-step OSD)",
        ["ScaleDouble"] = "Double (×2.0 / for half OSD)",
        ["BrightnessLabel"] = "Brightness",
        ["ContrastLabel"] = "Contrast",
        ["CurrentInputLabel"] = "Current Input",
        ["InputHint"] = "* Drag ⋮⋮ on the left to reorder in real time, or edit names",
        ["InputDragTooltip"] = "Drag up/down to reorder",
        ["InUseBadge"] = "Active",
        ["SwitchButton"] = "Switch",

        // ステータス文言
        ["DdcStatusFormat"] = "DDC/CI Ready (Sent: {0} / Max: {1})",
        ["WmiStatusFormat"] = OperatingSystem.IsMacOS()
            ? "Built-in Brightness Ready ({0}%)"
            : "WMI Brightness Ready (Built-in: {0}%)",
        ["DdcNotSupported"] = "DDC/CI not supported or no response",
        ["DdcSetFailed"] = "Failed to set DDC/CI value",
        ["DdcError"] = "DDC/CI error: {0}",
        ["WmiSetFailed"] = "Failed to set WMI brightness",
        ["WmiError"] = "WMI error: {0}",
        ["InputUnavailable"] = "Unavailable (VCP 0x60 no response)",
        ["InputSwitchFailed"] = "Failed to switch input ({0})",
        ["InputSwitched"] = "Switched input to {0}",
        ["InputAlreadyActive"] = "{0} is already active (skipped)",
        ["InputSwitchError"] = "Input switch error: {0}",

        // 自動起動
        ["AutoStartEnabled"] = OperatingSystem.IsMacOS()
            ? "Enabled auto-start at login (minimized to menu bar)."
            : "Enabled Windows sign-in auto-start (minimized to tray).",
        ["AutoStartDisabled"] = OperatingSystem.IsMacOS()
            ? "Disabled auto-start at login."
            : "Disabled Windows sign-in auto-start.",
        ["AutoStartError"] = "Failed to update auto-start setting: {0}",

        // フッター
        ["FooterTitle"] = "Auto-save & layout",
        ["FooterMessage"] = "Monitor order, brightness scale, input names, window size, and shortcuts are saved automatically.",

        // トレイ・ポップアップ
        ["TrayPopupTitle"] = "MonitorControl Quick Controls",
        ["TrayPopupHeader"] = "Quick Controls",
        ["TrayRefreshTooltip"] = "Refresh monitors",
        ["TrayOpenSettings"] = "Open Settings",
        ["TrayMenuOpenSettings"] = "Open Settings",
        ["TrayMenuRefresh"] = "Refresh Monitors",
        ["TrayMenuExit"] = "Exit",
        ["TrayInputLabel"] = "Input:",

        // OSD
        ["OsdAllMonitors"] = "All Monitors",
        ["OsdInputSwitch"] = "Input",
        ["OsdNextInput"] = "Next Input",

        // ショートカット設定
        ["HotkeyRegisterTitle"] = "Register New Global Shortcut",
        ["HotkeyKeyLabel"] = "Shortcut Key (click & press)",
        ["HotkeyKeyPlaceholder"] = "e.g. Ctrl + Alt + Up",
        ["HotkeyClear"] = "Clear",
        ["HotkeyTargetLabel"] = "Target Monitor",
        ["HotkeyActionLabel"] = "Action",
        ["HotkeyStepLabel"] = "Step (%)",
        ["HotkeyTargetInputLabel"] = "Target Input",
        ["HotkeyPerMonitorInputsLabel"] = "Target Input per Monitor",
        ["HotkeyAddButton"] = "Add Shortcut",
        ["HotkeyListTitle"] = "Registered Shortcuts",
        ["HotkeyTestButton"] = "Test",
        ["HotkeyDeleteButton"] = "Delete",
        ["HotkeyAllMonitors"] = "All Monitors",
        ["HotkeyDoNotChange"] = "(Do not change)",
        ["HotkeyPromptPressKey"] = "Click the shortcut key box and press a key combination.",
        ["HotkeyPromptNeedKey"] = "Please press a shortcut key first.",
        ["HotkeyPromptNeedInput"] = "Please select a target input.",
        ["HotkeyPromptNeedOneMonitor"] = "Please select a target input for at least one monitor.",
        ["HotkeyConflictWarning"] = "Warning: {0} could not be registered because it conflicts with another app or OS.",
        ["HotkeyActiveCount"] = "{0} global shortcut(s) active.",

        // アクション名
        ["ActionBrightnessUp"] = "Brightness Up",
        ["ActionBrightnessDown"] = "Brightness Down",
        ["ActionContrastUp"] = "Contrast Up",
        ["ActionContrastDown"] = "Contrast Down",
        ["ActionSwitchInput"] = "Switch to Specific Input",
        ["ActionCycleInput"] = "Cycle to Next Input",
        ["ActionToggleHdr"] = "Toggle HDR (ON/OFF)",
        ["ActionTurnOffDisplays"] = "Turn Off All Displays",
        ["ActionSetBrightnessAndContrast"] = "Set Brightness & Contrast",
        ["HotkeySetBrightnessLabel"] = "Set Brightness (%)",
        ["HotkeySetContrastLabel"] = "Set Contrast (%)",
        ["HotkeyPromptNeedBrightnessOrContrast"] = "Enable at least brightness or contrast.",
        ["ActionFormatSetBrightness"] = "Brightness {0}%",
        ["ActionFormatSetContrast"] = "Contrast {0}%",
        ["ActionFormatSetBrightnessAndContrast"] = "Brightness {0}% / Contrast {1}%",
        ["TurnOffDisplaysButton"] = "Display Off",
        ["TurnOffDisplaysTooltip"] = "Turn off all displays (wake on mouse or keyboard input)",
        ["HdrLabel"] = "HDR:",
        ["HdrOn"] = "HDR ON",
        ["HdrOff"] = "HDR OFF",
        ["HdrSetFailed"] = "Failed to toggle HDR.",
        ["HdrError"] = "HDR error: {0}",
        ["ActionFormatBrightnessUp"] = "Brightness +{0}%",
        ["ActionFormatBrightnessDown"] = "Brightness -{0}%",
        ["ActionFormatContrastUp"] = "Contrast +{0}%",
        ["ActionFormatContrastDown"] = "Contrast -{0}%",
        ["ActionFormatSwitchInput"] = "Input → {0}",
        ["ActionInputSwitchFallback"] = "Switch Input",
        ["MonitorPrefixFormat"] = "Monitor {0}",

        // エラーダイアログ
        ["UnhandledErrorTitle"] = "MonitorControl Error",
        ["UnhandledErrorBody"] = "An unexpected error occurred:\n\n{0}"
    };

    public static readonly IReadOnlyDictionary<string, string> Japanese = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        // 共通・ヘッダー
        ["AppTitle"] = "MonitorControl",
        ["AutoStartToggle"] = OperatingSystem.IsMacOS() ? "ログイン時に自動起動" : "サインイン時に自動起動",
        ["ContextMenuToggle"] = "右クリックメニュー",
        ["ContextMenuTooltip"] = "デスクトップ等の右クリックメニュー（Shift + 右クリック）に「MoniCon を開く」を追加します",
        ["ContextMenuOpenTitle"] = "MoniCon を開く",
        ["ContextMenuEnabled"] = "右クリックメニューに「MoniCon を開く」を登録しました。",
        ["ContextMenuDisabled"] = "右クリックメニューから「MoniCon を開く」を削除しました。",
        ["ContextMenuError"] = "右クリックメニュー設定エラー: {0}",
        ["LanguageLabel"] = "言語:",
        ["LangSystem"] = "システム",
        ["LangEnglish"] = "English",
        ["LangJapanese"] = "日本語",
        ["ThemeLabel"] = "テーマ:",
        ["ThemeSystem"] = "システム",
        ["ThemeLight"] = "ライト",
        ["ThemeDark"] = "ダーク",
        ["TabMonitorControl"] = "モニター制御",
        ["TabShortcutSettings"] = "ショートカット設定",
        ["RefreshButton"] = "再検出",

        // 更新バー
        ["UpdateAvailableMessage"] = "新バージョン v{0} が GitHub に公開されています（現在: {1}）。",
        ["UpdateReleaseDetails"] = "リリース詳細",
        ["UpdateInstallNow"] = "今すぐ更新",
        ["UpdateCloseTooltip"] = "閉じる",
        ["UpdateDownloading"] = "v{0} をダウンロードしています...",
        ["UpdateExtracting"] = "更新ファイルを展開しています...",
        ["UpdateRestarting"] = "更新を適用して再起動しています...",
        ["UpdateFailed"] = "更新に失敗しました: {0}",

        // 配置図・読み込み
        ["LoadingMonitors"] = "ディスプレイ構成と DDC/CI を読み込んでいます...",
        ["OrderLabel"] = "並び順:",
        ["MoveEarlier"] = "◀ 前へ",
        ["MoveLater"] = "後へ ▶",
        ["PrimaryBadge"] = "プライマリ",
        ["DetectingStatus"] = "モニターを検出しています...",
        ["FetchingStatus"] = "モニター構成と DDC/CI 状態を取得しています...",
        ["DetectedSummary"] = "{0} 台のモニターを検出しました（輝度制御対応: {1} 台）。配置図または並び順バーから選択・制御できます。",
        ["DetectionError"] = "モニター検出中にエラーが発生しました: {0}",

        // モニター詳細パネル
        ["ScaleCorrectionLabel"] = "輝度スケール補正:",
        ["ScaleStandard"] = "標準 (×1.0)",
        ["ScaleHalf"] = "半分に補正 (×0.5 / OSDが倍になる機種用)",
        ["ScaleDouble"] = "2倍に補正 (×2.0 / OSDが半分になる機種用)",
        ["BrightnessLabel"] = "輝度",
        ["ContrastLabel"] = "コントラスト",
        ["CurrentInputLabel"] = "現在の入力",
        ["InputHint"] = "※ 左端の ⋮⋮ を掴んで上下にドラッグするとリアルタイムで並び替えできます",
        ["InputDragTooltip"] = "掴んで上下にドラッグで並び替え",
        ["InUseBadge"] = "使用中",
        ["SwitchButton"] = "切替",

        // ステータス文言
        ["DdcStatusFormat"] = "DDC/CI 対応（送信値: {0} / 報告最大値: {1}）",
        ["WmiStatusFormat"] = OperatingSystem.IsMacOS()
            ? "内蔵ディスプレイ輝度対応（{0}%）"
            : "WMI 輝度対応（内蔵ディスプレイ: {0}%）",
        ["DdcNotSupported"] = "DDC/CI 非対応または応答なし",
        ["DdcSetFailed"] = "DDC/CI 設定に失敗しました",
        ["DdcError"] = "DDC/CI エラー: {0}",
        ["WmiSetFailed"] = "WMI 輝度設定に失敗しました",
        ["WmiError"] = "WMI エラー: {0}",
        ["InputUnavailable"] = "取得不可 (VCP 0x60 非応答)",
        ["InputSwitchFailed"] = "入力切替に失敗しました ({0})",
        ["InputSwitched"] = "入力を {0} に切り替えました",
        ["InputAlreadyActive"] = "すでに {0} が選択されています（切替スキップ）",
        ["InputSwitchError"] = "入力切替エラー: {0}",

        // 自動起動
        ["AutoStartEnabled"] = OperatingSystem.IsMacOS()
            ? "ログイン時の自動起動（メニューバー常駐）を有効にしました。"
            : "Windows サインイン時の自動起動（トレイ常駐）を有効にしました。",
        ["AutoStartDisabled"] = OperatingSystem.IsMacOS()
            ? "ログイン時の自動起動を無効にしました。"
            : "Windows サインイン時の自動起動を無効にしました。",
        ["AutoStartError"] = "自動起動設定の変更に失敗しました: {0}",

        // フッター
        ["FooterTitle"] = "設定保存・並び順変更に対応",
        ["FooterMessage"] = "輝度スケール補正・入力名・モニター並び順・ウィンドウサイズ・ショートカットは自動保存されます。",

        // トレイ・ポップアップ
        ["TrayPopupTitle"] = "MonitorControl クイック操作",
        ["TrayPopupHeader"] = "クイック操作",
        ["TrayRefreshTooltip"] = "モニター再検出",
        ["TrayOpenSettings"] = "設定を開く",
        ["TrayMenuOpenSettings"] = "設定を開く",
        ["TrayMenuRefresh"] = "モニター再検出",
        ["TrayMenuExit"] = "終了",
        ["TrayInputLabel"] = "入力:",

        // OSD
        ["OsdAllMonitors"] = "全モニター",
        ["OsdInputSwitch"] = "入力切替",
        ["OsdNextInput"] = "次の入力",

        // ショートカット設定
        ["HotkeyRegisterTitle"] = "新しいグローバルショートカットを登録",
        ["HotkeyKeyLabel"] = "ショートカットキー（クリックして押下）",
        ["HotkeyKeyPlaceholder"] = "例: Ctrl + Alt + Up",
        ["HotkeyClear"] = "クリア",
        ["HotkeyTargetLabel"] = "対象モニター",
        ["HotkeyActionLabel"] = "アクション",
        ["HotkeyStepLabel"] = "変化量 (%)",
        ["HotkeyTargetInputLabel"] = "切り替え先入力",
        ["HotkeyPerMonitorInputsLabel"] = "モニターごとの切り替え先入力",
        ["HotkeyAddButton"] = "ショートカットを追加",
        ["HotkeyListTitle"] = "登録済みショートカット一覧",
        ["HotkeyTestButton"] = "テスト",
        ["HotkeyDeleteButton"] = "削除",
        ["HotkeyAllMonitors"] = "全モニター一括",
        ["HotkeyDoNotChange"] = "（変更しない）",
        ["HotkeyPromptPressKey"] = "登録したいショートカットキー欄をクリックしてキーを押してください。",
        ["HotkeyPromptNeedKey"] = "先にショートカットキーを入力してください。",
        ["HotkeyPromptNeedInput"] = "切り替え先の入力を選択してください。",
        ["HotkeyPromptNeedOneMonitor"] = "少なくとも 1 台以上のモニターで切り替え先入力を指定してください。",
        ["HotkeyConflictWarning"] = "警告: {0} は他アプリまたは OS と競合しているため登録できませんでした。",
        ["HotkeyActiveCount"] = "{0} 件のグローバルショートカットが有効です。",

        // アクション名
        ["ActionBrightnessUp"] = "輝度を上げる",
        ["ActionBrightnessDown"] = "輝度を下げる",
        ["ActionContrastUp"] = "コントラストを上げる",
        ["ActionContrastDown"] = "コントラストを下げる",
        ["ActionSwitchInput"] = "指定の入力へ切り替え",
        ["ActionCycleInput"] = "次の入力へ順番に切り替え",
        ["ActionToggleHdr"] = "HDR ON / OFF 切替",
        ["ActionTurnOffDisplays"] = "全画面を省電力 OFF",
        ["ActionSetBrightnessAndContrast"] = "輝度・コントラストを指定値に設定",
        ["HotkeySetBrightnessLabel"] = "輝度を指定 (%)",
        ["HotkeySetContrastLabel"] = "コントラストを指定 (%)",
        ["HotkeyPromptNeedBrightnessOrContrast"] = "輝度またはコントラストの少なくとも一方を有効にしてください。",
        ["ActionFormatSetBrightness"] = "輝度 {0}%",
        ["ActionFormatSetContrast"] = "コントラスト {0}%",
        ["ActionFormatSetBrightnessAndContrast"] = "輝度 {0}% / コントラスト {1}%",
        ["TurnOffDisplaysButton"] = "画面 OFF",
        ["TurnOffDisplaysTooltip"] = "すべてのディスプレイを省電力モード（画面 OFF）にします（マウス・キー操作で復帰）",
        ["HdrLabel"] = "HDR:",
        ["HdrOn"] = "HDR ON",
        ["HdrOff"] = "HDR OFF",
        ["HdrSetFailed"] = "HDR の切り替えに失敗しました。",
        ["HdrError"] = "HDR エラー: {0}",
        ["ActionFormatBrightnessUp"] = "輝度 +{0}%",
        ["ActionFormatBrightnessDown"] = "輝度 -{0}%",
        ["ActionFormatContrastUp"] = "コントラスト +{0}%",
        ["ActionFormatContrastDown"] = "コントラスト -{0}%",
        ["ActionFormatSwitchInput"] = "入力切替 → {0}",
        ["ActionInputSwitchFallback"] = "入力切替",
        ["MonitorPrefixFormat"] = "モニター{0}",

        // エラーダイアログ
        ["UnhandledErrorTitle"] = "MonitorControl エラー",
        ["UnhandledErrorBody"] = "予期しないエラーが発生しました:\n\n{0}"
    };
}
