using System.Diagnostics;

namespace MonitorControl.Services;

/// <summary>
/// macOS の pmset (displaysleepnow) を用いて全ディスプレイを省電力モード（画面 OFF）にするサービスです。
/// </summary>
public sealed class MacDisplayPowerService : IDisplayPowerService
{
    private static readonly TimeSpan DefaultDelay = TimeSpan.FromMilliseconds(500);

    /// <inheritdoc />
    public bool IsSupported => OperatingSystem.IsMacOS();

    /// <inheritdoc />
    public async Task TurnOffDisplaysAsync(TimeSpan? delay = null, CancellationToken cancellationToken = default)
    {
        if (!IsSupported)
        {
            return;
        }

        // ホットキー離しやクリック残響で即座に復帰しないよう待機する
        var waitTime = delay ?? DefaultDelay;
        if (waitTime > TimeSpan.Zero)
        {
            await Task.Delay(waitTime, cancellationToken).ConfigureAwait(false);
        }

        var psi = new ProcessStartInfo
        {
            FileName = "/usr/bin/pmset",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true
        };
        psi.ArgumentList.Add("displaysleepnow");

        using var process = Process.Start(psi)
            ?? throw new InvalidOperationException("pmset プロセスの起動に失敗しました。");

        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        if (process.ExitCode != 0)
        {
            var error = await process.StandardError.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
            throw new InvalidOperationException(
                string.IsNullOrWhiteSpace(error)
                    ? $"画面スリープの実行に失敗しました (exit={process.ExitCode})。"
                    : error.Trim());
        }
    }
}
