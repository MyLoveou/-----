using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>worker 鑷姩閲嶅惎涓庡惎鍔ㄦ仮澶嶇浉鍏崇殑鍥哄畾绛栫暐甯搁噺銆?/summary>
internal static class WorkerSupervisionConstants
{
    /// <summary>worker 闈為鏈熼€€鍑哄悗鐨勬渶澶ц嚜鍔ㄩ噸鍚皾璇曟鏁般€?/summary>
    public const int AutoRestartMaxAttempts = 3;

    /// <summary>鑷姩閲嶅惎鐨勫熀纭€閫€閬挎椂闂达紱绗?n 娆￠噸璇曠瓑寰?n 鍊嶈鍊硷紙120ms/240ms锛夈€?/summary>
    public static readonly TimeSpan AutoRestartBackoff = TimeSpan.FromMilliseconds(120);

    /// <summary>鍚姩鎭㈠鏃惰涓虹粓鎬佺殑 op 鐘舵€侀泦鍚堬紱鍏朵綑 op 鍦ㄥ惎鍔ㄦ椂鍥炴粴/涓銆?/summary>
    public static readonly string[] TerminalOpStates = [OpStates.Committed, OpStates.RolledBack, OpStates.Aborted, OpStates.Failed];
}

