using System.Text;
using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>StateStore 的持久化阶段：状态、Profile、事务日志与实时变更操作日志的读写、删除与路径计算。</summary>
public sealed partial class StateStore
{
    /// <summary>计算指定主题与 Profile 的配置文件路径。</summary>
    /// <param name="themeId">主题标识。</param>
    /// <param name="profileId">Profile 标识，默认 default。</param>
    /// <returns>Profile 配置文件的完整路径。</returns>
    public string ProfilePath(string themeId, string profileId = "default")
        => Path.Combine(ProfilesDir, themeId, profileId + ".json");

    /// <summary>读取当前生效状态；文件不存在时返回 null。</summary>
    /// <returns>当前生效状态，或 null。</returns>
    public ActiveState? LoadActive() => LoadJson<ActiveState>(ActivePath);

    /// <summary>读取上一生效状态；文件不存在时返回 null。</summary>
    /// <returns>上一生效状态，或 null。</returns>
    public PreviousState? LoadPrevious() => LoadJson<PreviousState>(PreviousPath);

    /// <summary>读取基线；文件不存在时返回 null。</summary>
    /// <returns>已捕获的基线，或 null。</returns>
    public Baseline? LoadBaseline() => LoadJson<Baseline>(BaselinePath);

    /// <summary>读取指定主题与 Profile 的配置；文件不存在时返回 null。</summary>
    /// <param name="themeId">主题标识。</param>
    /// <param name="profileId">Profile 标识，默认 default。</param>
    /// <returns>Profile 配置，或 null。</returns>
    public Profile? LoadProfile(string themeId, string profileId = "default")
        => LoadJson<Profile>(ProfilePath(themeId, profileId));

    /// <summary>原子写入当前生效状态。</summary>
    /// <param name="state">要保存的当前生效状态。</param>
    public void SaveActive(ActiveState state) => AtomicFile.WriteJson(ActivePath, state);

    /// <summary>写入或删除上一生效状态：传入 null 时删除对应文件。</summary>
    /// <param name="state">要保存的上一生效状态；为 null 表示清除。</param>
    public void SavePrevious(PreviousState? state)
    {
        if (state is null) AtomicFile.DeleteIfExists(PreviousPath);
        else AtomicFile.WriteJson(PreviousPath, state);
    }

    /// <summary>原子写入基线。</summary>
    /// <param name="baseline">要保存的基线。</param>
    public void SaveBaseline(Baseline baseline) => AtomicFile.WriteJson(BaselinePath, baseline);

    /// <summary>按 Profile 自带的主题与 Profile 标识原子写入配置。</summary>
    /// <param name="profile">要保存的 Profile 配置。</param>
    public void SaveProfile(Profile profile) => AtomicFile.WriteJson(ProfilePath(profile.ThemeId, profile.ProfileId), profile);

    /// <summary>删除当前生效状态文件（若存在）。</summary>
    public void DeleteActive() => AtomicFile.DeleteIfExists(ActivePath);

    /// <summary>删除上一生效状态文件（若存在）。</summary>
    public void DeletePrevious() => AtomicFile.DeleteIfExists(PreviousPath);

    /// <summary>删除指定主题与 Profile 的配置文件（若存在）。</summary>
    /// <param name="themeId">主题标识。</param>
    /// <param name="profileId">Profile 标识，默认 default。</param>
    public void DeleteProfile(string themeId, string profileId = "default")
        => AtomicFile.DeleteIfExists(ProfilePath(themeId, profileId));

    /// <summary>计算事务 journal 文件路径。</summary>
    /// <param name="txId">事务 ID。</param>
    /// <returns>事务 journal 的完整路径。</returns>
    public string JournalPath(string txId) => Path.Combine(TransactionsDir, txId + ".json");

    /// <summary>计算事务 pre 日志文件路径。</summary>
    /// <param name="txId">事务 ID。</param>
    /// <returns>事务 pre 日志的完整路径。</returns>
    public string PrePath(string txId) => Path.Combine(TransactionsDir, txId + ".pre.json");

    /// <summary>计算实时变更操作 journal 文件路径。</summary>
    /// <param name="opId">操作 ID。</param>
    /// <returns>操作 journal 的完整路径。</returns>
    public string OpPath(string opId) => Path.Combine(OpsDir, opId + ".json");

