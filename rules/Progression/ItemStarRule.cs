using Tinderhearth.Rules.Foundation.Content;

namespace Tinderhearth.Rules.Progression;

/// <summary>品质那一轴：几颗星的范围、星画成哪两种颜色、每多一颗星价涨多少（代码仓 <c>data/config/item_stars.json</c>）。</summary>
/// <remarks>
/// 品质不是档位表，是每一件身上的一个数：几颗星（设计仓 design/物品系统.md 的「品质是几颗星」一节）。范围照工作区根
/// desc/物品.md，每颗星涨多少照 desc/各类公式计算.md 的「价格」。星色只有两种，看那一种是不是变异出来的。
/// 两色不许同一条色带、变异那一色要与变异那一档的框色同一条色带、最多不少于最少，在 <see cref="ItemCatalog"/> 里核。
///
/// 每一格都用 <c>required</c>：缺了载入被拒，不拿 0 悄悄顶上。
/// </remarks>
public sealed record ItemStarRule
{
    public const string ContentPath = "config/item_stars.json";

    /// <summary>最少几颗星，至少 1。</summary>
    public required int MinStars
    {
        get;
        init => field = AtLeastOne(value, nameof(MinStars));
    }

    /// <summary>最多几颗星，至少 1，不少于 <see cref="MinStars"/>。</summary>
    public required int MaxStars
    {
        get;
        init => field = AtLeastOne(value, nameof(MaxStars));
    }

    /// <summary>没变异的那一种，星画成哪一色：色板里一档的名字（例如 <c>ember 5</c>）。</summary>
    public required string UnmutatedColor
    {
        get;
        init => field = NonEmpty(value, nameof(UnmutatedColor));
    }

    /// <summary>变异出来的那一种，星画成哪一色：色板里一档的名字。</summary>
    public required string MutatedColor
    {
        get;
        init => field = NonEmpty(value, nameof(MutatedColor));
    }

    /// <summary>每多一颗星，照 1 星的价加多少：品质系数是 1 + 它 ×（星数 − 1）。不为负。</summary>
    /// <remarks>式子照工作区根 desc/各类公式计算.md 的「价格」；数据里填的是起步值，以后照测试调。</remarks>
    public required double PriceStepPerStar
    {
        get;
        init => field = value >= 0 && double.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(
                nameof(PriceStepPerStar), $"{ContentPath} 的 {nameof(PriceStepPerStar)} 不许为负，实际 {value}");
    }

    /// <summary>这个星数在不在范围里。</summary>
    public bool Contains(int stars) => stars >= MinStars && stars <= MaxStars;

    /// <summary>几颗星的品质系数：1 + 每颗星涨多少 ×（星数 − 1）。星数不在范围里是调用方的错，当场抛。</summary>
    public double PriceFactorOf(int stars) =>
        Contains(stars)
            ? 1 + (PriceStepPerStar * (stars - 1))
            : throw new ArgumentOutOfRangeException(nameof(stars), $"星数要在 {MinStars} 到 {MaxStars} 之间，实际 {stars}");

    public static ItemStarRule Parse(string json) => ContentJson.Parse<ItemStarRule>(json, ContentPath);

    /// <summary>从内容目录里读这一份。缺了这一份当场抛。</summary>
    public static ItemStarRule Load(ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.Resolve("config").TryGetValue(ContentPath, out var entry)
            ? Parse(entry.Text)
            : throw new FileNotFoundException($"缺少 {ContentPath}");
    }

    private static int AtLeastOne(int value, string name) =>
        value >= 1 ? value : throw new ArgumentOutOfRangeException(name, $"{ContentPath} 的 {name} 至少 1，实际 {value}");

    private static string NonEmpty(string value, string name) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException($"{ContentPath} 的 {name} 要填色板里一档的名字", name)
            : value;
}
