namespace MonitorControl.Models;

/// <summary>
/// グローバルショートカットに割り当て可能なアクション種別です。
/// </summary>
public enum HotkeyActionType
{
    /// <summary>輝度を上げる。</summary>
    BrightnessUp,

    /// <summary>輝度を下げる。</summary>
    BrightnessDown,

    /// <summary>コントラストを上げる。</summary>
    ContrastUp,

    /// <summary>コントラストを下げる。</summary>
    ContrastDown,

    /// <summary>指定した入力ソースへ切り替える。</summary>
    SwitchInput,

    /// <summary>次の入力ソースへ順番に切り替える。</summary>
    CycleInput,

    /// <summary>HDR の ON / OFF を切り替える。</summary>
    ToggleHdr,

    /// <summary>すべてのディスプレイを省電力モード（画面 OFF）にする。</summary>
    TurnOffDisplays,

    /// <summary>指定した輝度・コントラスト値へ設定する。</summary>
    SetBrightnessAndContrast
}

/// <summary>
/// 登録されたグローバルキーボードショートカット設定を表します。
/// </summary>
public sealed class HotkeyBinding
{
    /// <summary>バインディングの一意な ID。</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Win32 修飾キーフラグ（MOD_ALT=1, MOD_CONTROL=2, MOD_SHIFT=4, MOD_WIN=8）。</summary>
    public uint Modifiers { get; set; }

    /// <summary>Win32 仮想キーコード (VK_*)。</summary>
    public uint VirtualKey { get; set; }

    /// <summary>画面表示用のショートカット文字列（例: Ctrl + Alt + Up）。</summary>
    public string KeyDisplayText { get; set; } = string.Empty;

    /// <summary>実行するアクション。</summary>
    public HotkeyActionType Action { get; set; } = HotkeyActionType.BrightnessUp;

    /// <summary>対象モニター ID（null または空文字の場合は全モニター一括）。</summary>
    public string? TargetMonitorId { get; set; }

    /// <summary>輝度・コントラスト増減時のステップ幅（%）。</summary>
    public int StepPercent { get; set; } = 10;

    /// <summary>入力切替アクション時のターゲット入力コード (VCP 0x60)。</summary>
    public uint? TargetInputCode { get; set; }

    /// <summary>全モニター一括入力切替時のモニター ID ごとの入力コードマップ。</summary>
    public Dictionary<string, uint?> TargetInputsByMonitor { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>固定設定アクション時の目標輝度（0〜100%、null は変更しない）。</summary>
    public int? TargetBrightness { get; set; }

    /// <summary>固定設定アクション時の目標コントラスト（0〜100%、null は変更しない）。</summary>
    public int? TargetContrast { get; set; }

    /// <summary>このショートカットが有効かどうか。</summary>
    public bool IsEnabled { get; set; } = true;
}