    /// <summary>计算实时变更操作 pre 日志文件路径。</summary>
    /// <param name="opId">操作 ID。</param>
    /// <returns>操作 pre 日志的完整路径。</returns>
    public string OpPrePath(string opId) => Path.Combine(OpsDir, opId + ".pre.json");

    /// <summary>返回事务 pre 日志相对数据根目录的引用路径（正斜杠形式）。</summary>
    /// <param name="txId">事务 ID。</param>
    /// <returns>相对数据根目录的 pre 日志引用。</returns>
    public string PreRef(string txId) => $"transactions/{txId}.pre.json";

    /// <summary>返回操作 pre 日志相对数据根目录的引用路径（正斜杠形式）。</summary>
    /// <param name="opId">操作 ID。</param>
    /// <returns>相对数据根目录的操作 pre 日志引用。</returns>
    public string OpPreRef(string opId) => $"state/ops/{opId}.pre.json";

    /// <summary>原子写入事务 journal。</summary>
    /// <param name="j">要保存的事务 journal。</param>
    public void WriteJournal(TransactionJournal j) => AtomicFile.WriteJson(JournalPath(j.TxId), j);

    /// <summary>读取事务 journal；文件不存在时返回 null。</summary>
    /// <param name="txId">事务 ID。</param>
    /// <returns>事务 journal，或 null。</returns>
    public TransactionJournal? LoadJournal(string txId) => LoadJson<TransactionJournal>(JournalPath(txId));

    /// <summary>原子写入事务 pre 日志。</summary>
    /// <param name="p">要保存的事务 pre 日志。</param>
    public void WritePre(TransactionPre p) => AtomicFile.WriteJson(PrePath(p.TxId), p);

    /// <summary>读取事务 pre 日志；文件不存在时返回 null。</summary>
    /// <param name="txId">事务 ID。</param>
    /// <returns>事务 pre 日志，或 null。</returns>
    public TransactionPre? LoadPre(string txId) => LoadJson<TransactionPre>(PrePath(txId));

    /// <summary>读取实时变更操作 journal；文件不存在时返回 null。</summary>
    /// <param name="opId">操作 ID。</param>
    /// <returns>操作 journal，或 null。</returns>
    public LiveMutation? LoadOp(string opId) => LoadJson<LiveMutation>(OpPath(opId));

    /// <summary>读取实时变更操作 pre 日志；文件不存在时返回 null。</summary>
    /// <param name="opId">操作 ID。</param>
    /// <returns>操作 pre 日志，或 null。</returns>
    public LiveMutationPre? LoadOpPre(string opId) => LoadJson<LiveMutationPre>(OpPrePath(opId));

    /// <summary>原子写入实时变更操作 journal。</summary>
    /// <param name="op">要保存的操作 journal。</param>
    public void WriteOp(LiveMutation op) => AtomicFile.WriteJson(OpPath(op.OpId), op);

    /// <summary>原子写入实时变更操作 pre 日志。</summary>
    /// <param name="p">要保存的操作 pre 日志。</param>
    public void WriteOpPre(LiveMutationPre p) => AtomicFile.WriteJson(OpPrePath(p.OpId), p);

    /// <summary>读取并反序列化 JSON 状态文件；文件损坏时记录 state.corrupt 日志并抛出 StateCorrupt。</summary>
    /// <typeparam name="T">状态文件对应的模型类型。</typeparam>
    /// <param name="path">状态文件的完整路径。</param>
    /// <returns>反序列化结果；文件不存在时返回 null。</returns>
    private T? LoadJson<T>(string path) where T : class
    {
        if (!File.Exists(path)) return null;
        try
        {
            return TpJson.Deserialize<T>(File.ReadAllText(path, Encoding.UTF8));
        }
        catch (Exception ex)
        {
            Log.Write("state.corrupt", new { path = Path.GetRelativePath(DataRoot, path), error = ex.Message });
            throw new ThemePackException(ErrorCodes.StateCorrupt, $"corrupt state file: {Path.GetFileName(path)}", "validate");
        }
    }
}
