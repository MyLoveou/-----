using ThemePack.Supervisor.Hosting;

// 最小 S0 独立 Supervisor 宿主。S0 harness 目前以进程内方式托管 SupervisorRuntime 取证；
// 本可执行文件是迈向真实 Supervisor 进程的第一步，可通过其命名管道接受控制。
var arguments = HostArguments.Parse(args);
return await SupervisorHost.RunAsync(arguments.ToOptions());
