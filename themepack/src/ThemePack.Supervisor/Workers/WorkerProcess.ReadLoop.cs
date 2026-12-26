using System.Diagnostics;
using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>WorkerProcess 的后台读循环阶段：进程退出监视、JSONL 信封分发、事件处理与协议故障收敛。</summary>
public sealed partial class WorkerProcess
{
    /// <summary>监视 Worker 进程退出；主动停止之外的情况标记为崩溃、唤醒等待中的请求并上报崩溃事件。</summary>
    /// <param name="process">被监视的 Worker 进程。</param>
    /// <param name="tcs">进程退出时写入退出码的完成源。</param>
    private async Task WatchExitAsync(Process process, TaskCompletionSource<int> tcs)
    {
        int code = -1;
        try { await process.WaitForExitAsync(); code = process.ExitCode; } catch { }
        tcs.TrySetResult(code);
        if (!_stopping)
        {
            LastError = ErrorCodes.WorkerCrashed;
            State = "Failed";
            CompletePendingWith(new ThemePackException(ErrorCodes.WorkerCrashed, $"worker exited unexpectedly (code {code})", "runtime", Surface,
                details: new() { ["exitCode"] = code }));
            _helloTcs?.TrySetException(new ThemePackException(ErrorCodes.WorkerCrashed, "worker exited during hello", "validate", Surface,
                details: new() { ["exitCode"] = code }));
            EventSink?.Invoke("worker.crashed", new { workerId = WorkerId, pid = Pid, surface = Surface, exitCode = code });
        }
    }

