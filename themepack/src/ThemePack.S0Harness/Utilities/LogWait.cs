namespace ThemePack.S0Harness;

/// <summary>轮询 supervisor 日志以等待指定事件出现，用于自动重启等异步收敛场景。</summary>
public static class LogWait
{
    /// <summary>在超时时间内等待日志出现指定事件；超时返回 false，不抛出异常。</summary>
    public static async Task<bool> WaitForEventAsync(string path, string eventName, int timeoutMs)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            if (SharedFile.ReadAllText(path).Contains($"\"event\":\"{eventName}\"")) return true;
            await Task.Delay(30);
        }
        return false;
    }
}
