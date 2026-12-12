using System.Management;

namespace MonitorControl.Services;

/// <summary>
/// root\WMI の WmiMonitorBrightness / WmiMonitorBrightnessMethods を用いて
/// 内蔵ディスプレイの輝度を取得・設定するサービス実装です。
/// </summary>
public sealed class WmiBrightnessService : IWmiBrightnessService
{
    private const string WmiNamespace = @"\\.\root\wmi";
    private static readonly TimeSpan DefaultDebounceDelay = TimeSpan.FromMilliseconds(35);

    private readonly DebouncedExecutor _debouncer = new();
    private readonly SemaphoreSlim _wmiLock = new(1, 1);
    private bool _disposed;

    /// <inheritdoc />
    public async Task<IReadOnlyList<WmiBrightnessMonitorInfo>> GetBrightnessMonitorsAsync(
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        return await Task.Run(() =>
        {
            var list = new List<WmiBrightnessMonitorInfo>();
            try
            {
                var scope = new ManagementScope(WmiNamespace);
                scope.Connect();

                using var searcher = new ManagementObjectSearcher(
                    scope,
                    new ObjectQuery("SELECT InstanceName, CurrentBrightness FROM WmiMonitorBrightness"));

                using var results = searcher.Get();
                foreach (ManagementObject obj in results)
                {
                    using (obj)
                    {
                        var instanceName = obj["InstanceName"]?.ToString();
                        var rawBrightness = obj["CurrentBrightness"];
                        if (!string.IsNullOrWhiteSpace(instanceName) && rawBrightness is not null)
                        {
                            var brightness = Convert.ToByte(rawBrightness);
                            list.Add(new WmiBrightnessMonitorInfo(instanceName, brightness));
                        }
                    }
                }
            }
            catch
            {
                // 内蔵パネルが存在しないデスクトップ PC 等では未サポート例外が出るため空で返す
            }

            return (IReadOnlyList<WmiBrightnessMonitorInfo>)list;
        }, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<bool> SetBrightnessDebouncedAsync(
        string monitorId,
        string instanceName,
        byte brightness,
        TimeSpan? delay = null,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        return _debouncer.ExecuteAsync(
            monitorId,
            delay ?? DefaultDebounceDelay,
            ct => SetBrightnessCoreAsync(instanceName, brightness, ct),
            cancellationToken);
    }

    private async Task<bool> SetBrightnessCoreAsync(
        string instanceName,
        byte brightness,
        CancellationToken cancellationToken)
    {
        await _wmiLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                try
                {
                    var scope = new ManagementScope(WmiNamespace);
                    scope.Connect();

                    var escapedInstance = instanceName.Replace("\\", "\\\\", StringComparison.Ordinal)
                        .Replace("'", "\\'", StringComparison.Ordinal);

                    using var searcher = new ManagementObjectSearcher(
                        scope,
                        new ObjectQuery($"SELECT * FROM WmiMonitorBrightnessMethods WHERE InstanceName = '{escapedInstance}'"));

                    using var results = searcher.Get();
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            // Timeout = 1 秒, Brightness = 0..100
                            obj.InvokeMethod("WmiSetBrightness", [1u, brightness]);
                            return true;
                        }
                    }

                    return false;
                }
                catch
                {
                    return false;
                }
            }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _wmiLock.Release();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _debouncer.Dispose();
        _wmiLock.Dispose();
    }
}
