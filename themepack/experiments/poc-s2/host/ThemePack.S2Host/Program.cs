using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace ThemePack.S2Host;

/// <summary>
/// S2 PoC thin host: launches real mpv in its native desktop mode (--wid=0),
/// controls it over a private named-pipe IPC, and records a play/pause/resume/stop
/// scenario. This is a probe host for H3 evaluation, not yet the product worker.
/// </summary>
internal static class Program
{
    private static readonly object LogLock = new();
    private static string LogPath => Path.Combine(StateDir, "host-log.txt");
    private static string StateDir = ".";
    private static int _requestId;
    private static StreamReader? _reader;
    private static StreamWriter? _writer;

    private static int Main(string[] args)
    {
        var options = ParseArgs(args);
        StateDir = options.StateDir;
        Directory.CreateDirectory(StateDir);
        File.WriteAllText(LogPath, string.Empty, Encoding.UTF8);
        if (options.StaticAction != null)
        {
            return options.StaticAction == "set"
                ? StaticWallpaper.Set(StateDir, options.StaticImage ?? "")
                : StaticWallpaper.Restore(StateDir);
        }
        WriteState("starting", 0);
        Log($"host start pid={Environment.ProcessId} mpv={options.MpvPath} video={options.VideoPath}");
        try
        {
            if (options.WatchSeconds > 0)
            {
                RunWatch(options);
            }
            else
            {
                RunScenario(options);
            }
            return 0;
        }
        catch (Exception ex)
        {
            Log($"ERROR: {ex.GetType().Name}: {ex.Message}");
            WriteState("error", 0);
            return 1;
        }
    }

    private static void RunScenario(HostOptions options)
    {
        var pipeName = "themepack-wallpaper-" + Environment.ProcessId;
        var pipePath = @"\\.\pipe\" + pipeName;
        using var mpv = StartMpv(options, pipePath);
        ConnectIpc(pipeName);
        WaitForFirstFrame(options);
        var playingStart = RequireTimePos();
        WriteState("playing", playingStart);
        Log($"phase=playing start time-pos={playingStart:F3}");
        Thread.Sleep(options.PlayingMs);
        var playingEnd = RequireTimePos();
        Log($"phase=playing end time-pos={playingEnd:F3} delta={playingEnd - playingStart:F3}");
        SetPaused(true);
        Thread.Sleep(350);
        var pauseStart = RequireTimePos();
        WriteState("paused", pauseStart);
        Log($"phase=paused start time-pos={pauseStart:F3}");
        Thread.Sleep(options.PausedMs);
        var pauseEnd = RequireTimePos();
        Log($"phase=paused end time-pos={pauseEnd:F3} delta={pauseEnd - pauseStart:F3}");
        SetPaused(false);
        Thread.Sleep(350);
        var resumeStart = RequireTimePos();
        WriteState("resumed", resumeStart);
        Log($"phase=resumed start time-pos={resumeStart:F3}");
        Thread.Sleep(options.ResumedMs);
        var resumeEnd = RequireTimePos();
        Log($"phase=resumed end time-pos={resumeEnd:F3} delta={resumeEnd - resumeStart:F3}");
        WriteState("stopping", resumeEnd);
        SendCommandNoWait("quit");
        if (!mpv.WaitForExit(5000))
        {
            Log("mpv did not exit after IPC quit; killing");
            mpv.Kill(true);
            mpv.WaitForExit(3000);
        }
        Log($"phase=stopped mpv exit={mpv.ExitCode} alive={!mpv.HasExited}");
        WriteState("stopped", resumeEnd);
        CloseIpc();
    }

