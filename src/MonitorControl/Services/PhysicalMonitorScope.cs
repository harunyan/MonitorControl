using Windows.Win32;
using Windows.Win32.Devices.Display;
using Windows.Win32.Graphics.Gdi;

namespace MonitorControl.Services;

/// <summary>
/// HMONITOR から取得した PHYSICAL_MONITOR 配列のライフサイクルを管理し、
/// 破棄時に必ず DestroyPhysicalMonitors を呼び出すスコープクラスです。
/// </summary>
internal sealed class PhysicalMonitorScope : IDisposable
{
    private readonly PHYSICAL_MONITOR[] _monitors;
    private bool _disposed;

    private PhysicalMonitorScope(PHYSICAL_MONITOR[] monitors)
    {
        _monitors = monitors;
    }

    /// <summary>
    /// 取得された物理モニターの一覧。
    /// </summary>
    public IReadOnlyList<PHYSICAL_MONITOR> Monitors => _monitors;

    /// <summary>
    /// 指定された HMONITOR から物理モニター一覧を取得します。
    /// </summary>
    public static unsafe PhysicalMonitorScope? TryCreate(nint monitorHandle)
    {
        var hMonitor = new HMONITOR(monitorHandle);
        uint count = 0;

        if (!PInvoke.GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, &count) || count == 0)
        {
            return null;
        }

        var monitors = new PHYSICAL_MONITOR[count];
        fixed (PHYSICAL_MONITOR* pMonitors = monitors)
        {
            if (!PInvoke.GetPhysicalMonitorsFromHMONITOR(hMonitor, count, pMonitors))
            {
                return null;
            }
        }

        return new PhysicalMonitorScope(monitors);
    }

    /// <summary>
    /// 指定されたインデックスの物理モニターハンドルを取得します。
    /// </summary>
    public bool TryGetHandle(uint index, out Windows.Win32.Foundation.HANDLE handle)
    {
        if (_disposed || index >= _monitors.Length)
        {
            handle = default;
            return false;
        }

        handle = _monitors[index].hPhysicalMonitor;
        return true;
    }

    /// <inheritdoc />
    public unsafe void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_monitors.Length > 0)
        {
            fixed (PHYSICAL_MONITOR* pMonitors = _monitors)
            {
                PInvoke.DestroyPhysicalMonitors((uint)_monitors.Length, pMonitors);
            }
        }
    }
}
