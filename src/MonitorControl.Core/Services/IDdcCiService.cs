using MonitorControl.Models;

namespace MonitorControl.Services;

/// <summary>
/// モニター初期スキャン時に単一ハンドルセッションで取得した DDC/CI スナップショットです。
/// </summary>
public sealed record MonitorDdcSnapshot(
    VcpFeatureValue? Brightness,
    VcpFeatureValue? Contrast,
    VcpFeatureValue? InputSource,
    string? Capabilities);

/// <summary>
/// DDC/CI プロトコルによる VCP 制御を提供するサービスインターフェースです。
/// </summary>
public interface IDdcCiService : IDisposable
{
    /// <summary>
    /// 単一の物理モニターハンドルセッション内で、輝度・コントラスト・入力ソース・Capabilities をまとめて取得します。
    /// </summary>
    Task<MonitorDdcSnapshot> ReadInitialSnapshotAsync(
        nint monitorHandle,
        uint physicalMonitorIndex,
        CancellationToken cancellationToken = default);
    /// <summary>
    /// 指定した物理モニターから VCP 機能の現在値・最大値を読み取ります。
    /// </summary>
    Task<VcpFeatureValue?> GetVcpFeatureAsync(
        nint monitorHandle,
        uint physicalMonitorIndex,
        byte vcpCode,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 指定した物理モニターの VCP 機能に新しい値を設定します。
    /// </summary>
    Task<bool> SetVcpFeatureAsync(
        nint monitorHandle,
        uint physicalMonitorIndex,
        byte vcpCode,
        uint newValue,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 連続操作時のバス負荷を抑えるため、デバウンス付きで VCP 値を設定します。
    /// </summary>
    Task<bool> SetVcpFeatureDebouncedAsync(
        string monitorId,
        nint monitorHandle,
        uint physicalMonitorIndex,
        byte vcpCode,
        uint newValue,
        TimeSpan? delay = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// モニターの DDC/CI Capabilities 文字列を取得します。
    /// </summary>
    Task<string?> GetCapabilitiesAsync(
        nint monitorHandle,
        uint physicalMonitorIndex,
        CancellationToken cancellationToken = default);
}
