namespace MonitorControl.Services;

/// <summary>
/// macOS 用のディスプレイ電源制御スタブ実装です。
/// </summary>
public sealed class StubDisplayPowerService : IDisplayPowerService
{
    /// <inheritdoc />
    public bool IsSupported => false;

    /// <inheritdoc />
    public Task TurnOffDisplaysAsync(TimeSpan? delay = null, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}
