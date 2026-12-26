using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>监督器运行时的生命周期管理：启动、状态装载、控制端点初始化、停止与资源释放。</summary>
public sealed partial class SupervisorRuntime
{
    /// <summary>启动监督器：恢复未完成事务、加载持久化状态、开启控制管道并拉起或监控工作进程。</summary>
    /// <param name="ct">启动过程中的取消令牌。</param>
    public async Task StartAsync(CancellationToken ct = default)
    {
        if (_started) throw new InvalidOperationException("already started");
        _store.EnsureInitialExternalState();
        EnsurePacks();
        // 崩溃/重启加固：在加载状态之前先恢复未完成的事务与实时变更。
        await RecoverUnfinishedAsync();
        LoadPersistedState();
        InitializeControlEndpoint();
        _store.Log.Write("supervisor.started", new
        {
            pid = SupervisorPid,
            version = _options.SupervisorVersion,
            dataRoot = _store.DataRoot,
            hasActive = _active != null,
            activeGeneration = _active?.Generation,
            hasPrevious = _previous != null,
            baselineCaptured = _baseline != null,
        });
        _started = true;
        // 加固：在正常或崩溃重启后根据持久化的 Active/Profile 重建活动工作进程。
        await RestoreLiveWorkersOnStartAsync(ct);
        StartMonitorLoop();
    }

    /// <summary>从持久化存储加载当前、上一版本与基线状态，并清除停止标记。</summary>
    private void LoadPersistedState()
    {
        _active = _store.LoadActive();
        _previous = _store.LoadPrevious();
        _baseline = _store.LoadBaseline();
        _stopping = false;
    }

    /// <summary>生成控制管道名称与令牌并写入文件，按配置决定是否启动控制服务端。</summary>
    private void InitializeControlEndpoint()
    {
        _controlPipeName = _options.ControlPipeName ?? Ids.NewPipeName("control");
        _controlToken = Ids.NewControlToken();
        AtomicFile.WriteAllText(_store.ControlPipePath, _controlPipeName + "\n");
        AtomicFile.WriteAllText(_store.ControlTokenPath, _controlToken + "\n");
        if (!_options.StartControlServer) return;
        _control = new ControlServer(_controlPipeName, _controlToken, HandleControlRequestAsync, (evt, data) => _store.Log.Write(evt, data));
        _control.Start();
    }

    /// <summary>在已有启用中的活动主题时重建活动工作进程；失败则记录日志并把活动状态标记为安全模式。</summary>
    /// <param name="ct">启动工作进程的取消令牌。</param>
    private async Task RestoreLiveWorkersOnStartAsync(CancellationToken ct)
    {
        if (_active is not { Enabled: true }) return;
        try
        {
            await StartLiveWorkersAsync(ct);
        }
        catch (Exception ex)
        {
            _store.Log.Write("workers.restore.failed", new { error = ex.Message });
            if (_active != null) { _active.SafeMode = true; _store.SaveActive(_active); }
        }
    }

    /// <summary>启动后台工作进程崩溃监控循环。</summary>
    private void StartMonitorLoop()
    {
        _monitorCts = new CancellationTokenSource();
        _monitorTask = Task.Run(() => MonitorLoopAsync(_monitorCts.Token), CancellationToken.None);
    }

    /// <summary>停止监督器：停止监控循环与控制服务端，停止并释放所有活动工作进程。</summary>
    public async Task StopAsync()
    {
        _stopping = true;
        _started = false;
        await StopMonitorAsync();
        await StopControlAsync();
        await StopAndClearWorkersAsync();
    }

    /// <summary>取消并等待监控循环结束，然后释放其取消源与任务引用。</summary>
    private async Task StopMonitorAsync()
    {
        if (_monitorCts == null) return;
        try { _monitorCts.Cancel(); } catch { }
        if (_monitorTask != null)
        {
            try { await _monitorTask.WaitAsync(TimeSpan.FromSeconds(3)); } catch { }
        }
        _monitorCts.Dispose();
        _monitorCts = null;
        _monitorTask = null;
    }

    /// <summary>释放控制服务端并清空其引用。</summary>
    private async Task StopControlAsync()
    {
        if (_control == null) return;
        await _control.DisposeAsync();
        _control = null;
    }

    /// <summary>逐个停止并释放所有活动工作进程，然后清空工作进程列表与重启抑制集合。</summary>
    private async Task StopAndClearWorkersAsync()
    {
        var workers = SnapshotWorkers();
        foreach (var w in workers) { try { await w.StopAsync(); } catch { } }
        foreach (var w in workers) { try { await w.DisposeAsync(); } catch { } }
        lock (_workersLock)
        {
            _workers.Clear();
            _restartSuppressed.Clear();
        }
    }

    /// <summary>释放监督器资源：尽力停止运行中的服务并释放写操作闸门。</summary>
    public async ValueTask DisposeAsync()
    {
        try { await StopAsync(); } catch { }
        _gate.Dispose();
    }
}
