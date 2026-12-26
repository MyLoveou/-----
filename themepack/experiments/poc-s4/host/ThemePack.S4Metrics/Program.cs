using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;

namespace ThemePack.S4Metrics;

/// <summary>
/// S4 measurement harness (PoC): per-process PSS estimate via QueryWorkingSetEx,
/// private working set, private commit (PrivateUsage), WS/handles/threads, child PIDs
/// via Toolhelp, Job cumulative CPU via JOBOBJECT_BASIC_ACCOUNTING_INFORMATION.
/// Modes: snapshot, echo (N echo workers over named pipes), spawn (launch a process
/// tree under a Job and sample it), echo-worker (internal).
/// </summary>
internal static class Program
{
    private static readonly int PageSize = 4096;
    private static readonly string CsvHeader =
        "sample,label,role,pid,ppid,name,cpuMs,userMs,kernelMs,wsBytes,privateWsBytes,sharedWsBytes,pssBytes,privateCommitBytes,handles,threads,queryOk,privatePages,sharedPages";
    private static readonly string SummaryHeader =
        "scenario,label,workers,rounds,wallMs,jobUserMs,jobKernelMs,jobTotalCpuMs,activeProcesses,totalProcesses,terminatedProcesses,sumPssBytes,sumPrivateWsBytes,sumSharedWsBytes,sumWsBytes,sumPrivateCommitBytes,sumHandles,sumThreads,childPids,notes";
    private static string _logPath = "";

    private static int Main(string[] args)
    {
        if (args.Contains("--echo-worker"))
        {
            return EchoWorker(args);
        }
        var o = Options.Parse(args);
        Directory.CreateDirectory(o.OutDir);
        _logPath = Path.Combine(o.OutDir, "s4-log.txt");
        try
        {
            return o.Mode switch
            {
                "snapshot" => Snapshot(o),
                "echo" => Echo(o),
                "spawn" => Spawn(o),
                _ => Usage(),
            };
        }
        catch (Exception ex)
        {
            Log($"ERROR {ex.GetType().Name}: {ex.Message}");
            return 1;
        }
    }

    private static int Usage()
    {
        Console.Error.WriteLine("usage: snapshot --out DIR --label L [--samples N] [--interval-ms MS] | echo --out DIR --workers N --rounds N | spawn --out DIR --name NAME --exe PATH [--arg VALUE]... --duration-ms MS [--interval-ms MS]");
        return 2;
    }

    private static int Snapshot(Options o)
    {
        var rows = new List<ProcRow>();
        var summaries = new List<Dictionary<string, object?>>();
        for (var i = 1; i <= o.Samples; i++)
        {
            var sampleRows = new List<ProcRow>();
            foreach (var p in Process.GetProcesses())
            {
                if (p.Id == Environment.ProcessId || p.Id == 0 || p.Id == 4) continue;
                var r = SampleProcess(p.Id, "process", i, "idle");
                if (r != null) sampleRows.Add(r);
            }
            rows.AddRange(sampleRows);
            var s = Aggregate(sampleRows);
            s["sample"] = i;
            summaries.Add(s);
            Log($"snapshot label={o.Label} sample={i} rows={sampleRows.Count} {AggLine(s)}");
            if (i < o.Samples) Thread.Sleep(o.IntervalMs);
        }
        WriteRows(Path.Combine(o.OutDir, $"snapshot-{o.Label}.csv"), rows);
        WriteSnapshotSummary(Path.Combine(o.OutDir, $"snapshot-{o.Label}-summary.txt"), o.Label, summaries);
        return 0;
    }

