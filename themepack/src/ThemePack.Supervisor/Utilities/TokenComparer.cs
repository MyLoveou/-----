using System.Security.Cryptography;
using System.Text;

namespace ThemePack.Supervisor;

/// <summary>控制 token 比较工具：以固定时间比较 UTF-8 字节，降低认证信息的计时侧信道风险。</summary>
internal static class TokenComparer
{
    /// <summary>以固定时间比较两个 token 字符串；长度不同直接返回 false。</summary>
    /// <param name="a">客户端提供的 token。</param>
    /// <param name="b">服务端期望的 token。</param>
    /// <returns>两个 token 完全一致时返回 true，否则返回 false。</returns>
    internal static bool FixedTimeEquals(string a, string b)
    {
        var ba = Encoding.UTF8.GetBytes(a);
        var bb = Encoding.UTF8.GetBytes(b);
        return ba.Length == bb.Length && CryptographicOperations.FixedTimeEquals(ba, bb);
    }
}
