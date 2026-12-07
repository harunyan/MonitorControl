using MonitorControl.Models;

namespace MonitorControl.Services;

/// <summary>
/// Step 1 用のグローバルホットキースタブ実装です。
/// </summary>
public sealed class StubHotkeyService : IHotkeyService
{
    /// <inheritdoc />
    public event EventHandler<HotkeyBinding>? HotkeyTriggered
    {
        add { }
        remove { }
    }

    /// <inheritdoc />
    public HotkeyRegistrationResult RegisterAll(IEnumerable<HotkeyBinding> bindings)
        => new(0, []);

    /// <inheritdoc />
    public void UnregisterAll()
    {
    }

    /// <inheritdoc />
    public void Dispose()
    {
    }
}
