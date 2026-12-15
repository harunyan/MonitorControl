namespace MonitorControl.Services;

/// <summary>
/// macOS 用の右クリックメニュー登録スタブ実装です。
/// </summary>
public sealed class StubContextMenuService : IContextMenuService
{
    /// <inheritdoc />
    public bool IsSupported => false;

    /// <inheritdoc />
    public bool IsEnabled => false;

    /// <inheritdoc />
    public void SetEnabled(bool enabled)
    {
    }
}
