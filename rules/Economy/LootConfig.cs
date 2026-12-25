using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>拿到东西那一侧的配置（代码仓 <c>data/config/loot.json</c>）：拿到手那一刻直接是变异出来的那一种的几率。</summary>
/// <remarks>
/// 规则在工作区根 desc/物品.md 的「变异」：掉落、开宝箱拿到会变异的东西时，有几率直接是它变异出来的那一种，拿到手之后不再变。
/// 地里的作物不走这里，在成熟时掷（<see cref="MutationChanceRule"/>）。每一格都用 <c>required</c>，缺了载入被拒。
/// </remarks>
public sealed record LootConfig
{
    public const string ContentPath = "config/loot.json";

    /// <summary>
    /// 拿到一样会变异的东西时，直接是它变异出来的那一种的几率：大于 0、小于 1。起步值，没校过；
    /// 异常灵场里高得多的那一档要先有标成异常灵场的战斗区域（设计仓台账 GP-42）。
    /// </summary>
    public required double MutationChance
    {
        get;
        init => field = double.IsFinite(value) && value > 0 && value < 1
            ? value
            : throw new ArgumentOutOfRangeException(
                nameof(MutationChance),
                $"{ContentPath} 的 {nameof(MutationChance)} 要大于 0、小于 1，实际 {value}"
                    + "（为 0 就是拿到的从不变异，到了 1 就是会变异的一拿到就是变异的那一种）");
    }

    /// <summary>拿到手的这一样是哪一种：会变异的掷一次，掷出的数小于几率就是它变异出来的那一种；不会变异的不掷。</summary>
    /// <param name="itemId">掉的那一样，要在册。</param>
    /// <param name="items">在册的物品：会不会变异、变成哪一种读这里。</param>
    /// <param name="roll">掷一次骰，给一个 [0, 1) 里的数。</param>
    public string Gained(string itemId, ItemCatalog items, Func<double> roll)
    {
        ArgumentNullException.ThrowIfNull(itemId);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(roll);
        var item = items.Items.TryGetValue(itemId, out var found)
            ? found
            : throw new ArgumentException($"物品「{itemId}」不在册", nameof(itemId));
        return item.MutatesIntoId is { } mutated && roll() < MutationChance ? mutated : itemId;
    }

    public static LootConfig Parse(string json) => ContentJson.Parse<LootConfig>(json, ContentPath);

    /// <summary>从内容目录里读这一份。缺了这一份当场抛。</summary>
    public static LootConfig Load(ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.Resolve("config").TryGetValue(ContentPath, out var entry)
            ? Parse(entry.Text)
            : throw new FileNotFoundException($"缺少 {ContentPath}");
    }
}
