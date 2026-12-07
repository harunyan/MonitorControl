using System.Collections.Concurrent;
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

    private readonly ConcurrentDictionary<string, DebounceState> _debounceStates = new();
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
    public async Task<bool> SetBrightnessDebouncedAsync(
        string monitorId,
        string instanceName,
        byte brightness,
        TimeSpan? delay = null,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var state = _debounceStates.GetOrAdd(monitorId, _ => new DebounceState());

        CancellationTokenSource linkedCts;
        CancellationToken token;

        lock (state.SyncRoot)
        {
            if (state.CurrentCts is not null)
            {
                state.CurrentCts.Cancel();
                state.CurrentCts.Dispose();
                state.CurrentCts = null;
            }

            linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            state.CurrentCts = linkedCts;
            token = linkedCts.Token;
        }

        try
        {
            await Task.Delay(delay ?? DefaultDebounceDelay, token).ConfigureAwait(false);
            ReleaseDebounceCts(state, linkedCts);

            return await SetBrightnessCoreAsync(instanceName, brightness, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            ReleaseDebounceCts(state, linkedCts);
            return true;
        }
        catch
        {
            ReleaseDebounceCts(state, linkedCts);
            throw;
        }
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

    private static void ReleaseDebounceCts(DebounceState state, CancellationTokenSource cts)
    {
        lock (state.SyncRoot)
        {
            if (ReferenceEquals(state.CurrentCts, cts))
            {
                state.CurrentCts = null;
                cts.Dispose();
            }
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

        foreach (var state in _debounceStates.Values)
        {
            lock (state.SyncRoot)
            {
                if (state.CurrentCts is not null)
                {
                    state.CurrentCts.Cancel();
                    state.CurrentCts.Dispose();
                    state.CurrentCts = null;
                }
            }
        }

        _debounceStates.Clear();
        _wmiLock.Dispose();
    }

    private sealed class DebounceState
    {
        public object SyncRoot { get; } = new();
        public CancellationTokenSource? CurrentCts { get; set; }
    }
}
