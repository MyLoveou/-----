using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>
/// S0 监督器运行时：以单写者闸门串行化 apply/rollback/disable/restore-baseline/uninstall 事务与 profile.apply 实时变更，
/// 维护基线、上一版本快照、工作进程监督与启动恢复；按业务动作拆分到 Runtime 下的多个 partial 文件。
/// </summary>
public sealed partial class SupervisorRuntime : IAsyncDisposable
{
    /// <summary>监督器启动与运行期间使用的配置选项。</summary>
    private readonly SupervisorOptions _options;

    /// <summary>数据根目录下的状态、快照、日志与配置持久化存储。</summary>
    private readonly StateStore _store;

    /// <summary>写操作互斥闸门，保证同一时刻只有一个写事务或实时变更在执行。</summary>
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>保护活动工作进程列表的锁。</summary>
    private readonly object _workersLock = new();

    /// <summary>当前由监督器托管的活动工作进程集合。</summary>
    private readonly List<WorkerProcess> _workers = new();

    /// <summary>当前用户的 SID 哈希，用于基线归属与状态记录。</summary>
    private readonly string _userSidHash;

    /// <summary>控制命名管道的名称；启动时生成并写入控制管道文件。</summary>
    private string _controlPipeName = "";

    /// <summary>控制命名管道的鉴权令牌；启动时生成并写入令牌文件。</summary>
    private string _controlToken = "";

    /// <summary>控制命名管道服务端；未启用控制服务时为空。</summary>
    private ControlServer? _control;

    /// <summary>当前生效的主题状态；为空表示尚未应用主题。</summary>
    private ActiveState? _active;

    /// <summary>上一次被替换的主题快照；为空表示没有可回滚的上一版本。</summary>
    private PreviousState? _previous;

    /// <summary>首次接管前捕获的外部状态基线；为空表示尚未捕获。</summary>
    private Baseline? _baseline;

    /// <summary>监督器是否已完成启动流程。</summary>
    private bool _started;

    /// <summary>监督器是否正在停止，用于通知监控循环尽快退出。</summary>
    private bool _stopping;

    /// <summary>工作进程崩溃监控循环的取消源。</summary>
    private CancellationTokenSource? _monitorCts;

    /// <summary>工作进程崩溃监控循环的后台任务。</summary>
    private Task? _monitorTask;

    /// <summary>自动重启已耗尽、不再尝试拉起的工作进程 ID 集合。</summary>
    private readonly HashSet<string> _restartSuppressed = new();

    /// <summary>收到 app.exit 控制请求后完成退出的信号源。</summary>
    private readonly TaskCompletionSource _exitRequested = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>获取当前监督器使用的配置选项。</summary>
    public SupervisorOptions Options => _options;

    /// <summary>获取在收到 app.exit 控制请求时完成的退出信号任务。</summary>
    public Task ExitRequested => _exitRequested.Task;

    /// <summary>获取监督器数据根目录的绝对路径。</summary>
    public string DataRoot => _store.DataRoot;

    /// <summary>获取当前控制命名管道的名称。</summary>
    public string ControlPipeName => _controlPipeName;

    /// <summary>获取当前控制命名管道的鉴权令牌。</summary>
    public string ControlToken => _controlToken;

    /// <summary>获取监督器 JSONL 日志文件的路径。</summary>
    public string SupervisorLogPath => _store.SupervisorLogPath;

    /// <summary>获取进程指标 CSV 文件的路径。</summary>
    public string MetricsPath => _store.MetricsPath;

    /// <summary>获取当前监督器进程的操作系统进程 ID。</summary>
    public int SupervisorPid => Environment.ProcessId;

    /// <summary>获取当前生效的主题状态快照；尚未应用主题时为空。</summary>
    public ActiveState? Active => _active;

    /// <summary>获取上一次被替换的主题快照；没有上一版本时为空。</summary>
    public PreviousState? Previous => _previous;

    /// <summary>获取首次接管前捕获的外部状态基线；尚未捕获时为空。</summary>
    public Baseline? Baseline => _baseline;

    /// <summary>获取当前用户 SID 的哈希值。</summary>
    public string UserSidHash => _userSidHash;

    /// <summary>创建监督器运行时并准备状态存储与当前用户身份标识。</summary>
    /// <param name="options">监督器配置选项；其中数据根目录会被规范化为绝对路径。</param>
    public SupervisorRuntime(SupervisorOptions options)
    {
        _options = options;
        _options.DataRoot = Path.GetFullPath(_options.DataRoot);
        _store = new StateStore(_options.DataRoot);
        _userSidHash = LocalIdentity.UserSidHash();
    }

    /// <summary>获取当前活动工作进程集合的线程安全快照副本。</summary>
    public IReadOnlyList<WorkerProcess> SnapshotWorkers()
    {
        lock (_workersLock) return _workers.ToArray();
    }
}
