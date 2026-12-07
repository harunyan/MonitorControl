namespace MonitorControl.Services;

/// <summary>
/// Step 1 用の内蔵ディスプレイ輝度スタブ実装です（Step 2 で DisplayServices 実装に置き換えます）。
/// </summary>
public sealed class StubWmiBrightnessService : IWmiBrightnessService
{
    /// <inheritdoc />
    public Task<IReadOnlyList<WmiBrightnessMonitorInfo>> GetBrightnessMonitorsAsync(
        CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<WmiBrightnessMonitorInfo>>([]);

    /// <inheritdoc />
    public Task<bool> SetBrightnessDebouncedAsync(
        string monitorId,
        string instanceName,
        byte brightness,
        TimeSpan? delay = null,
        CancellationToken cancellationToken = default)
        => Task.FromResult(true);

    /// <inheritdoc />
    public void Dispose()
    {
    }
}