    /// <summary>
    /// Explorer-restart watch mode: keep mpv attached, detect unexpected mpv exit
    /// (Explorer restart tears down the WorkerW and the old mpv exits), relaunch it
    /// with --wid=0, reconnect IPC, and emit recovering/recovered states.
    /// </summary>
    private static void RunWatch(HostOptions options)
    {
        var deadline = DateTime.UtcNow.AddSeconds(options.WatchSeconds);
        for (var launch = 1; launch <= 5; launch++)
        {
            var pipeName = $"themepack-wallpaper-{Environment.ProcessId}-{launch}";
            using var mpv = StartMpv(options, @"\\.\pipe\" + pipeName);
            ConnectIpc(pipeName);
            WaitForFirstFrame(options);
            var timePos = RequireTimePos();
            var phase = launch == 1 ? "playing" : "recovered";
            WriteState(phase, timePos);
            Log($"phase={phase} launch={launch} pid={mpv.Id} time-pos={timePos:F3}");
            var recoveredAt = launch == 1 ? (DateTime?)null : DateTime.UtcNow;
            var fullscreenPaused = false;
            while (DateTime.UtcNow < deadline && !mpv.HasExited)
            {
                if (recoveredAt != null && (DateTime.UtcNow - recoveredAt.Value).TotalSeconds >= options.RecoveredHoldSeconds)
                {
                    break;
                }
                var fullscreen = IsFullscreenForeground(out var fgDesc);
                if (fullscreen != fullscreenPaused)
                {
                    fullscreenPaused = fullscreen;
                    try
                    {
                        SetPaused(fullscreen);
                        Log(fullscreen ? $"fullscreen.pause fg={fgDesc}" : $"fullscreen.resume fg={fgDesc}");
                        WriteState(fullscreen ? "fullscreen-paused" : phase, TryGetTimePos() ?? 0);
                    }
                    catch (Exception ex)
                    {
                        Log($"fullscreen policy error: {ex.Message}");
                    }
                }
                Thread.Sleep(150);
            }
            var holdElapsed = recoveredAt != null && (DateTime.UtcNow - recoveredAt.Value).TotalSeconds >= options.RecoveredHoldSeconds;
            if (DateTime.UtcNow >= deadline || holdElapsed)
            {
                WriteState("stopping", TryGetTimePos() ?? 0);
                SendCommandNoWait("quit");
                if (!mpv.WaitForExit(5000))
                {
                    Log("mpv did not exit after IPC quit; killing");
                    mpv.Kill(true);
                    mpv.WaitForExit(3000);
                }
                Log($"phase=stopped mpv exit={(mpv.HasExited ? mpv.ExitCode : -1)} alive={!mpv.HasExited}");
                WriteState("stopped", 0);
                CloseIpc();
                return;
            }
            Log($"mpv exited unexpectedly launch={launch} exit={mpv.ExitCode}; scheduling relaunch");
            CloseIpc();
            WriteState("recovering", 0);
            Thread.Sleep(700);
        }
        throw new InvalidOperationException("too many mpv relaunches");
    }

    /// <summary>True when the foreground window covers its whole monitor and is not a shell window.</summary>
    private static bool IsFullscreenForeground(out string description)
    {
        description = "";
        var h = GetForegroundWindow();
        if (h == IntPtr.Zero) return false;
        var cls = new StringBuilder(256);
        GetClassName(h, cls, 256);
        var title = new StringBuilder(256);
        GetWindowText(h, title, 256);
        var className = cls.ToString();
        description = $"{className}|{title}";
        string[] shell = { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "ApplicationManager_DesktopShellWindow", "MultitaskingViewFrame" };
        if (shell.Contains(className, StringComparer.OrdinalIgnoreCase)) return false;
        if (!GetWindowRect(h, out var r)) return false;
        var mon = MonitorFromWindow(h, 2);
        var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfoW(mon, ref mi)) return false;
        return r.Left <= mi.rcMonitor.Left + 1 && r.Top <= mi.rcMonitor.Top + 1
            && r.Right >= mi.rcMonitor.Right - 1 && r.Bottom >= mi.rcMonitor.Bottom - 1;
    }

    private static Process StartMpv(HostOptions options, string pipePath)
    {
        var psi = new ProcessStartInfo
        {
            FileName = options.MpvPath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = StateDir,
        };
        foreach (var a in new[]
        {
            "--wid=0", "--no-config", "--loop-file=inf", "--no-osc",
            "--no-input-default-bindings", "--no-border", "--force-window=yes",
            "--volume=0", "--mute=yes", "--title=ThemePackS2Host",
            "--geometry=1920x1080+0+0", "--input-ipc-server=" + pipePath,
            "--msg-level=all=info", options.VideoPath,
        })
        {
            psi.ArgumentList.Add(a);
        }
        var process = new Process { StartInfo = psi, EnableRaisingEvents = true };
        process.OutputDataReceived += (_, e) => { if (e.Data != null) Log("mpv-out: " + e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data != null) Log("mpv-err: " + e.Data); };
        if (!process.Start())
        {
            throw new InvalidOperationException("mpv failed to start");
        }
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        Log($"mpv started pid={process.Id}");
        return process;
    }

