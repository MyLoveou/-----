using System.IO.Pipes;
using System.Text.Json;
using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>S0 控制管道客户端：连接当前用户的命名管道，发送 token 认证帧，并以串行请求-响应方式调用控制方法。</summary>
public sealed class ControlClient : IAsyncDisposable
{
    /// <summary>底层命名管道客户端流。</summary>
    private readonly NamedPipeClientStream _pipe;

    /// <summary>管道文本读取器，用于读取认证响应与请求响应。</summary>
    private readonly StreamReader _reader;

    /// <summary>管道文本写入器，用于发送认证帧与控制请求。</summary>
    private readonly StreamWriter _writer;

    /// <summary>串行化请求发送与响应读取的异步互斥量。</summary>
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>在已连接的管道上创建文本读写器。</summary>
    /// <param name="pipe">已连接的命名管道客户端流。</param>
    private ControlClient(NamedPipeClientStream pipe)
    {
        _pipe = pipe;
        _reader = PipeText.CreateReader(pipe);
        _writer = PipeText.CreateWriter(pipe);
    }

    /// <summary>连接控制管道并完成 token 认证；连接或认证失败时释放管道并向上抛出异常。</summary>
    /// <param name="pipeName">控制管道名称。</param>
    /// <param name="token">控制 token。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>已完成认证的控制客户端。</returns>
    public static async Task<ControlClient> ConnectAsync(string pipeName, string token, CancellationToken ct = default)
    {
        var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        try
        {
            await pipe.ConnectAsync(5000, ct);
            var c = new ControlClient(pipe);
            await c.AuthenticateAsync(token, ct);
            return c;
        }
        catch
        {
            pipe.Dispose();
            throw;
        }
    }

    /// <summary>发送 token 认证帧并读取认证响应；未通过时抛出 ControlUnauthorized 或服务端返回的错误。</summary>
    /// <param name="token">控制 token。</param>
    /// <param name="ct">取消令牌。</param>
    private async Task AuthenticateAsync(string token, CancellationToken ct)
    {
        await SendRawAsync(new ControlAuth { Token = token });
        var authLine = await _reader.ReadLineAsync(ct).AsTask().WaitAsync(TimeSpan.FromSeconds(5), ct);
        var auth = authLine == null ? null : TpJson.Deserialize<ControlResponse>(authLine);
        if (auth == null || !auth.Ok)
            throw new ThemePackException(auth?.Error ?? ErrorObject.Of(ErrorCodes.ControlUnauthorized, "control auth failed", "validate"));
    }

    /// <summary>把任意值序列化为一行 JSONL 写入管道并刷新。</summary>
    /// <typeparam name="T">待发送值的类型。</typeparam>
    /// <param name="value">认证帧或控制请求。</param>
    private async Task SendRawAsync<T>(T value)
    {
        await _writer.WriteAsync(TpJson.Serialize(value) + "\n");
        await _writer.FlushAsync();
    }

    /// <summary>串行发送控制请求并等待响应，返回原始 JSON 结果；管道关闭或请求失败时抛出 ThemePackException。</summary>
    /// <param name="method">控制方法名，例如 status.get、apply.start。</param>
    /// <param name="parameters">可选的请求参数对象。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>响应中的 Result 原始 JSON；服务端未返回结果时为 null。</returns>
    public async Task<JsonElement?> RequestRawAsync(string method, object? parameters = null, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var req = new ControlRequest
            {
                Id = Ids.NewMessageId(),
                Method = method,
                Params = parameters == null ? null : TpJson.ToElement(parameters),
            };
            await SendRawAsync(req);
            var line = await _reader.ReadLineAsync(ct).AsTask().WaitAsync(TimeSpan.FromSeconds(60), ct);
            if (line == null) throw new ThemePackException(ErrorCodes.IpcTimeout, "control pipe closed", "apply");
            var resp = TpJson.Deserialize<ControlResponse>(line);
            if (!resp.Ok) throw new ThemePackException(resp.Error ?? ErrorObject.Of(ErrorCodes.Internal, "control request failed", "apply"));
            return resp.Result;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>发送控制请求并把原始 JSON 结果反序列化为指定类型。</summary>
    /// <typeparam name="T">期望的结果类型。</typeparam>
    /// <param name="method">控制方法名。</param>
    /// <param name="parameters">可选的请求参数对象。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>反序列化后的结果；结果缺失时返回默认值。</returns>
    public async Task<T?> RequestAsync<T>(string method, object? parameters = null, CancellationToken ct = default)
    {
        var r = await RequestRawAsync(method, parameters, ct);
        return TpJson.FromElement<T>(r);
    }

    /// <summary>释放互斥量、文本读写器与命名管道。</summary>
    public ValueTask DisposeAsync()
    {
        _gate.Dispose();
        _reader.Dispose();
        _writer.Dispose();
        _pipe.Dispose();
        return ValueTask.CompletedTask;
    }
}
