using MonitorControl.Models;

namespace MonitorControl.Services;

/// <summary>
/// Step 1 用の OSD スタブ実装です（Step 3 で実際の OSD ウィンドウへ置き換えます）。
/// </summary>
public sealed class StubOsdService : IOsdService
{
    /// <inheritdoc />
    public void ShowLevel(
        string monitorName,
        string actionLabel,
        double value,
        OsdIconKind iconKind,
        MonitorBounds targetBounds)
    {
    }

    /// <inheritdoc />
    public void ShowInputSwitch(
        string monitorName,
        string inputName,
        MonitorBounds targetBounds)
    {
    }
}
