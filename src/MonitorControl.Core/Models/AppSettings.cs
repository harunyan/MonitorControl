namespace MonitorControl.Models;

/// <summary>
/// アプリケーションの表示言語設定を表します。
/// </summary>
public enum AppLanguage
{
    /// <summary>OS のシステム言語に従う。</summary>
    System,

    /// <summary>英語。</summary>
    English,

    /// <summary>日本語。</summary>
    Japanese
}

/// <summary>
/// アプリケーションの表示テーマ設定を表します。
/// </summary>
public enum AppThemeMode
{
    /// <summary>OS のシステム設定に従う。</summary>
    System,

    /// <summary>ライトテーマ。</summary>
    Light,

    /// <summary>ダークテーマ。</summary>
    Dark
}

/// <summary>
/// アプリケーション全体の設定データを表します。
/// </summary>
public sealed class AppSettings
{
    /// <summary>
    /// 表示言語設定（既定はシステム言語）。
    /// </summary>
    public AppLanguage Language { get; set; } = AppLanguage.System;

    /// <summary>
    /// 表示テーマ設定（既定はシステム設定）。
    /// </summary>
    public AppThemeMode Theme { get; set; } = AppThemeMode.System;

    /// <summary>
    /// メインウィンドウのサイズ・位置設定。
    /// </summary>
    public WindowSettings Window { get; set; } = new();

    /// <summary>
    /// モニター識別子ごとの個別設定マップ。
    /// </summary>
    public Dictionary<string, MonitorSettings> Monitors { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 登録されているグローバルショートカット一覧。
    /// </summary>
    public List<HotkeyBinding> Hotkeys { get; set; } = [];
}

/// <summary>
/// ウィンドウのサイズ・表示位置・最大化状態の保存設定を表します。
/// </summary>
public sealed class WindowSettings
{
    /// <summary>ウィンドウ幅。</summary>
    public double? Width { get; set; }

    /// <summary>ウィンドウ高さ。</summary>
    public double? Height { get; set; }

    /// <summary>ウィンドウ左端座標。</summary>
    public double? Left { get; set; }

    /// <summary>ウィンドウ上端座標。</summary>
    public double? Top { get; set; }

    /// <summary>最大化状態かどうか。</summary>
    public bool IsMaximized { get; set; }

    /// <summary>モニター配置図エリアの高さ。</summary>
    public double? MonitorCanvasHeight { get; set; }
}

/// <summary>
/// 個別モニターの保存設定を表します。
/// </summary>
public sealed class MonitorSettings
{
    /// <summary>手動設定された表示順（小さいほど先頭）。未設定時は null。</summary>
    public int? SortOrder { get; set; }

    /// <summary>輝度スケール補正倍率（標準: 1.0, 半分: 0.5, 2倍: 2.0）。</summary>
    public double BrightnessScaleMultiplier { get; set; } = 1.0;

    /// <summary>最後にユーザーが設定した輝度（%）。電源復帰時の復元に利用します。</summary>
    public double? SavedBrightness { get; set; }

    /// <summary>入力ソースコード (VCP 0x60) ごとのカスタム表示名。</summary>
    public Dictionary<uint, string> InputCustomNames { get; set; } = new();

    /// <summary>手動変更された入力ソースの表示順（コード値のリスト）。</summary>
    public List<uint> InputOrder { get; set; } = [];

    /// <summary>取得済みの対応入力コードキャッシュ（Capabilities 一時取得失敗時のフォールバック用）。</summary>
    public List<uint> CachedInputCodes { get; set; } = [];
}
