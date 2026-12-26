using System.Diagnostics;
using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>WorkerProcess 的启动与握手阶段：构造 Worker 环境、绑定 Job Object、连接管道并完成 hello/welcome 交换。</summary>
public sealed partial class WorkerProcess
{
    /// <summary>启动伪 Worker 进程并完成命名管道连接、hello 校验与 welcome 下发，成功后进入 Idle 状态。</summary>
    /// <param name="ct">取消令牌，用于取消管道连接与握手等待。</param>
    public async Task StartAsync(CancellationToken ct = default)
    {
        _process = StartWorkerProcess();
        Pid = _process.Id;
        BindJobObject();
        InitializeHandshake();
        await WaitForPipeConnectionAsync(ct);
        InitializePipeStreams();
        await WaitForHelloAsync(ct);
        var hello = await ReceiveHelloAsync();
        await ValidateHelloAsync(hello);
        await SendWelcomeAsync(hello, ct);
        State = "Idle";
        EventSink?.Invoke("worker.hello", new { workerId = WorkerId, pid = Pid, surface = Surface, generation = Generation });
    }

    /// <summary>按启动计划构造环境并启动伪 Worker 子进程。</summary>
    /// <returns>已启动的 Worker 进程对象。</returns>
    private Process StartWorkerProcess()
    {
        var psi = WorkerStartEnvironment.Build(_options, _plan, PipeName, WorkerId, BootId);
        return Process.Start(psi) ?? throw new ThemePackException(ErrorCodes.WorkerStartFailed, "failed to start fake worker");
    }

    /// <summary>创建并绑定 Job Object；失败时结束子进程、清理句柄并抛出 WorkerStartFailed。</summary>
    private void BindJobObject()
    {
        try
        {
            _job = JobObject.Create();
            _job.Assign(_process!);
        }
        catch (Exception ex)
        {
            try { if (!_process!.HasExited) _process.Kill(entireProcessTree: true); } catch { }
            try { _job?.Dispose(); } catch { }
            _job = null;
            throw new ThemePackException(ErrorCodes.WorkerStartFailed, "failed to bind worker to Job Object: " + ex.Message, "validate", _plan.Surface);
        }
    }

    /// <summary>初始化 hello/进程退出两个完成源，并启动后台退出监视任务。</summary>
    private void InitializeHandshake()
    {
        var process = _process!;
        _processExitTcs = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        _helloTcs = new TaskCompletionSource<WireEnvelope>(TaskCreationOptions.RunContinuationsAsynchronously);
        _exitWatch = Task.Run(() => WatchExitAsync(process, _processExitTcs), CancellationToken.None);
    }

    /// <summary>等待 Worker 连入命名管道；连接超时或进程提前退出时终止 Worker 并抛出对应错误。</summary>
    /// <param name="ct">取消令牌。</param>
    private async Task WaitForPipeConnectionAsync(CancellationToken ct)
    {
        var connTask = _pipe.WaitForConnectionAsync(ct);
        var timeoutTask = Task.Delay(_options.HandshakeTimeout, ct);
        var exitTask = _processExitTcs!.Task;
        var comp = await Task.WhenAny(connTask, exitTask, timeoutTask);
        if (comp == timeoutTask)
        {
            await KillAsync();
            throw new ThemePackException(ErrorCodes.WorkerHandshakeTimeout, "worker connect timeout", "validate", _plan.Surface);
        }
        if (comp == exitTask)
        {
            await KillAsync();
            throw new ThemePackException(ErrorCodes.WorkerStartFailed, "worker exited before connecting", "validate", _plan.Surface,
                details: new() { ["exitCode"] = exitTask.IsCompletedSuccessfully ? exitTask.Result : -1 });
        }
        await connTask;
    }

    /// <summary>在已连接的管道上创建文本读写器并启动后台读循环。</summary>
    private void InitializePipeStreams()
    {
        _reader = PipeText.CreateReader(_pipe);
        _writer = PipeText.CreateWriter(_pipe);
        _readLoop = Task.Run(ReadLoopAsync, CancellationToken.None);
    }

    /// <summary>等待 Worker 的 hello 请求；超时或进程提前退出时终止 Worker 并抛出对应错误。</summary>
    /// <param name="ct">取消令牌。</param>
    private async Task WaitForHelloAsync(CancellationToken ct)
    {
        var helloTcs = _helloTcs!;
        var exitTask = _processExitTcs!.Task;
        var helloTimeout = Task.Delay(_options.HandshakeTimeout, ct);
        var helloComp = await Task.WhenAny(helloTcs.Task, exitTask, helloTimeout);
        if (helloComp == helloTimeout)
        {
            await KillAsync();
            throw new ThemePackException(ErrorCodes.WorkerHandshakeTimeout, "worker hello timeout", "validate", _plan.Surface);
        }
        if (helloComp == exitTask)
        {
            var msg = helloTcs.Task.Exception?.InnerException?.Message ?? "worker exited during hello";
            await KillAsync();
            throw new ThemePackException(ErrorCodes.WorkerCrashed, msg, "validate", _plan.Surface);
        }
    }

    /// <summary>接收 hello 信封；若 hello 等待失败则终止 Worker 并归一化为协议异常。</summary>
    /// <returns>Worker 发来的 hello 信封。</returns>
    private async Task<WireEnvelope> ReceiveHelloAsync()
    {
        try
        {
            return await _helloTcs!.Task;
        }
        catch (Exception ex)
        {
            await KillAsync();
            throw ex is ThemePackException tpe ? tpe : new ThemePackException(ErrorCodes.IpcMalformed, ex.Message, "validate", _plan.Surface);
        }
    }

    /// <summary>校验 hello 身份；不匹配时回送未授权错误、终止 Worker 并抛出 IpcUnauthorized。</summary>
    /// <param name="hello">待校验的 hello 信封。</param>
    private async Task ValidateHelloAsync(WireEnvelope hello)
    {
        var parsed = WorkerHelloValidator.Parse(hello);
        if (WorkerHelloValidator.Matches(parsed, WorkerId, BootId, _plan.Surface, Pid)) return;
        await TrySendErrorAsync(hello.MessageId, ErrorObject.Of(ErrorCodes.IpcUnauthorized, "worker hello identity mismatch", "validate", _plan.Surface));
        await KillAsync();
        throw new ThemePackException(ErrorCodes.IpcUnauthorized, "worker hello identity mismatch", "validate", _plan.Surface);
    }

    /// <summary>向 Worker 回送欢迎负载，确认会话、Worker 标识、协议版本与 Supervisor 版本。</summary>
    /// <param name="hello">已校验通过的 hello 信封，其消息 ID 作为响应目标。</param>
    /// <param name="ct">取消令牌。</param>
    private async Task SendWelcomeAsync(WireEnvelope hello, CancellationToken ct)
    {
        await SendResponseAsync(hello.MessageId, new WelcomePayload
        {
            SessionId = _options.SessionId,
            WorkerId = WorkerId,
            ProtocolVersion = "1.0",
            SupervisorVersion = _options.SupervisorVersion,
        }, cancellationToken: ct);
    }
}
