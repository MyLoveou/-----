namespace ThemePack.Core;

/// <summary>LiveMutation 运行期操作类型常量；这些操作不开启 ApplyTransaction，也不切换 generation。</summary>
public static class OpKinds
{
    /// <summary>修改 Profile 选项并应用到受影响的表面。</summary>
    public const string ProfileApply = "profile.apply";

    /// <summary>重建单个表面并读回生效结果。</summary>
    public const string SurfaceRebuild = "surface.rebuild";

    /// <summary>对单个表面按同一路由做有界重试。</summary>
    public const string SurfaceRetry = "surface.retry";

    /// <summary>启用或停用单个表面，并同步用户停用列表。</summary>
    public const string SurfaceSetEnabled = "surface.setEnabled";

    /// <summary>由健康监视触发的可选表面降级：移除绑定并记录降级。</summary>
    public const string SurfaceDegrade = "surface.degrade";
}
