using MonitorControl.Models;

namespace MonitorControl.Services;

/// <summary>
/// Step 1 用の DDC/CI スタブ実装です（Step 2 で Apple Silicon IOAVService 実装に置き換えます）。
/// </summary>
public sealed class StubDdcCiService : IDdcCiService
{
    /// <inheritdoc />
    public Task<MonitorDdcSnapshot> ReadInitialSnapshotAsync(
        nint monitorHandle,
        uint physicalMonitorIndex,
        CancellationToken cancellationToken = default)
        => Task.FromResult(new MonitorDdcSnapshot(null, null, null, null));

    /// <inheritdoc />
    public Task<VcpFeatureValue?> GetVcpFeatureAsync(
        nint monitorHandle,
        uint physicalMonitorIndex,
        byte vcpCode,
        CancellationToken cancellationToken = default)
        => Task.FromResult<VcpFeatureValue?>(null);

    /// <inheritdoc />
    public Task<bool> SetVcpFeatureAsync(
        nint monitorHandle,
        uint physicalMonitorIndex,
        byte vcpCode,
        uint newValue,
        CancellationToken cancellationToken = default)
        => Task.FromResult(true);

    /// <inheritdoc />
    public Task<bool> SetVcpFeatureDebouncedAsync(
        string monitorId,
        nint monitorHandle,
        uint physicalMonitorIndex,
        byte vcpCode,
        uint newValue,
        TimeSpan? delay = null,
        CancellationToken cancellationToken = default)
        => Task.FromResult(true);

    /// <inheritdoc />
    public Task<string?> GetCapabilitiesAsync(
        nint monitorHandle,
        uint physicalMonitorIndex,
        CancellationToken cancellationToken = default)
        => Task.FromResult<string?>(null);

    /// <inheritdoc />
    public void Dispose()
    {
    }
}
