using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>S0 状态存储：集中定义数据根目录布局，并负责状态、事务日志、外部快照、基线与解析配置的持久化。</summary>
public sealed partial class StateStore
{
    /// <summary>数据根目录的绝对路径。</summary>
    public string DataRoot { get; }

    /// <summary>状态目录：active、previous、baseline、preferences 以及控制令牌/管道记录文件所在目录。</summary>
    public string StateDir => Path.Combine(DataRoot, "state");

    /// <summary>伪外部外观状态文件目录，存放 wallpaper.json、widgets.json 等。</summary>
    public string ExternalDir => Path.Combine(DataRoot, "external");

    /// <summary>主题 Profile 配置目录。</summary>
    public string ProfilesDir => Path.Combine(DataRoot, "profiles");

    /// <summary>事务 journal 与 pre 日志目录。</summary>
    public string TransactionsDir => Path.Combine(DataRoot, "transactions");

    /// <summary>实时变更操作的 journal 与 pre 日志目录。</summary>
    public string OpsDir => Path.Combine(StateDir, "ops");

    /// <summary>外部快照文件目录。</summary>
    public string SnapshotsDir => Path.Combine(StateDir, "snapshots");

    /// <summary>Supervisor 与 Worker 日志目录。</summary>
    public string LogsDir => Path.Combine(DataRoot, "logs");

    /// <summary>主题包目录。</summary>
    public string PacksDir => Path.Combine(DataRoot, "packs");

    /// <summary>解析后配置的按摘要分片存储目录。</summary>
    public string ResolvedDir => Path.Combine(DataRoot, "resolved");

    /// <summary>当前生效状态的持久化文件路径。</summary>
    public string ActivePath => Path.Combine(StateDir, "active.1.json");

    /// <summary>上一生效状态的持久化文件路径，用于 A↔B 往返回滚。</summary>
    public string PreviousPath => Path.Combine(StateDir, "previous.1.json");

    /// <summary>首次外部写入前捕获的基线文件路径。</summary>
    public string BaselinePath => Path.Combine(StateDir, "baseline.json");

    /// <summary>用户偏好文件路径。</summary>
    public string PreferencesPath => Path.Combine(StateDir, "preferences.json");

    /// <summary>控制管道 token 文件路径，token 仅写入该文件而不进入日志。</summary>
    public string ControlTokenPath => Path.Combine(StateDir, "control.token");

    /// <summary>记录当前控制管道名称的文件路径，供外部进程发现控制面。</summary>
    public string ControlPipePath => Path.Combine(StateDir, "control.pipe");

    /// <summary>Supervisor 事件日志文件路径。</summary>
    public string SupervisorLogPath => Path.Combine(LogsDir, "supervisor.log");

    /// <summary>进程指标 CSV 文件路径。</summary>
    public string MetricsPath => Path.Combine(LogsDir, "metrics.csv");

    /// <summary>各 Worker 日志所在目录。</summary>
    public string WorkerLogDir => Path.Combine(LogsDir, "workers");

    /// <summary>Supervisor 的 JSONL 事件日志器。</summary>
    public JsonlLog Log { get; }

    /// <summary>创建状态存储：规范化并创建数据根目录及其全部子目录，最后创建 Supervisor 日志器。</summary>
    /// <param name="dataRoot">数据根目录路径；相对路径会被转换为绝对路径。</param>
    public StateStore(string dataRoot)
    {
        DataRoot = Path.GetFullPath(dataRoot);
        Directory.CreateDirectory(DataRoot);
        EnsureDirectories();
        Log = new JsonlLog(SupervisorLogPath);
    }

    /// <summary>确保状态存储所需的全部目录存在。</summary>
    private void EnsureDirectories()
    {
        foreach (var d in new[] { StateDir, ExternalDir, ProfilesDir, TransactionsDir, OpsDir, SnapshotsDir, LogsDir, PacksDir, ResolvedDir, WorkerLogDir })
            Directory.CreateDirectory(d);
    }
}