    private static void ConnectIpc(string pipeName)
    {
        var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        pipe.Connect(10000);
        _reader = new StreamReader(pipe, Encoding.UTF8);
        _writer = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true };
        Log("ipc connected");
    }

    private static void WaitForFirstFrame(HostOptions options)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            var t = TryGetTimePos();
            if (t.HasValue && t.Value > 0.15)
            {
                Log($"first frame observed time-pos={t.Value:F3} after {options.PlayingMs}ms plan");
                return;
            }
            Thread.Sleep(200);
        }
        throw new TimeoutException("no first frame (time-pos > 0.15) within 15s");
    }

    private static void SetPaused(bool paused)
    {
        var response = SendCommand("set_property", "pause", paused);
        Log($"ipc set_property pause={paused} -> {response}");
    }

    private static string SendCommand(params object[] command)
    {
        _requestId++;
        _writer!.WriteLine(BuildPayload(command, _requestId));
        while (true)
        {
            var line = _reader!.ReadLine() ?? throw new IOException("IPC closed");
            using var doc = JsonDocument.Parse(line);
            if (doc.RootElement.TryGetProperty("request_id", out var rid) && rid.GetInt32() == _requestId)
            {
                return line;
            }
        }
    }

    private static void SendCommandNoWait(params object[] command)
    {
        _requestId++;
        _writer!.WriteLine(BuildPayload(command, _requestId));
    }

    private static string BuildPayload(object[] command, int requestId)
    {
        return JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["command"] = command,
            ["request_id"] = requestId,
        });
    }

    private static double? TryGetTimePos()
    {
        try
        {
            var response = SendCommand("get_property", "time-pos");
            using var doc = JsonDocument.Parse(response);
            if (doc.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Number)
            {
                return data.GetDouble();
            }
        }
        catch (Exception ex)
        {
            Log($"time-pos probe failed: {ex.Message}");
        }
        return null;
    }

    private static double RequireTimePos()
    {
        return TryGetTimePos() ?? throw new InvalidOperationException("time-pos unavailable");
    }

    private static void CloseIpc()
    {
        try { _writer?.Dispose(); } catch { }
        try { _reader?.Dispose(); } catch { }
    }

    private static HostOptions ParseArgs(string[] args)
    {
        var result = new HostOptions();
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--mpv": result.MpvPath = args[++i]; break;
                case "--video": result.VideoPath = args[++i]; break;
                case "--state-dir": result.StateDir = args[++i]; break;
                case "--playing-ms": result.PlayingMs = int.Parse(args[++i]); break;
                case "--paused-ms": result.PausedMs = int.Parse(args[++i]); break;
                case "--resumed-ms": result.ResumedMs = int.Parse(args[++i]); break;
                case "--static-set": result.StaticAction = "set"; result.StaticImage = args[++i]; break;
                case "--static-restore": result.StaticAction = "restore"; break;
                case "--watch-seconds": result.WatchSeconds = int.Parse(args[++i]); break;
                case "--recovered-hold-seconds": result.RecoveredHoldSeconds = double.Parse(args[++i]); break;
            }
        }
        return result;
    }

    private static void WriteState(string phase, double timePos)
    {
        var tmp = Path.Combine(StateDir, "state.tmp");
        var dst = Path.Combine(StateDir, "state.txt");
        File.WriteAllText(tmp, $"phase={phase}\npid={Environment.ProcessId}\ntime_pos={timePos:F3}\nts={DateTimeOffset.Now:O}\n", Encoding.UTF8);
        File.Move(tmp, dst, true);
    }

    private static void Log(string message)
    {
        lock (LogLock)
        {
            File.AppendAllText(LogPath, $"{DateTimeOffset.Now:O} {message}\n", Encoding.UTF8);
        }
    }

    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfoW(IntPtr mon, ref MONITORINFO mi);
}

internal sealed class HostOptions
{
    public string MpvPath { get; set; } = @"C:\ThemePack\s2\mpv.exe";
    public string VideoPath { get; set; } = @"C:\ThemePack\s2\test-pattern.mp4";
    public string StateDir { get; set; } = @"C:\ThemePack\evidence\s2-host-01";
    public int PlayingMs { get; set; } = 6000;
    public int PausedMs { get; set; } = 6000;
    public int ResumedMs { get; set; } = 4000;
    public string? StaticAction { get; set; }
    public string? StaticImage { get; set; }
    public int WatchSeconds { get; set; }
    public double RecoveredHoldSeconds { get; set; } = 5;
}
