using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Pipes;
using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>单个被监管的伪 Worker 进程：通过一条真实命名管道完成握手、请求响应与事件接收，S0 原型实现。</summary>
public sealed partial class WorkerProcess : IAsyncDisposable
{
    /// <summary>Supervisor 运行选项，提供握手/请求超时与数据根目录。</summary>
    private readonly SupervisorOptions _options;

    /// <summary>本 Worker 的启动计划，记录表面、代际与配置等不可变信息。</summary>
    private readonly WorkerPlan _plan;

    /// <summary>仅允许当前用户连接的命名管道服务端，Worker 作为客户端连入。</summary>
    private readonly NamedPipeServerStream _pipe;

    /// <summary>底层 Worker 子进程；启动前为 null。</summary>
    private Process? _process;

    /// <summary>绑定 Worker 进程树的 Job Object，Supervisor 退出时由操作系统收走 Worker。</summary>
    private JobObject? _job;

    /// <summary>从管道读取 JSONL 行的读取器。</summary>
    private StreamReader? _reader;

    /// <summary>向管道写入 JSONL 行的写入器。</summary>
    private StreamWriter? _writer;

    /// <summary>串行化请求/响应写入的异步互斥量。</summary>
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    /// <summary>按消息 ID 索引的待响应请求表。</summary>
    private readonly ConcurrentDictionary<string, TaskCompletionSource<WireEnvelope>> _pending = new();

    /// <summary>按配置代际索引的 firstFrame 事件缓存。</summary>
    private readonly ConcurrentDictionary<string, WorkerFirstFrameEvent> _firstFrames = new();

    /// <summary>用于取消读循环与管道读取的取消令牌源。</summary>
    private readonly CancellationTokenSource _cts = new();

    /// <summary>后台读循环任务；仅用于持有引用。</summary>
    private Task? _readLoop;

    /// <summary>后台进程退出监视任务；仅用于持有引用。</summary>
    private Task? _exitWatch;

    /// <summary>等待 hello 请求到达的完成源。</summary>
    private TaskCompletionSource<WireEnvelope>? _helloTcs;

    /// <summary>进程退出时完成并携带退出码的完成源。</summary>
    private TaskCompletionSource<int>? _processExitTcs;

    /// <summary>Supervisor 出站消息序号，单调递增。</summary>
    private long _outSeq;

    /// <summary>停止流程重入标记：0 表示未进入停止流程，1 表示已进入。</summary>
    private int _disposed;

    /// <summary>是否已进入主动停止流程；为 true 时进程退出或管道关闭不算崩溃。</summary>
    private bool _stopping;

    /// <summary>Worker 的唯一标识，握手时由 Worker 原样回传校验。</summary>
    public string WorkerId { get; }

    /// <summary>本次启动的 Boot 标识，用于识别 Worker 是否被重启替换。</summary>
    public string BootId { get; }

    /// <summary>本 Worker 独占的命名管道名称。</summary>
    public string PipeName { get; }

    /// <summary>该 Worker 负责的外观表面。</summary>
    public string Surface => _plan.Surface;

    /// <summary>该 Worker 的提供者标识。</summary>
    public string ProviderId => _plan.ProviderId;

    /// <summary>最近一次成功 prepare/commit 后生效的配置代际。</summary>
    public string Generation { get; private set; } = "";

    /// <summary>最近一次准备或提交后记录的配置摘要。</summary>
    public string ConfigDigest { get; private set; } = "";

    /// <summary>Worker 当前状态，例如 Stopped、Idle、Ready、Active、Failed。</summary>
    public string State { get; private set; } = "Stopped";

    /// <summary>Worker 子进程的操作系统进程号。</summary>
    public int Pid { get; private set; }

    /// <summary>最近一次错误码，例如 worker.crashed 或协议错误码。</summary>
    public string? LastError { get; private set; }

    /// <summary>最近一次健康事件或 health 响应中的健康状态。</summary>
    public string? LastHealthStatus { get; private set; }

    /// <summary>最近一次健康事件或 health 响应中的心跳时间。</summary>
    public string? LastHealthAt { get; private set; }

    /// <summary>本 Worker 的启动计划。</summary>
    public WorkerPlan Plan => _plan;

    /// <summary>底层 Worker 进程是否仍存活；尚未启动时为 false。</summary>
    public bool IsAlive => _process is { HasExited: false };

    /// <summary>是否已进入主动停止流程。</summary>
    public bool IsStopping => _stopping;

    /// <summary>事件回调：接收事件名与匿名数据对象，通常转发到 Supervisor 的 JSONL 日志。</summary>
    public Action<string, object?>? EventSink { get; set; }

    /// <summary>创建 Worker 实例：生成 Worker/Boot/管道标识并创建仅当前用户可连的命名管道服务端。</summary>
    /// <param name="options">Supervisor 运行选项。</param>
    /// <param name="plan">该 Worker 的启动计划。</param>
    public WorkerProcess(SupervisorOptions options, WorkerPlan plan)
    {
        _options = options;
        _plan = plan;
        WorkerId = Ids.NewWorkerId("live", plan.Surface);
        BootId = Ids.NewBootId();
        PipeName = Ids.NewPipeName("w-" + plan.Surface);
        _pipe = new NamedPipeServerStream(
            PipeName,
            PipeDirection.InOut,
            maxNumberOfServerInstances: 1,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
    }
}
