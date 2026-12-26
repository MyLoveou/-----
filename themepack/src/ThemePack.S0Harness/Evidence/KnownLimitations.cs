namespace ThemePack.S0Harness;

/// <summary>报告中的已知限制文案，按 host 或 Hyper-V guest 上下文区分，内容与既有 evidence 保持一致。</summary>
public static class KnownLimitations
{
    /// <summary>返回对应运行上下文的已知限制条目，顺序与既有报告一致。</summary>
    public static string[] For(bool isVm) => isVm ? ForVm() : ForHost();

    /// <summary>Hyper-V guest 运行（非 G1）的已知限制条目。</summary>
    private static string[] ForVm() => new[]
    {
        "Ran inside Hyper-V guest THEMEPACKLAB (Windows 11 Pro 26H2, build 26300.9457) via PowerShell Direct in a temp data root. This is guest S0 evidence only; it is NOT full M0/G1 evidence and the VM has no real GPU/physical-device performance meaning.",
        "S0Harness hosts SupervisorRuntime in-process; a standalone Supervisor host + app.exit control exist and are smoke-tested; fake workers are separate processes over real named pipes. Job Object + startup recovery are implemented and xUnit-tested, not all exercised by this harness run.",
        "Job Object KILL_ON_JOB_CLOSE is implemented (per-worker Job, tested) and startup recovery + worker auto-restart/backoff exist; full recover fallback to Previous/degrade, health-watchdog and explicit DACL/peer validation are still not complete.",
        "Only the S0 fake catalog and two fake surfaces (wallpaper/widgets) exist; no real theme compiler, mpv/WPF/TSF/CPU provider.",
        "Worker auto-restart (3 attempts, fixed backoff, SafeMode on exhaustion) is implemented; full recover fallback to Previous/degrade, preview/layout-edit and disk-write-fault safe-mode recovery are not complete.",
        "Metrics are Process-level CPU/WorkingSet/PrivateBytes/Handles/Threads; PSS and Job accounting are S4/M1 work, not measured here.",
        "VM has no real GPU; no performance/security/license conclusion; not a release artifact.",
    };

    /// <summary>主机本地沙盒运行（非 VM、非 G1）的已知限制条目。</summary>
    private static string[] ForHost() => new[]
    {
        "Ran on the host in a temp data root, not in the Hyper-V Windows 11 26H2 VM; not M0/G1 evidence.",
        "S0Harness hosts SupervisorRuntime in-process; a standalone Supervisor host + app.exit control exist and are smoke-tested, but no supervisor crash-recovery daemon/Job Object yet; fake workers are separate processes over real named pipes.",
        "Job Object KILL_ON_JOB_CLOSE is implemented (per-worker Job, tested) and startup recovery + worker auto-restart/backoff exist; full recover fallback to Previous/degrade, health-watchdog and explicit DACL/peer validation are still not complete.",
        "Only the S0 fake catalog and two fake surfaces (wallpaper/widgets) exist; no real theme compiler, mpv/WPF/TSF/CPU provider.",
        "Worker auto-restart (3 attempts, fixed backoff, SafeMode on exhaustion) is implemented; full recover fallback to Previous/degrade, preview/layout-edit and disk-write-fault safe-mode recovery are not complete.",
        "Metrics are Process-level CPU/WorkingSet/PrivateBytes/Handles/Threads; PSS and Job accounting are S4/M1 work, not measured here.",
        "No VM evidence, no performance/security/license conclusion; not a release artifact.",
    };
}
