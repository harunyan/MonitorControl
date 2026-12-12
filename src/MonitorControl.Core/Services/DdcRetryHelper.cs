namespace MonitorControl.Services;

/// <summary>
/// DDC/CI 通信の一時エラーに対する共通リトライヘルパーです。
/// </summary>
public static class DdcRetryHelper
{
    /// <summary>
    /// 参照型を返す処理を、null 以外の結果が得られるまでリトライ実行します。
    /// </summary>
    public static T? Execute<T>(
        Func<T?> action,
        CancellationToken cancellationToken,
        int maxRetryCount,
        TimeSpan retryDelay)
        where T : class
    {
        for (var attempt = 0; attempt <= maxRetryCount; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = action();
            if (result is not null)
            {
                return result;
            }

            if (attempt < maxRetryCount)
            {
                Thread.Sleep(retryDelay);
            }
        }

        return null;
    }

    /// <summary>
    /// 成否を返す処理を、true が返るまでリトライ実行します。
    /// </summary>
    public static bool Execute(
        Func<bool> action,
        CancellationToken cancellationToken,
        int maxRetryCount,
        TimeSpan retryDelay)
    {
        for (var attempt = 0; attempt <= maxRetryCount; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (action())
            {
                return true;
            }

            if (attempt < maxRetryCount)
            {
                Thread.Sleep(retryDelay);
            }
        }

        return false;
    }
}
