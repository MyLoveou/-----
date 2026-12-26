using System.Diagnostics;
using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>WorkerProcess 的生命周期收尾阶段：优雅停止、强制终止进程树与异步释放。</summary>
public sealed partial class WorkerProcess
{
    /// <summary>主动停止 Worker：先请求优雅停止并等待退出，超时则结束进程树，随后释放管道与写锁。</summary>
    /// <param name="ct">取消令牌，用于取消等待 Worker 退出。</param>
    public async Task StopAsync(CancellationToken ct = default)
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0 && !IsAlive) return;
        _stopping = true;
        if (_process != null && !_process.HasExited)
        {
            try
            {
                await RequestAsync("stop", new StopPayload { Reason = "supervisor-stop", GraceMs = (int)_options.StopTimeout.TotalMilliseconds },
                    "sys-stop-" + WorkerId, null, _options.StopTimeout, ct);
            }
            catch { }
            try { await _process.WaitForExitAsync(ct).WaitAsync(_options.StopTimeout, ct); } catch { }
            if (!_process.HasExited) KillTree();
        }
        State = "Stopped";
        // 正常停止后也清掉残留孙进程；KILL_ON_JOB_CLOSE 是 Supervisor 意外退出时的兜底。
        try { _job?.Kill(0); } catch { }
        try { _cts.Cancel(); } catch { }
        try { _pipe.Dispose(); } catch { }
        try { _writeLock.Dispose(); } catch { }
    }

    /// <summary>强制终止 Worker：标记停止、结束进程树、取消读循环并释放管道，最后把状态置为 Stopped。</summary>
    public async Task KillAsync()
    {
        _stopping = true;
        KillTree();
        try { _cts.Cancel(); } catch { }
        try { _pipe.Dispose(); } catch { }
        State = "Stopped";
        await Task.CompletedTask;
    }

    /// <summary>结束 Worker 进程树：优先终止 Job Object 中的整棵进程树，再兜底调用进程级整树结束并等待最多 3 秒。</summary>
    private void KillTree()
    {
        if (_process == null) return;
        try { _job?.Kill(1); } catch { }
        try
        {
            if (!_process.HasExited)
            {
                _process.Kill(entireProcessTree: true);
                _process.WaitForExit(3000);
            }
        }
        catch { }
    }

    /// <summary>异步释放 Worker：尽力优雅停止，然后释放 Job Object、进程对象与取消令牌源。</summary>
    public async ValueTask DisposeAsync()
    {
        try { await StopAsync(); } catch { }
        try { _job?.Dispose(); } catch { }
        _job = null;
        _process?.Dispose();
        _cts.Dispose();
    }
}
