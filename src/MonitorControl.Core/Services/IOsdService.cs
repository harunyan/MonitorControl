using MonitorControl.Models;

namespace MonitorControl.Services;

/// <summary>
/// OSD（オンスクリーンディスプレイ）に表示するアイコン種別。
/// </summary>
public enum OsdIconKind
{
    Brightness,
    Contrast
}

/// <summary>
/// ホットキー操作時の OSD（オンスクリーンディスプレイ）表示を行うサービスインターフェースです。
/// </summary>
public interface IOsdService
{
    /// <summary>
    /// 輝度・コントラストなどの数値レベル OSD を指定モニター上に表示します。
    /// </summary>
    void ShowLevel(
        string monitorName,
        string actionLabel,
        double value,
        OsdIconKind iconKind,
        MonitorBounds targetBounds);

    /// <summary>
    /// 入力ソース切り替えの OSD を指定モニター上に表示します。
    /// </summary>
    void ShowInputSwitch(
        string monitorName,
        string inputName,
        MonitorBounds targetBounds);
}
