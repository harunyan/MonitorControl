namespace MonitorControl.Services;

/// <summary>
/// macOS 用の HDR 制御スタブ実装です。
/// </summary>
public sealed class StubHdrService : IHdrService
{
    /// <inheritdoc />
    public Task<bool> SetHdrEnabledAsync(
        string deviceName,
        bool enable,
        CancellationToken cancellationToken = default)
        => Task.FromResult(false);
}
