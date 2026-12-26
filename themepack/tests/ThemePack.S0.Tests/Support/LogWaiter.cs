using Xunit.Sdk;

namespace ThemePack.S0.Tests;

/// <summary>对共享日志与外部状态文件的轮询等待封装；超时抛出带日志尾部的 xUnit 失败。</summary>
public static class LogWaiter
{
    /// <summary>等待日志中出现至少 count 行指定事件；超时抛出 XunitException 并附最近 4000 字符日志。</summary>
    public static async Task WaitForEventAsync(string logPath, string eventName, int count, int timeoutMs)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            if (SharedFile.CountEventLines(logPath, eventName) >= count) return;
            await Task.Delay(25);
        }
        var text = File.Exists(logPath) ? string.Join("\n", SharedFile.ReadAllLines(logPath)) : "(no log)";
        throw new XunitException($"timed out waiting for log event {eventName} (count {count}); log tail:\n{SharedFile.Tail(text, 4000)}");
    }

    /// <summary>等待文本文件内容包含指定片段；超时抛出 XunitException。</summary>
    public static async Task WaitForFileContainsAsync(string path, string needle, int timeoutMs)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            if (File.Exists(path) && SharedFile.ReadAllText(path).Contains(needle)) return;
            await Task.Delay(30);
        }
        throw new XunitException($"timed out waiting for {needle} in {path}");
    }
}
