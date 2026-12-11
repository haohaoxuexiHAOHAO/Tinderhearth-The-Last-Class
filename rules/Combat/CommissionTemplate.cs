using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;

namespace Tinderhearth.Rules.Combat;

/// <summary>一类委托的一份数据：补满委托板时从这些里面挑。</summary>
/// <remarks>
/// 字段表在设计仓 design/任务系统.md 的「委托有哪几格」一节。每一格都是 <c>required</c>：
/// 缺了载入被拒，并点名哪一份、哪一格（<see cref="ContentCatalog.ResolveById"/> 写上是哪一份）。
///
/// 用掉几小时、几点精力与押金都不在这里：它们按类型与难度查表（<see cref="CommissionConfig"/>），写进模板就是同一个数
/// 有几十个家。难度指的那一档在不在册由 <see cref="CommissionContent"/> 核。
/// </remarks>
public sealed record CommissionTemplate
{
    public const string ContentDirectory = "commissions";

    /// <summary>一趟最少几人，主角算在内：主角加一名学生，没有单人出征（工作区根 desc/战斗规则.md 的「人数」）。</summary>
    public const int SmallestParty = 2;

    /// <summary>一趟最多几人，主角算在内（工作区根 desc/战斗规则.md 的「人数」）。</summary>
    public const int LargestParty = 10;

    /// <summary>稳定标识，存档里板上那几条按它找回模板。</summary>
    public required string Id
    {
        get;
        init => field = NonEmpty(value, nameof(Id));
    }

    /// <summary>哪一类委托。</summary>
    public required CommissionType Type
    {
        get;
        init => field = Enum.IsDefined(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Type), $"委托模板的 {nameof(Type)} 认不出：{value}");
    }

    /// <summary>委托难度：配置里那几档里的一档的标识。</summary>
    public required string DifficultyId
    {
        get;
        init => field = NonEmpty(value, nameof(DifficultyId));
    }

    /// <summary>委托板上那一条写的目标，文本表里的键。</summary>
    /// <remarks>清理区域的目标就是那块战斗区域里标成目标的那几个，标哪几个由作者在 Godot 里摆；这一格只是写给玩家看的那句话。</remarks>
    public required string ObjectiveKey
    {
        get;
        init => field = TextKey.Require(value, $"委托模板的 {nameof(ObjectiveKey)}");
    }

    /// <summary>这一条最少带几人，主角算在内。</summary>
    public required int MinParty { get; init; }

    /// <summary>这一条最多带几人，主角算在内。</summary>
    public required int MaxParty { get; init; }

    /// <summary>完成之后给多少报酬，以铜币计。</summary>
    /// <remarks>委托完成时与押金一起进主角的钱包（<see cref="ExpeditionSettlement"/>）；撤出关卡与失败没有报酬。</remarks>
    public required int RewardCopper
    {
        get;
        init => field = value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(RewardCopper), $"委托模板的 {nameof(RewardCopper)} 不得为负，实际 {value}");
    }

    /// <summary>出在哪一块战斗区域：那块区域的标识。</summary>
    /// <remarks>标识对上哪一个场景、场景里有没有入口与要清的目标，由进那块区域的那一步核。</remarks>
    public required string BattleAreaId
    {
        get;
        init => field = NonEmpty(value, nameof(BattleAreaId));
    }

    /// <summary>解析一份。人数那两格要互相对着看，在 <c>init</c> 里做不到（赋值先后不保证），所以在这里核。</summary>
    public static CommissionTemplate Parse(string json, string whatForDiagnostics)
    {
        var template = ContentJson.Parse<CommissionTemplate>(json, whatForDiagnostics);
        return template.PartyProblem() is { } problem ? throw new ArgumentOutOfRangeException(nameof(MinParty), problem) : template;
    }

    /// <summary>支持几人那两格对不上时说哪里不对；对得上为 <c>null</c>。</summary>
    /// <remarks>直接 <c>new</c> 出来的模板不经 <see cref="Parse"/>，<see cref="CommissionContent.Build"/> 再核一次。</remarks>
    internal string? PartyProblem() =>
        MinParty >= SmallestParty && MaxParty <= LargestParty && MinParty <= MaxParty
            ? null
            : $"委托模板「{Id}」支持 {MinParty} 到 {MaxParty} 人：要在 {SmallestParty} 到 {LargestParty} 人之间，"
                + "主角算在内，最少不能比最多还多";

    private static string NonEmpty(string value, string field) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException($"委托模板的 {field} 不得为空", field)
            : value;
}