    private static int Echo(Options o)
    {
        var job = Job.Create();
        var workers = new List<Process>();
        var clients = new List<Client>();
        var pipeNames = new List<string>();
        var allRows = new List<ProcRow>();
        var summaryRows = new List<Dictionary<string, object?>>();
        try
        {
            for (var i = 0; i < o.Workers; i++)
            {
                var pipe = $"themepack-s4-echo-{Environment.ProcessId}-{i}-{Guid.NewGuid():N}";
                pipeNames.Add(pipe);
                var psi = new ProcessStartInfo
                {
                    FileName = Environment.ProcessPath!, UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardError = true, RedirectStandardOutput = true,
                };
                psi.ArgumentList.Add("--echo-worker");
                psi.ArgumentList.Add("--pipe");
                psi.ArgumentList.Add(pipe);
                var p = Process.Start(psi)!;
                workers.Add(p);
                var assigned = job.TryAssign(p, out var err);
                Log($"echo worker[{i}] pid={p.Id} assigned={assigned} err={err}");
                var c = new Client(pipe);
                c.Connect();
                clients.Add(c);
            }
            Thread.Sleep(1000);
            var idle = SamplePids(workers.Select(w => w.Id).ToList(), "echo-worker", 1, "echo-idle");
            allRows.AddRange(idle);
            var idleAgg = Aggregate(idle);
            Log($"echo idle workers={o.Workers} {AggLine(idleAgg)}");
            var sw = Stopwatch.StartNew();
            var ok = 0; var fail = 0;
            for (var round = 0; round < o.Rounds; round++)
            {
                for (var i = 0; i < clients.Count; i++)
                {
                    var response = clients[i].RoundTrip($"ping-{round}-{i}");
                    if (response == $"echo:ping-{round}-{i}") ok++; else fail++;
                }
            }
            sw.Stop();
            var post = SamplePids(workers.Select(w => w.Id).ToList(), "echo-worker", 2, "echo-post");
            allRows.AddRange(post);
            var postAgg = Aggregate(post);
            foreach (var c in clients) c.Send("quit");
            Thread.Sleep(400);
            foreach (var w in workers) { if (!w.HasExited) w.WaitForExit(2000); }
            var jobAfter = job.Query();
            var s = postAgg;
            s["scenario"] = "echo"; s["label"] = o.Label; s["workers"] = o.Workers; s["rounds"] = o.Rounds;
            s["wallMs"] = Math.Round(sw.Elapsed.TotalMilliseconds, 1);
            s["jobUserMs"] = jobAfter.UserMs; s["jobKernelMs"] = jobAfter.KernelMs; s["jobTotalCpuMs"] = jobAfter.UserMs + jobAfter.KernelMs;
            s["activeProcesses"] = jobAfter.ActiveProcesses; s["totalProcesses"] = jobAfter.TotalProcesses; s["terminatedProcesses"] = jobAfter.TotalTerminatedProcesses;
            s["childPids"] = string.Join(";", workers.Select(w => w.Id));
            s["notes"] = $"ipcOk={ok};ipcFail={fail};idlePss={idleAgg["sumPssBytes"]};idleCommit={idleAgg["sumPrivateCommitBytes"]};idleWs={idleAgg["sumWsBytes"]}";
            summaryRows.Add(s);
            Log($"echo summary workers={o.Workers} rounds={o.Rounds} ok={ok} fail={fail} wallMs={sw.Elapsed.TotalMilliseconds:F1} {AggLine(s)} jobCpuMs={jobAfter.UserMs + jobAfter.KernelMs:F2}");
            WriteRows(Path.Combine(o.OutDir, $"echo-{o.Workers}-{o.Label}.csv"), allRows);
            AppendSummary(Path.Combine(o.OutDir, "summary.csv"), summaryRows);
            return ok == o.Rounds * o.Workers && fail == 0 ? 0 : 3;
        }
        finally
        {
            foreach (var c in clients) c.Dispose();
            job.Dispose();
        }
    }

