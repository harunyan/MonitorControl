namespace MonitorControl.Services;

/// <summary>
/// Step 1 用のログイン時自動起動スタブ実装です。
/// </summary>
public sealed class StubStartupService : IStartupService
{
    /// <inheritdoc />
    public bool IsEnabled { get; private set; }

    /// <inheritdoc />
    public void SetEnabled(bool enabled)
    {
        IsEnabled = enabled;
    }
}
