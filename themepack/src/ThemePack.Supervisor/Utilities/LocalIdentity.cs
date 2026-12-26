using System.Security.Principal;
using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>本地身份工具：计算当前 Windows 用户 SID 的摘要，仅用于基线归属标识，不暴露原始 SID。</summary>
public static class LocalIdentity
{
    /// <summary>计算当前用户 SID 的 sha256 摘要；无法读取 Windows 身份时退回用户名摘要。</summary>
    /// <returns>以 sha256: 前缀开头的用户身份摘要。</returns>
    public static string UserSidHash()
    {
        try
        {
            var sid = WindowsIdentity.GetCurrent().User?.Value ?? Environment.UserName;
            return TpJson.Sha256Prefixed("sid:" + sid);
        }
        catch
        {
            return TpJson.Sha256Prefixed("user:" + Environment.UserName);
        }
    }
}
