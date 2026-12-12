using MonitorControl.Models;

namespace MonitorControl.Services;

/// <summary>
/// 接続中のディスプレイモニターの検出・構成監視を行うサービスインターフェースです。
/// </summary>
public interface IMonitorService : IDisposable
{
    /// <summary>
    /// ディスプレイの接続変更や配置変更が検出された際に発生します。
    /// </summary>
    event EventHandler? MonitorsChanged;

    /// <summary>
    /// スリープや休止状態からの電源復帰が検出された際に発生します。
    /// </summary>
    event EventHandler? PowerResumed;

    /// <summary>
    /// 接続中のすべてのディスプレイモニター情報と初期 DDC/CI 状態を取得します。
    /// </summary>
    Task<IReadOnlyList<DisplayMonitorInfo>> GetMonitorsAsync(CancellationToken cancellationToken = default);
}
