using Tinderhearth.Rules.Foundation.Content;

namespace Tinderhearth.Rules.Economy;

/// <summary>经济那一份配置（代码仓 <c>data/config/economy.json</c>）：开新档时手里有多少钱、欠多少，债怎么计息。</summary>
/// <remarks>
/// 值是起步值，照设计仓 design/数值模型.md 的「经济」一节。每一格都用 <c>required</c>，缺了载入被拒，理由同 <see cref="Combat.CombatConfig"/>。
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

    public static EconomyConfig Parse(string json) => ContentJson.Parse<EconomyConfig>(json, ContentPath);

    /// <summary>从内容目录里读这一份。缺了这一份当场抛。</summary>
    public static EconomyConfig Load(ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.Resolve("config").TryGetValue(ContentPath, out var entry)
            ? Parse(entry.Text)
            : throw new FileNotFoundException($"缺少 {ContentPath}");
    }
}