    /// <summary>后台读循环：逐行读取 Worker 发来的 JSONL 信封并分发；结束或异常时收敛未完成请求。</summary>
    private async Task ReadLoopAsync()
    {
        try
        {
            while (!_cts.IsCancellationRequested)
            {
                var line = await _reader!.ReadLineAsync(_cts.Token);
                if (line == null) break;
                if (!TryDispatchLine(line)) return;
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (!_stopping) OnProtocolFault(ErrorCodes.IpcMalformed, "worker read loop failed: " + ex.Message);
        }
        finally
        {
            OnReadLoopClosed();
        }
    }

    /// <summary>解析并分发单行 Worker 信封：响应交给等待者、hello 交给握手流程、事件交给事件处理器。</summary>
    /// <param name="line">从命名管道读取的一行 JSON 文本。</param>
    /// <returns>可继续读取下一行时返回 true；JSON 格式错误并触发协议故障时返回 false。</returns>
    private bool TryDispatchLine(string line)
    {
        WireEnvelope env;
        try
        {
            env = TpJson.Deserialize<WireEnvelope>(line);
        }
        catch (Exception ex)
        {
            OnProtocolFault(ErrorCodes.IpcMalformed, "malformed JSON from worker: " + ex.Message);
            return false;
        }
        switch (env.Kind)
        {
            case "response":
                ResolvePendingResponse(env);
                return true;
            case "request" when env.Method == "hello":
                _helloTcs?.TrySetResult(env);
                return true;
            case "event":
                HandleEvent(env);
                return true;
            default:
                EventSink?.Invoke("worker.protocol.unknown", new { kind = env.Kind, method = env.Method, eventName = env.Event });
                return true;
        }
    }

    /// <summary>按 ReplyTo 将响应信封交给对应的待响应请求；找不到等待者时直接忽略。</summary>
    /// <param name="env">Worker 返回的响应信封。</param>
    private void ResolvePendingResponse(WireEnvelope env)
    {
        if (env.ReplyTo != null && _pending.TryRemove(env.ReplyTo, out var tcs)) tcs.TrySetResult(env);
    }

    /// <summary>读循环结束时的收敛处理：非主动停止时以 WorkerCrashed 结束所有等待中的请求与 hello 等待。</summary>
    private void OnReadLoopClosed()
    {
        if (_stopping) return;
        CompletePendingWith(new ThemePackException(ErrorCodes.WorkerCrashed, "worker pipe closed", "runtime", Surface));
        _helloTcs?.TrySetException(new ThemePackException(ErrorCodes.WorkerCrashed, "worker pipe closed during hello", "validate", Surface));
    }

    /// <summary>处理协议层故障：记录错误码、置为 Failed、唤醒等待者、上报故障事件并取消读循环。</summary>
    /// <param name="code">错误码，通常为 IpcMalformed。</param>
    /// <param name="message">故障描述。</param>
    private void OnProtocolFault(string code, string message)
    {
        if (_stopping) return;
        LastError = code;
        State = "Failed";
        CompletePendingWith(new ThemePackException(code, message, "runtime", Surface));
        _helloTcs?.TrySetException(new ThemePackException(code, message, "validate", Surface));
        EventSink?.Invoke("worker.protocol.fault", new { workerId = WorkerId, surface = Surface, code, message });
        try { _cts.Cancel(); } catch { }
    }

    /// <summary>处理 Worker 事件：按事件名分派到 state、firstFrame、health、error 等处理器，解析异常时上报解析失败事件。</summary>
    /// <param name="env">Worker 发来的事件信封。</param>
    private void HandleEvent(WireEnvelope env)
    {
        try
        {
            switch (env.Event)
            {
                case "state":
                    HandleStateEvent(env);
                    break;
                case "firstFrame":
                    HandleFirstFrameEvent(env);
                    break;
                case "health":
                    HandleHealthEvent(env);
                    break;
                case "error":
                    HandleErrorEvent(env);
                    break;
                case "log":
                    break;
                default:
                    EventSink?.Invoke("worker.event.unknown", new { workerId = WorkerId, surface = Surface, eventName = env.Event });
                    break;
            }
        }
        catch (Exception ex)
        {
            EventSink?.Invoke("worker.event.parse.failed", new { workerId = WorkerId, surface = Surface, error = ex.Message });
        }
    }

    /// <summary>处理 state 事件：更新状态、代际与最近错误，并转发 worker.state 事件。</summary>
    /// <param name="env">携带 <c>WorkerStateEvent</c> 负载的事件信封。</param>
    private void HandleStateEvent(WireEnvelope env)
    {
        var e = TpJson.FromElement<WorkerStateEvent>(env.Payload);
        if (e != null)
        {
            State = e.State;
            if (!string.IsNullOrEmpty(e.Generation)) Generation = e.Generation!;
            if (e.Error != null) LastError = e.Error.Code;
        }
        EventSink?.Invoke("worker.state", new { workerId = WorkerId, surface = Surface, generation = env.Generation, payload = env.Payload });
    }

    /// <summary>处理 firstFrame 事件：按代际缓存首帧记录并转发 worker.firstFrame 事件。</summary>
    /// <param name="env">携带 <c>WorkerFirstFrameEvent</c> 负载的事件信封。</param>
    private void HandleFirstFrameEvent(WireEnvelope env)
    {
        var f = TpJson.FromElement<WorkerFirstFrameEvent>(env.Payload);
        if (f != null) _firstFrames[f.Generation] = f;
        EventSink?.Invoke("worker.firstFrame", new { workerId = WorkerId, surface = Surface, generation = env.Generation, payload = env.Payload });
    }

    /// <summary>处理 health 事件：刷新最近健康状态与心跳时间。</summary>
    /// <param name="env">携带 <c>WorkerHealthEvent</c> 负载的事件信封。</param>
    private void HandleHealthEvent(WireEnvelope env)
    {
        var h = TpJson.FromElement<WorkerHealthEvent>(env.Payload);
        if (h != null)
        {
            LastHealthStatus = h.Status;
            LastHealthAt = h.LastHeartbeatAt;
        }
    }

    /// <summary>处理 error 事件：记录错误码并转发 worker.error 事件。</summary>
    /// <param name="env">携带错误对象的事件信封。</param>
    private void HandleErrorEvent(WireEnvelope env)
    {
        if (env.Error != null) LastError = env.Error.Code;
        EventSink?.Invoke("worker.error", new { workerId = WorkerId, surface = Surface, error = env.Error });
    }

    /// <summary>以同一异常唤醒所有仍在等待响应的请求。</summary>
    /// <param name="ex">用于结束等待的异常实例。</param>
    private void CompletePendingWith(Exception ex)
    {
        foreach (var key in _pending.Keys.ToArray())
        {
            if (_pending.TryRemove(key, out var tcs)) tcs.TrySetException(ex);
        }
    }
}