    private static int Spawn(Options o)
    {
        if (string.IsNullOrWhiteSpace(o.Exe)) throw new InvalidOperationException("--exe required");
        var job = Job.Create();
        var allRows = new List<ProcRow>();
        var psi = new ProcessStartInfo
        {
            FileName = o.Exe, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
        };
        foreach (var a in o.ExtraArgs) psi.ArgumentList.Add(a);
        var p = Process.Start(psi)!;
        var assigned = job.TryAssign(p, out var perr);
        var stdoutPath = Path.Combine(o.OutDir, $"spawn-{o.Name}-stdout.txt");
        var stderrPath = Path.Combine(o.OutDir, $"spawn-{o.Name}-stderr.txt");
        p.OutputDataReceived += (_, e) => { if (e.Data != null) File.AppendAllText(stdoutPath, e.Data + "\n"); };
        p.ErrorDataReceived += (_, e) => { if (e.Data != null) File.AppendAllText(stderrPath, e.Data + "\n"); };
        p.BeginOutputReadLine(); p.BeginErrorReadLine();
        Log($"spawn name={o.Name} pid={p.Id} assigned={assigned} err={perr}");
        var sw = Stopwatch.StartNew();
        var sampleNo = 0;
        var childSet = new HashSet<int>();
        while (sw.ElapsedMilliseconds < o.DurationMs)
        {
            sampleNo++;
            var tree = ChildrenOf(p.Id);
            childSet.UnionWith(tree);
            var ids = new List<int> { p.Id };
            ids.AddRange(tree);
            var rows = SamplePids(ids, o.Name, sampleNo, "spawn");
            allRows.AddRange(rows);
            Log($"spawn name={o.Name} sample={sampleNo} pids={string.Join(";", ids)} {AggLine(Aggregate(rows))}");
            Thread.Sleep(o.IntervalMs);
            if (p.HasExited) break;
        }
        var jobBefore = job.Query();
        Log($"spawn name={o.Name} job-before-kill userMs={jobBefore.UserMs:F2} kernelMs={jobBefore.KernelMs:F2} active={jobBefore.ActiveProcesses} total={jobBefore.TotalProcesses} terminated={jobBefore.TotalTerminatedProcesses}");
        job.Terminate(1);
        Thread.Sleep(800);
        var jobAfter = job.Query();
        var agg = Aggregate(allRows.Where(r => r.Sample == sampleNo).ToList());
        agg["scenario"] = "spawn"; agg["label"] = o.Name; agg["workers"] = 1; agg["rounds"] = 0;
        agg["wallMs"] = Math.Round(sw.Elapsed.TotalMilliseconds, 1);
        agg["jobUserMs"] = jobAfter.UserMs; agg["jobKernelMs"] = jobAfter.KernelMs; agg["jobTotalCpuMs"] = jobAfter.UserMs + jobAfter.KernelMs;
        agg["activeProcesses"] = jobAfter.ActiveProcesses; agg["totalProcesses"] = jobAfter.TotalProcesses; agg["terminatedProcesses"] = jobAfter.TotalTerminatedProcesses;
        agg["childPids"] = string.Join(";", childSet.OrderBy(x => x));
        agg["notes"] = $"exe={o.Exe};jobBeforeKillActive={jobBefore.ActiveProcesses};jobBeforeKillCpuMs={jobBefore.UserMs + jobBefore.KernelMs:F2};samples={sampleNo}";
        var summaryRows = new List<Dictionary<string, object?>> { agg };
        WriteRows(Path.Combine(o.OutDir, $"spawn-{o.Name}.csv"), allRows);
        AppendSummary(Path.Combine(o.OutDir, "summary.csv"), summaryRows);
        Log($"spawn summary name={o.Name} {AggLine(agg)} jobCpuMs={jobAfter.UserMs + jobAfter.KernelMs:F2}");
        job.Dispose();
        return 0;
    }

    private static List<ProcRow> SamplePids(List<int> pids, string role, int sample, string label)
    {
        var rows = new List<ProcRow>();
        foreach (var pid in pids.Distinct())
        {
            var r = SampleProcess(pid, role, sample, label);
            if (r != null) rows.Add(r);
        }
        return rows;
    }

