using Tinderhearth.Rules.Foundation.Content;

namespace Tinderhearth.Rules.Economy;

/// <summary>
/// 经济那一份配置（代码仓 <c>data/config/economy.json</c>）：开新档时手里有多少钱、欠多少，债怎么计息，还债一次还几档，调试键给多少钱。
/// </summary>
/// <remarks>
/// 前四格是起步值，照设计仓 design/数值模型.md 的「经济」一节。每一格都用 <c>required</c>，缺了载入被拒，理由同 <see cref="Combat.CombatConfig"/>。
/// 规则在工作区根 desc/经营规则.md 的「开局」与 desc/特殊建筑.md 的「废旧训练场」。
/// </remarks>
public sealed record EconomyConfig
{
    public const string ContentPath = "config/economy.json";

    /// <summary>开新档时主角钱包里有多少钱，以铜计，不得为负。</summary>
    public required int StartCopper
    {
        get;
        init => field = value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(StartCopper), $"{ContentPath} 的 StartCopper 不得为负，实际 {value}");
    }

    /// <summary>开新档时账上记着的债务本金，以铜计，不得为负。</summary>
    public required int DebtPrincipalCopper
    {
        get;
        init => field = value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(
                nameof(DebtPrincipalCopper), $"{ContentPath} 的 DebtPrincipalCopper 不得为负，实际 {value}");
    }

    /// <summary>债每一季的利率：一季记的利息是那一刻还欠的本金乘它。不得为负。</summary>
    public required double DebtQuarterlyRate
    {
        get;
        init => field = double.IsFinite(value) && value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(
                nameof(DebtQuarterlyRate), $"{ContentPath} 的 DebtQuarterlyRate 要是一个不为负的数，实际 {value}");
    }

    /// <summary>第一季不计息。</summary>
    public required bool DebtFirstSeasonFree { get; init; }

    /// <summary>债务那一页上「还多少」那几档固定的数，以铜计：至少一档，由小到大，每档至少 1 铜。</summary>
    /// <remarks>
    /// 「能还多少还多少」不在这里，它总排在这几档后面（<see cref="DebtPage.Choices"/>）。这几档只为不用一个铜一个铜地选，
    /// 不是玩法数值，参数表里没有。
    /// </remarks>
    public required IReadOnlyList<int> RepayStepsCopper
    {
        get;
        init => field = RepaySteps(value);
    }

    /// <summary>开发期调试键 G 按一下往主角的钱包里加多少，以铜计，至少 1。</summary>
    /// <remarks>
    /// 它不是玩法数值、参数表里没有：只为实机时不用种一轮就买得起每一样种子。键登在代码仓 rules/UI/DebugKeys.cs。
    /// </remarks>
    public required int DebugGrantCopper
    {
        get;
        init => field = value >= 1
            ? value
            : throw new ArgumentOutOfRangeException(
                nameof(DebugGrantCopper), $"{ContentPath} 的 DebugGrantCopper 至少 1，实际 {value}");
    }

    public static EconomyConfig Parse(string json) => ContentJson.Parse<EconomyConfig>(json, ContentPath);

    /// <summary>那几档核一遍：一档都没有、有一档不到 1 铜、或者不是由小到大，都当场被拒。</summary>
    private static IReadOnlyList<int> RepaySteps(IReadOnlyList<int>? steps)
    {
        ArgumentNullException.ThrowIfNull(steps, nameof(RepayStepsCopper));
        if (steps.Count == 0 || steps[0] < 1 || steps.Zip(steps.Skip(1)).Any(pair => pair.Second <= pair.First))
        {
            throw new ArgumentOutOfRangeException(
                nameof(RepayStepsCopper),
                $"{ContentPath} 的 RepayStepsCopper 要至少一档、由小到大、每档至少 1 铜，实际 [{string.Join(", ", steps)}]");
        }

        return [.. steps];
    }

    /// <summary>从内容目录里读这一份。缺了这一份当场抛。</summary>
    public static EconomyConfig Load(ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.Resolve("config").TryGetValue(ContentPath, out var entry)
            ? Parse(entry.Text)
            : throw new FileNotFoundException($"缺少 {ContentPath}");
    }
}
