namespace ThemePack.Core;

/// <summary>ApplyTransaction 事务类型常量，决定事务的目标、提交内容与补偿方式。</summary>
public static class TxKinds
{
    /// <summary>应用事务：首次应用、切换主题或同代重新启用。</summary>
    public const string Apply = "apply";

    /// <summary>显式回滚事务：优先回到 Previous，无 Previous 时按基线语义恢复。</summary>
    public const string Rollback = "rollback";

    /// <summary>健康失败后的自动恢复事务：同代 fallback 或回滚。</summary>
    public const string Recover = "recover";

    /// <summary>停用当前主题：保留 Profile、Previous 与基线，仅将 Active 标记为未启用。</summary>
    public const string Disable = "disable";

    /// <summary>恢复安装前基线：还原受管外部状态并清除 Active 与 Previous。</summary>
    public const string RestoreBaseline = "restore-baseline";

    /// <summary>卸载主题：按步骤停用或恢复基线、清理引用，并可选删除 Profile 与主题包。</summary>
    public const string Uninstall = "uninstall";
}
