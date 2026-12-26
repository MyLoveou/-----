namespace ThemePack.Core;

/// <summary>错误码常量表，覆盖应用事务、worker、IPC、Profile、主题包、状态存储与控制通道等错误域。</summary>
public static class ErrorCodes
{
    /// <summary>已有应用事务或运行期操作在途，互斥门拒绝了本次请求。</summary>
    public const string ApplyBusy = "E_APPLY_BUSY";

    /// <summary>主题未处于可操作状态（无 Active、主题已停用或目标表面被用户停用）。</summary>
    public const string ApplyDisabled = "E_APPLY_DISABLED";

    /// <summary>应用事务校验失败：目标、Profile 或前置条件不满足。</summary>
    public const string ApplyValidationFailed = "E_APPLY_VALIDATION_FAILED";

    /// <summary>应用事务在准备阶段失败。</summary>
    public const string ApplyPrepareFailed = "E_APPLY_PREPARE_FAILED";

    /// <summary>应用事务在提交阶段失败。</summary>
    public const string ApplyCommitFailed = "E_APPLY_COMMIT_FAILED";

    /// <summary>应用提交后的健康检查失败。</summary>
    public const string ApplyHealthFailed = "E_APPLY_HEALTH_FAILED";

    /// <summary>请求所针对的 generation 已不是当前有效目标。</summary>
    public const string ApplyStaleGeneration = "E_APPLY_STALE_GENERATION";

    /// <summary>启动恢复时用于记录：未完成的事务或操作已按快照收敛到终态。</summary>
    public const string StateRecoveredOnStart = "E_STATE_RECOVERED_ON_START";

    /// <summary>worker 的自动重启次数已耗尽。</summary>
    public const string WorkerAutoRestartExhausted = "E_WORKER_AUTO_RESTART_EXHAUSTED";

    /// <summary>应用失败后的回滚补偿也失败。</summary>
    public const string ApplyRollbackFailed = "E_APPLY_ROLLBACK_FAILED";

    /// <summary>当前外部状态与基线不一致，且未授权覆盖。</summary>
    public const string ApplyBaselineConflict = "E_APPLY_BASELINE_CONFLICT";

    /// <summary>基线不完整或当前外部存在缺口，且未允许部分恢复。</summary>
    public const string ApplyBaselineIncomplete = "E_APPLY_BASELINE_INCOMPLETE";

    /// <summary>worker 进程启动失败。</summary>
    public const string WorkerStartFailed = "E_WORKER_START_FAILED";

    /// <summary>worker 握手（hello/welcome）超时。</summary>
    public const string WorkerHandshakeTimeout = "E_WORKER_HANDSHAKE_TIMEOUT";

    /// <summary>worker 执行 prepare 失败。</summary>
    public const string WorkerPrepareFailed = "E_WORKER_PREPARE_FAILED";

    /// <summary>worker 执行 prepare 超时。</summary>
    public const string WorkerPrepareTimeout = "E_WORKER_PREPARE_TIMEOUT";

    /// <summary>worker 执行 commit 失败。</summary>
    public const string WorkerCommitFailed = "E_WORKER_COMMIT_FAILED";

    /// <summary>worker 未在期限内呈现首帧。</summary>
    public const string WorkerFirstFrameTimeout = "E_WORKER_FIRST_FRAME_TIMEOUT";

    /// <summary>worker 进程异常退出。</summary>
    public const string WorkerCrashed = "E_WORKER_CRASHED";

    /// <summary>worker 停止超时，需要强制结束。</summary>
    public const string WorkerStopTimeout = "E_WORKER_STOP_TIMEOUT";

    /// <summary>worker 重启退避重试的预算已耗尽。</summary>
    public const string WorkerBackoffExhausted = "E_WORKER_BACKOFF_EXHAUSTED";

    /// <summary>IPC 消息格式非法或无法解析。</summary>
    public const string IpcMalformed = "E_IPC_MALFORMED";

    /// <summary>IPC 请求在期限内未收到响应。</summary>
    public const string IpcTimeout = "E_IPC_TIMEOUT";

    /// <summary>IPC 对端的身份或凭据认证失败。</summary>
    public const string IpcUnauthorized = "E_IPC_UNAUTHORIZED";

    /// <summary>IPC 使用的协议版本不受支持。</summary>
    public const string IpcProtocolUnsupported = "E_IPC_PROTOCOL_UNSUPPORTED";

    /// <summary>IPC 请求的方法不受支持。</summary>
    public const string IpcMethodUnsupported = "E_IPC_METHOD_UNSUPPORTED";

    /// <summary>IPC 消息携带了已过期的 generation。</summary>
    public const string IpcStaleGeneration = "E_IPC_STALE_GENERATION";

    /// <summary>IPC 消息来自已过期的 worker 启动实例（旧 boot）。</summary>
    public const string IpcStaleBoot = "E_IPC_STALE_BOOT";

    /// <summary>IPC 帧或负载超过允许的大小限制。</summary>
    public const string IpcPayloadTooLarge = "E_IPC_PAYLOAD_TOO_LARGE";

    /// <summary>Profile 内容无效或格式版本不受支持。</summary>
    public const string ProfileInvalid = "E_PROFILE_INVALID";

    /// <summary>引用了不存在的选项标识。</summary>
    public const string ProfileOptionUnknown = "E_PROFILE_OPTION_UNKNOWN";

    /// <summary>选项值的类型或约束不合法。</summary>
    public const string ProfileValueInvalid = "E_PROFILE_VALUE_INVALID";

    /// <summary>Profile 的期望修订号与当前值不一致（CAS 冲突）。</summary>
    public const string ProfileRevisionConflict = "E_PROFILE_REVISION_CONFLICT";

    /// <summary>Profile 变更的增量应用（applyDelta）失败。</summary>
    public const string ProfileDeltaFailed = "E_PROFILE_DELTA_FAILED";

    /// <summary>Profile 变更触发的单表面重建失败。</summary>
    public const string ProfileRebuildFailed = "E_PROFILE_REBUILD_FAILED";

    /// <summary>主题包完整性校验失败。</summary>
    public const string PackIntegrityFailed = "E_PACK_INTEGRITY_FAILED";

    /// <summary>找不到目标主题包。</summary>
    public const string PackNotFound = "E_PACK_NOT_FOUND";

    /// <summary>状态文件损坏、缺失或不可读。</summary>
    public const string StateCorrupt = "E_STATE_CORRUPT";

    /// <summary>需要基线但基线缺失。</summary>
    public const string StateBaselineMissing = "E_STATE_BASELINE_MISSING";

    /// <summary>状态文件写入失败。</summary>
    public const string StateWriteFailed = "E_STATE_WRITE_FAILED";

    /// <summary>控制请求未通过令牌认证。</summary>
    public const string ControlUnauthorized = "E_CONTROL_UNAUTHORIZED";

    /// <summary>未归类的内部错误，也是错误对象的默认错误码。</summary>
    public const string Internal = "E_INTERNAL";
}
