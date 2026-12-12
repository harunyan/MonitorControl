using System.Runtime.InteropServices;

namespace MonitorControl.Services;

/// <summary>
/// Windows の SC_MONITORPOWER を用いて全ディスプレイを省電力モード（画面 OFF）にするサービスです。
/// </summary>
public sealed class WindowsDisplayPowerService : IDisplayPowerService
{
    private const uint WmSysCommand = 0x0112;
    private const nint ScMonitorPower = 0xF170;
    private const nint MonitorPowerOff = 2;
    private const uint SmtoAbortIfHung = 0x0002;
    private static readonly nint HwndBroadcast = 0xFFFF;
    private static readonly TimeSpan DefaultDelay = TimeSpan.FromMilliseconds(500);

    /// <inheritdoc />
    public bool IsSupported => true;

    /// <inheritdoc />
    public async Task TurnOffDisplaysAsync(TimeSpan? delay = null, CancellationToken cancellationToken = default)
    {
        // ホットキー押下直後の KeyUp やボタンクリックの残響で即復帰しないよう待機する
        var waitTime = delay ?? DefaultDelay;
        if (waitTime > TimeSpan.Zero)
        {
            await Task.Delay(waitTime, cancellationToken).ConfigureAwait(false);
        }

        _ = SendMessageTimeout(
            HwndBroadcast,
            WmSysCommand,
            ScMonitorPower,
            MonitorPowerOff,
            SmtoAbortIfHung,
            1000,
            out _);
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SendMessageTimeout(
        nint hWnd,
        uint msg,
        nint wParam,
        nint lParam,
        uint fuFlags,
        uint uTimeout,
        out nuint lpdwResult);
}
