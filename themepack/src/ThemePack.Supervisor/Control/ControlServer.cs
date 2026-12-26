using System.IO.Pipes;
using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>S0 控制管道服务端：仅当前用户可连接的命名管道，先校验 token，再按 JSONL 帧处理控制请求。</summary>
public sealed class ControlServer : IAsyncDisposable
{
    /// <summary>监听的命名管道名称。</summary>
    private readonly string _pipeName;

    /// <summary>期望的控制 token，客户端必须在首行认证帧中提供。</summary>
    private readonly string _token;

    /// <summary>接管的控制请求处理器，返回可序列化的结果对象。</summary>
    private readonly Func<ControlRequest, Task<object?>> _handler;

    /// <summary>可选日志回调，记录接受连接、认证失败与处理器异常等事件。</summary>
    private readonly Action<string, object?>? _log;

    /// <summary>控制服务端的取消令牌源，释放时取消接受循环与连接读取。</summary>
    private readonly CancellationTokenSource _cts = new();

    /// <summary>后台接受连接循环任务。</summary>
    private Task? _acceptLoop;

    /// <summary>创建控制管道服务端。</summary>
    /// <param name="pipeName">监听的命名管道名称。</param>
    /// <param name="token">期望的控制 token。</param>
    /// <param name="handler">控制请求处理器。</param>
    /// <param name="log">可选的日志回调。</param>
    public ControlServer(string pipeName, string token, Func<ControlRequest, Task<object?>> handler, Action<string, object?>? log = null)
    {
        _pipeName = pipeName;
        _token = token;
        _handler = handler;
        _log = log;
    }

    /// <summary>在后台启动连接接受循环。</summary>
    public void Start() => _acceptLoop = Task.Run(AcceptLoopAsync);

    /// <summary>循环创建管道实例、等待客户端连接，并为每个连接启动独立处理任务；意外失败时记录日志并短暂退避。</summary>
    private async Task AcceptLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            NamedPipeServerStream? server = null;
            try
            {
                server = new NamedPipeServerStream(_pipeName, PipeDirection.InOut, 8, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await server.WaitForConnectionAsync(_cts.Token);
                var s = server;
                server = null;
                _ = Task.Run(() => HandleClientAsync(s));
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                _log?.Invoke("control.accept.error", new { error = ex.Message });
                await Task.Delay(50);
            }
            finally
            {
                server?.Dispose();
            }
        }
    }

    /// <summary>处理单个客户端连接：创建文本读写器、完成认证后循环服务请求，并吞掉取消、IO 与通用连接异常。</summary>
    /// <param name="server">已完成连接的管道服务端实例，由本方法负责释放。</param>
    private async Task HandleClientAsync(NamedPipeServerStream server)
    {
        await using (server)
        {
            try
            {
                var reader = PipeText.CreateReader(server);
                var writer = PipeText.CreateWriter(server);
                if (!await AuthenticateAsync(reader, writer)) return;
                await ServeRequestsAsync(reader, writer);
            }
            catch (OperationCanceledException) { }
            catch (IOException) { }
            catch (Exception ex)
            {
                _log?.Invoke("control.client.error", new { error = ex.Message });
            }
        }
    }

    /// <summary>读取并校验首行认证帧；成功写回认证响应，失败记录事件并写回未授权错误。</summary>
    /// <param name="reader">管道文本读取器。</param>
    /// <param name="writer">管道文本写入器。</param>
    /// <returns>认证通过时返回 true，否则返回 false。</returns>
    private async Task<bool> AuthenticateAsync(StreamReader reader, StreamWriter writer)
    {
        var authLine = await reader.ReadLineAsync(_cts.Token).AsTask().WaitAsync(TimeSpan.FromSeconds(10), _cts.Token);
        ControlAuth? auth = null;
        try { auth = authLine == null ? null : TpJson.Deserialize<ControlAuth>(authLine); } catch { }
        if (auth == null || !TokenComparer.FixedTimeEquals(auth.Token, _token))
        {
            _log?.Invoke("control.auth.failed", new { remote = "local" });
            await WriteResponseAsync(writer, new ControlResponse
            {
                ReplyTo = "auth",
                Ok = false,
                Error = ErrorObject.Of(ErrorCodes.ControlUnauthorized, "control token rejected", "validate"),
            });
            return false;
        }
        await WriteResponseAsync(writer, new ControlResponse { ReplyTo = "auth", Ok = true });
        return true;
    }

    /// <summary>逐行读取控制请求并写回响应，直到对端关闭连接或服务端取消。</summary>
    /// <param name="reader">管道文本读取器。</param>
    /// <param name="writer">管道文本写入器。</param>
    private async Task ServeRequestsAsync(StreamReader reader, StreamWriter writer)
    {
        while (!_cts.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(_cts.Token);
            if (line == null) break;
            var response = await BuildResponseAsync(line);
            await WriteResponseAsync(writer, response);
        }
    }

    /// <summary>把一行请求 JSON 解析为请求对象；格式错误或缺少方法名时直接构造错误响应，否则分派给处理器。</summary>
    /// <param name="line">客户端发来的一行 JSON 文本。</param>
    /// <returns>要写回客户端的响应对象。</returns>
    private async Task<ControlResponse> BuildResponseAsync(string line)
    {
        ControlRequest? req;
        try { req = TpJson.Deserialize<ControlRequest>(line); }
        catch (Exception ex)
        {
            return new ControlResponse
            {
                ReplyTo = "",
                Ok = false,
                Error = ErrorObject.Of(ErrorCodes.IpcMalformed, "bad control JSON: " + ex.Message, "validate"),
            };
        }
        if (req == null || string.IsNullOrWhiteSpace(req.Method))
        {
            return new ControlResponse
            {
                ReplyTo = req?.Id ?? "",
                Ok = false,
                Error = ErrorObject.Of(ErrorCodes.IpcMethodUnsupported, "missing method", "validate"),
            };
        }
        return await DispatchAsync(req);
    }

    /// <summary>调用请求处理器并把结果、ThemePackException 或未知异常转换为对应的控制响应。</summary>
    /// <param name="req">已通过基础校验的控制请求。</param>
    /// <returns>要写回客户端的响应对象。</returns>
    private async Task<ControlResponse> DispatchAsync(ControlRequest req)
    {
        try
        {
            var result = await _handler(req);
            return new ControlResponse { ReplyTo = req.Id, Ok = true, Result = result == null ? null : TpJson.ToElement(result) };
        }
        catch (ThemePackException ex)
        {
            return new ControlResponse { ReplyTo = req.Id, Ok = false, Error = ex.Error };
        }
        catch (Exception ex)
        {
            _log?.Invoke("control.handler.error", new { method = req.Method, error = ex.GetType().Name + ": " + ex.Message });
            return new ControlResponse { ReplyTo = req.Id, Ok = false, Error = ErrorObject.Of(ErrorCodes.Internal, ex.Message, "apply") };
        }
    }

    /// <summary>把响应序列化为 JSONL 并刷新写入器。</summary>
    /// <param name="writer">管道文本写入器。</param>
    /// <param name="response">要写回的响应对象。</param>
    private static async Task WriteResponseAsync(StreamWriter writer, ControlResponse response)
    {
        await writer.WriteAsync(TpJson.Serialize(response) + "\n");
        await writer.FlushAsync();
    }

    /// <summary>取消接受循环并等待后台任务结束，最后释放取消令牌源。</summary>
    public async ValueTask DisposeAsync()
    {
        try { _cts.Cancel(); } catch { }
        if (_acceptLoop != null) { try { await _acceptLoop; } catch { } }
        _cts.Dispose();
    }
}