    private static ProcRow? SampleProcess(int pid, string role, int sample, string label)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            var h = OpenProcess(0x0410, false, pid); // QUERY_INFORMATION | VM_READ
            if (h == IntPtr.Zero) return null;
            try
            {
                if (!GetProcessMemoryInfo(h, out var pmc, (uint)Marshal.SizeOf<PROCESS_MEMORY_COUNTERS_EX>())) return null;
                var wsBytes = pmc.WorkingSetSize.ToUInt64();
                var ws = WorkingSet(pid, h, wsBytes, out var privatePages, out var sharedPages, out var queryOk);
                var privateWs = queryOk ? (ulong)privatePages * (ulong)PageSize : 0;
                var sharedWs = queryOk ? (ulong)sharedPages * (ulong)PageSize : 0;
                return new ProcRow
                {
                    Sample = sample, Label = label, Role = role, Pid = pid, Ppid = ParentOf(pid), Name = p.ProcessName,
                    CpuMs = Math.Round(p.TotalProcessorTime.TotalMilliseconds, 2),
                    UserMs = Math.Round(p.UserProcessorTime.TotalMilliseconds, 2),
                    KernelMs = Math.Round(p.PrivilegedProcessorTime.TotalMilliseconds, 2),
                    WsBytes = wsBytes, PrivateWsBytes = privateWs, SharedWsBytes = sharedWs, PssBytes = ws,
                    PrivateCommitBytes = pmc.PrivateUsage.ToUInt64(), Handles = p.HandleCount, Threads = p.Threads.Count,
                    QueryOk = queryOk, PrivatePages = privatePages, SharedPages = sharedPages,
                };
            }
            finally { CloseHandle(h); }
        }
        catch { return null; }
    }

    private static ulong WorkingSet(int pid, IntPtr h, ulong workingSetBytes, out int privatePages, out int sharedPages, out bool queryOk)
    {
        privatePages = 0; sharedPages = 0; queryOk = false;
        // QueryWorkingSet enumerates the working-set page addresses; QueryWorkingSetEx then
        // requires those VirtualAddress values as input (it is not an enumerator itself).
        // QueryWorkingSet does not report the required size for a NULL buffer on this OS
        // (ERROR_BAD_LENGTH=24), so size from GetProcessMemoryInfo's WorkingSetSize + slack.
        var count = (int)(workingSetBytes / (ulong)PageSize) + 128;
        if (count <= 0) return 0;
        var needed = count * IntPtr.Size;
        var addrBuf = Marshal.AllocHGlobal(needed);
        var exBuf = IntPtr.Zero;
        try
        {
            if (!QueryWorkingSet(h, addrBuf, (uint)needed)) return 0;
            exBuf = Marshal.AllocHGlobal(count * 16);
            for (var i = 0; i < count; i++)
            {
                var addr = Marshal.ReadIntPtr(addrBuf, i * IntPtr.Size);
                Marshal.WriteIntPtr(exBuf, i * 16, addr);
                Marshal.WriteInt64(exBuf, i * 16 + 8, 0);
            }
            if (!QueryWorkingSetEx(h, exBuf, (uint)(count * 16))) return 0;
            queryOk = true;
            ulong pss = 0;
            for (var i = 0; i < count; i++)
            {
                var flags = Marshal.ReadInt64(exBuf, i * 16 + 8);
                if ((flags & 1) == 0) continue;
                var share = (int)((flags >> 1) & 7);
                if (share <= 1) { privatePages++; pss += (ulong)PageSize; }
                else { sharedPages++; pss += (ulong)(PageSize / share); }
            }
            return pss;
        }
        finally { Marshal.FreeHGlobal(addrBuf); if (exBuf != IntPtr.Zero) Marshal.FreeHGlobal(exBuf); }
    }

    private static Dictionary<string, object?> Aggregate(List<ProcRow> rows)
    {
        return new Dictionary<string, object?>
        {
            ["sumPssBytes"] = rows.Sum(r => (long)r.PssBytes),
            ["sumPrivateWsBytes"] = rows.Sum(r => (long)r.PrivateWsBytes),
            ["sumSharedWsBytes"] = rows.Sum(r => (long)r.SharedWsBytes),
            ["sumWsBytes"] = rows.Sum(r => (long)r.WsBytes),
            ["sumPrivateCommitBytes"] = rows.Sum(r => (long)r.PrivateCommitBytes),
            ["sumHandles"] = rows.Sum(r => (long)r.Handles),
            ["sumThreads"] = rows.Sum(r => (long)r.Threads),
            ["queryOkCount"] = rows.Count(r => r.QueryOk),
            ["rowCount"] = rows.Count,
        };
    }

    private static string AggLine(Dictionary<string, object?> s)
    {
        return $"rows={s.GetValueOrDefault("rowCount")} queryOk={s.GetValueOrDefault("queryOkCount")} pss={s["sumPssBytes"]} privateWs={s["sumPrivateWsBytes"]} sharedWs={s["sumSharedWsBytes"]} ws={s["sumWsBytes"]} commit={s["sumPrivateCommitBytes"]} handles={s["sumHandles"]} threads={s["sumThreads"]}";
    }

    private static void WriteRows(string path, List<ProcRow> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine(CsvHeader);
        foreach (var r in rows)
        {
            sb.AppendLine(string.Join(",",
                r.Sample, r.Label, r.Role, r.Pid, r.Ppid, r.Name,
                r.CpuMs.ToString("0.###", CultureInfo.InvariantCulture), r.UserMs.ToString("0.###", CultureInfo.InvariantCulture), r.KernelMs.ToString("0.###", CultureInfo.InvariantCulture),
                r.WsBytes, r.PrivateWsBytes, r.SharedWsBytes, r.PssBytes, r.PrivateCommitBytes, r.Handles, r.Threads,
                r.QueryOk ? 1 : 0, r.PrivatePages, r.SharedPages));
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
    }

    private static void AppendSummary(string path, List<Dictionary<string, object?>> rows)
    {
        var newFile = !File.Exists(path);
        var sb = new StringBuilder();
        if (newFile) sb.AppendLine(SummaryHeader);
        string[] cols = SummaryHeader.Split(',');
        foreach (var s in rows)
        {
            sb.AppendLine(string.Join(",", cols.Select(c => s.TryGetValue(c, out var v) ? Csv(Convert.ToString(v, CultureInfo.InvariantCulture) ?? "") : "")));
        }
        File.AppendAllText(path, sb.ToString(), new UTF8Encoding(false));
    }

    private static void WriteSnapshotSummary(string path, string label, List<Dictionary<string, object?>> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"snapshot label={label} samples={rows.Count}");
        foreach (var s in rows) sb.AppendLine($"sample={s["sample"]} rows={s["rowCount"]} queryOk={s["queryOkCount"]} pss={s["sumPssBytes"]} privateWs={s["sumPrivateWsBytes"]} sharedWs={s["sumSharedWsBytes"]} ws={s["sumWsBytes"]} commit={s["sumPrivateCommitBytes"]} handles={s["sumHandles"]} threads={s["sumThreads"]}");
        if (rows.Count > 1)
        {
            foreach (var k in new[] { "sumPssBytes", "sumPrivateWsBytes", "sumSharedWsBytes", "sumWsBytes", "sumPrivateCommitBytes", "rowCount" })
            {
                var vals = rows.Select(r => Convert.ToInt64(r[k])).ToList();
                sb.AppendLine($"{k}: min={vals.Min()} max={vals.Max()} spread={(vals.Max() - vals.Min())} mean={vals.Average():F1}");
            }
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
    }

    private static string Csv(string v) => v.Contains(',') || v.Contains('"') ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;

    private static int EchoWorker(string[] args)
    {
        var pipe = "";
        for (var i = 0; i < args.Length; i++) if (args[i] == "--pipe") pipe = args[++i];
        try
        {
            using var server = new NamedPipeServerStream(pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.None);
            server.WaitForConnection();
            using var reader = new StreamReader(server, new UTF8Encoding(false));
            using var writer = new StreamWriter(server, new UTF8Encoding(false)) { AutoFlush = true };
            while (true)
            {
                var line = reader.ReadLine();
                if (line == null || line == "quit") break;
                writer.WriteLine("echo:" + line);
            }
            return 0;
        }
        catch { return 1; }
    }

    private static void Log(string message)
    {
        try { File.AppendAllText(_logPath, $"{DateTimeOffset.Now:O} {message}\n", Encoding.UTF8); } catch { }
    }

    private static List<int> ChildrenOf(int root)
    {
        var map = ParentMap();
        var result = new List<int>();
        var queue = new Queue<int>(); queue.Enqueue(root);
        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            foreach (var kv in map.Where(kv => kv.Value == cur && kv.Key != cur))
            {
                if (result.Contains(kv.Key)) continue;
                result.Add(kv.Key); queue.Enqueue(kv.Key);
            }
        }
        return result;
    }

    private static int ParentOf(int pid)
    {
        var p = ParentMap();
        return p.TryGetValue(pid, out var pp) ? pp : 0;
    }

    private static Dictionary<int, int> ParentMap()
    {
        var map = new Dictionary<int, int>();
        var snap = CreateToolhelp32Snapshot(0x2, 0);
        if (snap == IntPtr.Zero || snap == new IntPtr(-1)) return map;
        try
        {
            var e = new PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32>() };
            if (Process32First(snap, ref e))
            {
                do { map[(int)e.th32ProcessID] = (int)e.th32ParentProcessID; } while (Process32Next(snap, ref e));
            }
        }
        finally { CloseHandle(snap); }
        return map;
    }

    private sealed class Client : IDisposable
    {
        private readonly string _pipe;
        private NamedPipeClientStream? _client;
        private StreamReader? _reader;
        private StreamWriter? _writer;
        public Client(string pipe) { _pipe = pipe; }
        public void Connect()
        {
            var deadline = DateTime.UtcNow.AddSeconds(10);
            while (true)
            {
                try
                {
                    _client = new NamedPipeClientStream(".", _pipe, PipeDirection.InOut, PipeOptions.None);
                    _client.Connect(1000);
                    _reader = new StreamReader(_client, new UTF8Encoding(false));
                    _writer = new StreamWriter(_client, new UTF8Encoding(false)) { AutoFlush = true };
                    return;
                }
                catch
                {
                    _client?.Dispose(); _client = null;
                    if (DateTime.UtcNow >= deadline) throw;
                }
            }
        }
        public string RoundTrip(string message)
        {
            _writer!.WriteLine(message);
            return _reader!.ReadLine() ?? "";
        }
        public void Send(string message) { try { _writer?.WriteLine(message); } catch { } }
        public void Dispose() { try { _client?.Dispose(); } catch { } }
    }

    private sealed class Job : IDisposable
    {
        private IntPtr _h;
        private Job(IntPtr h) { _h = h; }
        public static Job Create()
        {
            var h = CreateJobObject(IntPtr.Zero, null);
            if (h == IntPtr.Zero) throw new InvalidOperationException("CreateJobObject failed");
            var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
            info.BasicLimitInformation.LimitFlags = 0x2000;
            var size = Marshal.SizeOf<JOBOBJECT_EXTENDED_LIMIT_INFORMATION>();
            var ptr = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(info, ptr, false);
                if (!SetInformationJobObject(h, 9, ptr, (uint)size)) throw new InvalidOperationException("SetInformationJobObject failed");
            }
            finally { Marshal.FreeHGlobal(ptr); }
            return new Job(h);
        }
        public bool TryAssign(Process p, out int err)
        {
            err = 0;
            if (AssignProcessToJobObject(_h, p.Handle)) return true;
            err = Marshal.GetLastWin32Error();
            return false;
        }
        public JobAccount Query()
        {
            var info = new JOBOBJECT_BASIC_ACCOUNTING_INFORMATION();
            var size = (uint)Marshal.SizeOf<JOBOBJECT_BASIC_ACCOUNTING_INFORMATION>();
            var ptr = Marshal.AllocHGlobal((int)size);
            try
            {
                if (!QueryInformationJobObject(_h, 1, ptr, size, out _)) return new JobAccount();
                info = Marshal.PtrToStructure<JOBOBJECT_BASIC_ACCOUNTING_INFORMATION>(ptr);
                return new JobAccount
                {
                    UserMs = info.TotalUserTime / 10000.0, KernelMs = info.TotalKernelTime / 10000.0,
                    ActiveProcesses = info.ActiveProcesses, TotalProcesses = info.TotalProcesses, TotalTerminatedProcesses = info.TotalTerminatedProcesses,
                };
            }
            finally { Marshal.FreeHGlobal(ptr); }
        }
        public void Terminate(uint code) { TerminateJobObject(_h, code); }
        public void Dispose() { if (_h != IntPtr.Zero) { CloseHandle(_h); _h = IntPtr.Zero; } }
    }

    private sealed class JobAccount
    {
        public double UserMs, KernelMs;
        public uint ActiveProcesses, TotalProcesses, TotalTerminatedProcesses;
    }

    private sealed class Options
    {
        public string Mode = "";
        public string OutDir = @"C:\ThemePack\evidence\s4-baseline-01";
        public string Label = "idle";
        public string Name = "spawn";
        public string Exe = "";
        public List<string> ExtraArgs = new();
        public int Samples = 3, IntervalMs = 700, Workers = 1, Rounds = 50, DurationMs = 6000;
        public static Options Parse(string[] args)
        {
            var o = new Options();
            if (args.Length > 0) o.Mode = args[0];
            for (var i = 1; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--out": o.OutDir = args[++i]; break;
                    case "--label": o.Label = args[++i]; break;
                    case "--name": o.Name = args[++i]; break;
                    case "--exe": o.Exe = args[++i]; break;
                    case "--arg": o.ExtraArgs.Add(args[++i]); break;
                    case "--samples": o.Samples = int.Parse(args[++i]); break;
                    case "--interval-ms": o.IntervalMs = int.Parse(args[++i]); break;
                    case "--workers": o.Workers = int.Parse(args[++i]); break;
                    case "--rounds": o.Rounds = int.Parse(args[++i]); break;
                    case "--duration-ms": o.DurationMs = int.Parse(args[++i]); break;
                }
            }
            return o;
        }
    }

    private sealed class ProcRow
    {
        public int Sample; public string Label = "", Role = "", Name = "";
        public int Pid, Ppid, Handles, Threads, PrivatePages, SharedPages;
        public double CpuMs, UserMs, KernelMs;
        public ulong WsBytes, PrivateWsBytes, SharedWsBytes, PssBytes, PrivateCommitBytes;
        public bool QueryOk;
    }

    [StructLayout(LayoutKind.Sequential)] private struct PROCESS_MEMORY_COUNTERS_EX
    {
        public uint cb; public uint PageFaultCount;
        public UIntPtr PeakWorkingSetSize, WorkingSetSize, QuotaPeakPagedPoolUsage, QuotaPagedPoolUsage,
            QuotaPeakNonPagedPoolUsage, QuotaNonPagedPoolUsage, PagefileUsage, PeakPagefileUsage, PrivateUsage;
    }

    [StructLayout(LayoutKind.Sequential)] private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
    {
        public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass, SchedulingClass;
    }
    [StructLayout(LayoutKind.Sequential)] private struct IO_COUNTERS
    {
        public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount, ReadTransferCount, WriteTransferCount, OtherTransferCount;
    }
    [StructLayout(LayoutKind.Sequential)] private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
    {
        public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
        public IO_COUNTERS IoInfo;
        public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
    }
    [StructLayout(LayoutKind.Sequential)] private struct JOBOBJECT_BASIC_ACCOUNTING_INFORMATION
    {
        public long TotalUserTime, TotalKernelTime, ThisPeriodTotalUserTime, ThisPeriodTotalKernelTime;
        public uint TotalPageFaultCount, TotalProcesses, ActiveProcesses, TotalTerminatedProcesses;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct PROCESSENTRY32
    {
        public uint dwSize, cntUsage, th32ProcessID; public IntPtr th32DefaultHeapID; public uint th32ModuleID, cntThreads, th32ParentProcessID;
        public int pcPriClassBase; public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile;
    }

    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
    [DllImport("psapi.dll", SetLastError = true)] private static extern bool GetProcessMemoryInfo(IntPtr h, out PROCESS_MEMORY_COUNTERS_EX pmc, uint cb);
    [DllImport("psapi.dll", SetLastError = true)] private static extern bool QueryWorkingSetEx(IntPtr h, IntPtr pv, uint cb);
    [DllImport("psapi.dll", SetLastError = true)] private static extern bool QueryWorkingSet(IntPtr h, IntPtr pv, uint cb);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern IntPtr CreateJobObject(IntPtr a, string? n);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetInformationJobObject(IntPtr job, int infoClass, IntPtr info, uint len);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr proc);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool QueryInformationJobObject(IntPtr job, int infoClass, IntPtr info, uint len, out uint ret);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool TerminateJobObject(IntPtr job, uint code);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern bool Process32First(IntPtr snap, ref PROCESSENTRY32 e);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern bool Process32Next(IntPtr snap, ref PROCESSENTRY32 e);
}
