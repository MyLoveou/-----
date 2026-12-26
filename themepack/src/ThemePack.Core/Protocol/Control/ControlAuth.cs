namespace ThemePack.Core;

/// <summary>控制通道认证请求负载，携带访问控制管道所需的令牌。</summary>
public sealed class ControlAuth
{
    /// <summary>控制令牌，取自数据根下 state/control.token 文件。</summary>
    public string Token { get; set; } = "";
}
