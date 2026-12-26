using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace ThemePack.Core;

/// <summary>各类运行态标识、随机 nonce 与控制令牌的生成工具。</summary>
public static class Ids
{
    /// <summary>生成 ULID 使用的 Crockford Base32 字母表（不含易混淆的 I、L、O、U）。</summary>
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    /// <summary>保护 ULID 生成的互斥锁，确保同一毫秒内的生成过程串行且有序。</summary>
    private static readonly object Gate = new();

    /// <summary>生成 26 位 ULID：前 48 位为毫秒时间戳，后 80 位为密码学随机数。</summary>
    /// <returns>26 位 Crockford Base32 编码的 ULID 字符串。</returns>
    public static string NewUlid()
    {
        lock (Gate)
        {
            var bytes = new byte[16];
            var ms = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            bytes[0] = (byte)(ms >> 40);
            bytes[1] = (byte)(ms >> 32);
            bytes[2] = (byte)(ms >> 24);
            bytes[3] = (byte)(ms >> 16);
            bytes[4] = (byte)(ms >> 8);
            bytes[5] = (byte)ms;
            RandomNumberGenerator.Fill(bytes.AsSpan(6));
            var value = new BigInteger(bytes, isUnsigned: true, isBigEndian: true);
            var chars = new char[26];
            for (var i = 25; i >= 0; i--)
            {
                chars[i] = Alphabet[(int)(value & 31)];
                value >>= 5;
            }
            return new string(chars);
        }
    }

    /// <summary>生成事务标识（tx- 前缀加 ULID）。</summary>
    /// <returns>新事务标识。</returns>
    public static string NewTxId() => "tx-" + NewUlid();

    /// <summary>生成 LiveMutation 操作标识（op- 前缀加 ULID）。</summary>
    /// <returns>新操作标识。</returns>
    public static string NewOpId() => "op-" + NewUlid();

    /// <summary>生成预览会话标识（pv- 前缀加 ULID）。</summary>
    /// <returns>新预览会话标识。</returns>
    public static string NewPreviewId() => "pv-" + NewUlid();

    /// <summary>生成布局编辑会话标识（le- 前缀加 ULID）。</summary>
    /// <returns>新布局编辑会话标识。</returns>
    public static string NewLayoutId() => "le-" + NewUlid();

    /// <summary>生成基线标识（bl- 前缀加 ULID）。</summary>
    /// <returns>新基线标识。</returns>
    public static string NewBaselineId() => "bl-" + NewUlid();

    /// <summary>生成消息标识（m- 前缀加 ULID）。</summary>
    /// <returns>新消息标识。</returns>
    public static string NewMessageId() => "m-" + NewUlid();

    /// <summary>生成 worker 启动标识（b- 前缀加 16 字节随机十六进制串）。</summary>
    /// <returns>新启动标识。</returns>
    public static string NewBootId() => "b-" + RandomHex(16);

    /// <summary>生成 worker 标识，按角色区分 live 与 preview 前缀。</summary>
    /// <param name="role">worker 角色；"preview" 使用 p 前缀，其余使用 l 前缀。</param>
    /// <param name="surface">worker 承载的表面标识。</param>
    /// <returns>形如 w-l-wallpaper-1a2b3c4d 的新 worker 标识。</returns>
    public static string NewWorkerId(string role, string surface)
        => $"w-{(role == "preview" ? "p" : "l")}-{surface}-{RandomHex(4)}";

    /// <summary>生成 16 字节随机 nonce 的小写十六进制串，用于管道名等。</summary>
    /// <returns>32 位小写十六进制随机串。</returns>
    public static string NewNonce() => RandomHex(16);

    /// <summary>生成带随机 nonce 的 S0 命名管道名。</summary>
    /// <param name="prefix">管道用途前缀（如 control、worker）。</param>
    /// <returns>形如 themepack-s0-control-&lt;nonce&gt; 的管道名。</returns>
    public static string NewPipeName(string prefix) => $"themepack-s0-{prefix}-{NewNonce()}";

    /// <summary>生成 32 字节随机控制令牌的小写十六进制串。</summary>
    /// <returns>64 位小写十六进制控制令牌。</returns>
    public static string NewControlToken() => RandomHex(32);

    /// <summary>生成指定字节数的密码学随机数，并编码为小写十六进制字符串。</summary>
    /// <param name="bytes">随机字节数。</param>
    /// <returns>长度为 bytes 两倍的小写十六进制字符串。</returns>
    private static string RandomHex(int bytes) => Convert.ToHexString(RandomNumberGenerator.GetBytes(bytes)).ToLowerInvariant();
}
