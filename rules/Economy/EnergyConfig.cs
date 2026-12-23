using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>
/// 精力那一份配置（代码仓 <c>data/config/energy.json</c>）：精力上限里体质给的那一项与熬夜那一项怎么算，
/// 主角亲自干地里的活每一样扣几点、体力活按力量打几折。
/// </summary>
/// <remarks>
/// 精力上限 = 体质给的初始值 + 吃饭 + 住宿等级 + 健康状态 + 营养不良 + 熬夜 + 经营天赋（工作区根 desc/各类公式计算.md 的「精力」）。
/// 吃饭、住宿、健康、营养不良与经营天赋几项还没有，记作 0；那几项各归各的，经营天赋那一项归设计仓台账 GP-45。
/// 值都是占位，正式的归设计仓 design/数值模型.md。每一格都用 <c>required</c>，缺了载入被拒，理由同 <see cref="Combat.CombatConfig"/>。
/// </remarks>
public sealed record EnergyConfig
{
    public const string ContentPath = "config/energy.json";

    /// <summary>体质给的初始值里那个底数，要为正：体质是 0 的人也得有一点精力。</summary>
    public required int CapBase
    {
        get;
        init => field = value > 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(CapBase), $"{ContentPath} 的 CapBase 必须为正，实际 {value}");
    }

    /// <summary>每点体质多给几点上限。</summary>
    public required int CapPerConstitution
    {
        get;
        init => field = NotNegative(value, nameof(CapPerConstitution));
    }

    /// <summary>熬夜那一项：熬了夜的第二天，精力上限压低几点，不得为负。不分轻重，熬了就是这么多。</summary>
    public required int LateNightCapCut
    {
        get;
        init => field = NotNegative(value, nameof(LateNightCapCut));
    }

    /// <summary>开荒一格照表扣几点精力，至少 1。</summary>
    public required int ClearEnergy
    {
        get;
        init => field = AtLeastOne(value, nameof(ClearEnergy));
    }

    /// <summary>锄一格照表扣几点精力，至少 1。</summary>
    public required int TillEnergy
    {
        get;
        init => field = AtLeastOne(value, nameof(TillEnergy));
    }

    /// <summary>播一格照表扣几点精力，至少 1。</summary>
    public required int PlantEnergy
    {
        get;
        init => field = AtLeastOne(value, nameof(PlantEnergy));
    }

    /// <summary>浇一格照表扣几点精力，至少 1。</summary>
    public required int WaterEnergy
    {
        get;
        init => field = AtLeastOne(value, nameof(WaterEnergy));
    }

    /// <summary>收一格照表扣几点精力，至少 1。</summary>
    public required int HarvestEnergy
    {
        get;
        init => field = AtLeastOne(value, nameof(HarvestEnergy));
    }

    /// <summary>体力活的精力折扣在力量是 0 时是多少：少扣的那一份占照表那个数的比例，0.2 就是少扣两成。在 0 到 1 之间，不含 1。</summary>
    public required double PhysicalDiscountBase
    {
        get;
        init => field = Fraction(value, nameof(PhysicalDiscountBase));
    }

    /// <summary>每点力量让体力活的精力折扣多多少，不得为负。</summary>
    public required double PhysicalDiscountPerStrength
    {
        get;
        init => field = value >= 0 && double.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(
                nameof(PhysicalDiscountPerStrength), $"{ContentPath} 的 PhysicalDiscountPerStrength 不得为负，实际 {value}");
    }

    /// <summary>体力活的精力折扣最多到多少。在 0 到 1 之间，不含 1。</summary>
    public required double PhysicalDiscountMax
    {
        get;
        init => field = Fraction(value, nameof(PhysicalDiscountMax));
    }

    /// <summary>这个人的精力上限：体质给的那一项，昨晚熬了夜再压低熬夜那一项，最少 0。别的几项还没有，记作 0。</summary>
    /// <param name="attributes">他的四项属性。</param>
    /// <param name="upLateLastNight">他昨晚熬了夜没有。</param>
    public int CapOf(CharacterAttributes attributes, bool upLateLastNight)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        var fromConstitution = checked(CapBase + (CapPerConstitution * attributes.Constitution));
        return Math.Max(0, fromConstitution - (upLateLastNight ? LateNightCapCut : 0));
    }

    /// <summary>
    /// 主角亲自干这一样地里的活扣几点精力：照表；体力活按力量少扣，四舍五入，至少扣 1 点（<see cref="PlotWorks.IsPhysical"/>）；
    /// 清枯株不扣（工作区根 desc/经营规则.md 的「开荒与种植」）。
    /// </summary>
    /// <param name="work">干的是哪一样。</param>
    /// <param name="attributes">干活那个人的四项属性。</param>
    public int WorkCostOf(PlotWork work, CharacterAttributes attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        var listed = work switch
        {
            PlotWork.Clear => ClearEnergy,
            PlotWork.Till => TillEnergy,
            PlotWork.Plant => PlantEnergy,
            PlotWork.Water => WaterEnergy,
            PlotWork.Harvest => HarvestEnergy,
            PlotWork.ClearWithered => 0,
            _ => throw new ArgumentOutOfRangeException(nameof(work), work, "地里的活多了一样，这里没有给它扣几点"),
        };
        if (!work.IsPhysical())
        {
            return listed;
        }

        var discounted = listed * (1 - PhysicalDiscountOf(attributes.Strength));
        return Math.Max(1, (int)Math.Round(discounted, MidpointRounding.AwayFromZero));
    }

    /// <summary>体力活的精力折扣：底数加上每点力量给的乘力量，到上界为止（工作区根 desc/各类公式计算.md 的「精力」）。</summary>
    public double PhysicalDiscountOf(int strength)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(strength);
        return Math.Min(PhysicalDiscountMax, PhysicalDiscountBase + (PhysicalDiscountPerStrength * strength));
    }

    public static EnergyConfig Parse(string json) => ContentJson.Parse<EnergyConfig>(json, ContentPath);

    /// <summary>从内容目录里读这一份。缺了这一份当场抛。</summary>
    public static EnergyConfig Load(ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.Resolve("config").TryGetValue(ContentPath, out var entry)
            ? Parse(entry.Text)
            : throw new FileNotFoundException($"缺少 {ContentPath}");
    }

    private static int NotNegative(int value, string name) =>
        value >= 0 ? value : throw new ArgumentOutOfRangeException(name, $"{ContentPath} 的 {name} 不得为负，实际 {value}");

    private static int AtLeastOne(int value, string name) =>
        value >= 1 ? value : throw new ArgumentOutOfRangeException(name, $"{ContentPath} 的 {name} 至少 1，实际 {value}");

    private static double Fraction(double value, string name) =>
        value is >= 0 and < 1
            ? value
            : throw new ArgumentOutOfRangeException(name, $"{ContentPath} 的 {name} 要在 0 到 1 之间、不含 1，实际 {value}");
}
