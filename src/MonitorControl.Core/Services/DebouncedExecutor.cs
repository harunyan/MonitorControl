using System.Collections.Concurrent;

namespace MonitorControl.Services;

/// <summary>
/// 連続操作時の負荷を抑えるため、キー単位で最新リクエストのみを遅延実行するデバウンスヘルパーです。
/// </summary>
public sealed class DebouncedExecutor : IDisposable
{
    private readonly ConcurrentDictionary<string, DebounceState> _states = new(StringComparer.OrdinalIgnoreCase);
    private readonly bool _serializePerKey;
    private bool _disposed;

    /// <summary>
    /// DebouncedExecutor を初期化します。
    /// </summary>
    /// <param name="serializePerKey">実行フェーズをキー単位で直列化するかどうか。</param>
    public DebouncedExecutor(bool serializePerKey = false)
    {
        _serializePerKey = serializePerKey;
    }

    /// <summary>
    /// 指定キーの先行待機リクエストをキャンセルし、遅延後に処理を実行します。
    /// </summary>
    public async Task<bool> ExecuteAsync(
        string key,
        TimeSpan delay,
        Func<CancellationToken, Task<bool>> action,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var state = _states.GetOrAdd(key, _ => new DebounceState());
        var linkedCts = state.ResetAndCreateTokenSource(cancellationToken);

        try
        {
            await Task.Delay(delay, linkedCts.Token).ConfigureAwait(false);
            state.ReleaseIfCurrent(linkedCts);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // 後続の値で上書きキャンセルされた場合は正常終了扱いとする
            state.ReleaseIfCurrent(linkedCts);
            return true;
        }
        catch
        {
            state.ReleaseIfCurrent(linkedCts);
            throw;
        }

        if (!_serializePerKey)
        {
            return await action(cancellationToken).ConfigureAwait(false);
        }

        await state.Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await action(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            state.Gate.Release();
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
        foreach (var state in _states.Values)
        {
            state.Dispose();
        }

        _states.Clear();
    }

    private sealed class DebounceState : IDisposable
    {
        private readonly Lock _sync = new();
        private CancellationTokenSource? _pendingCts;

        public SemaphoreSlim Gate { get; } = new(1, 1);

        public CancellationTokenSource ResetAndCreateTokenSource(CancellationToken externalToken)
        {
            lock (_sync)
            {
                _pendingCts?.Cancel();
                _pendingCts?.Dispose();
                _pendingCts = CancellationTokenSource.CreateLinkedTokenSource(externalToken);
                return _pendingCts;
            }
        }

        public void ReleaseIfCurrent(CancellationTokenSource cts)
        {
            lock (_sync)
            {
                if (ReferenceEquals(_pendingCts, cts))
                {
                    _pendingCts = null;
                    cts.Dispose();
                }
            }
        }

        public void Dispose()
        {
            lock (_sync)
            {
                _pendingCts?.Cancel();
                _pendingCts?.Dispose();
                _pendingCts = null;
            }

            Gate.Dispose();
        }
    }
}
