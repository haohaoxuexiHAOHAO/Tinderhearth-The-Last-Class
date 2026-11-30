using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>精力那一份配置（代码仓 <c>data/config/energy.json</c>）：精力上限里体质给的那一项怎么算。</summary>
/// <remarks>
/// 精力上限 = 体质给的初始值 + 吃饭 + 住宿等级 + 健康状态 + 营养不良 + 熬夜 + 经营天赋（工作区根 desc/各类公式计算.md 的「精力」）。
/// 后面几项还没有，记作 0，所以现在上限就是体质那一项；那几项各归各的，上限那一行归设计仓台账 GP-30。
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
        init => field = value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(CapPerConstitution), $"{ContentPath} 的 CapPerConstitution 不得为负，实际 {value}");
    }

    /// <summary>这个人的精力上限：底数加上每点体质给的乘体质。别的几项还没有，记作 0。</summary>
    public int CapOf(CharacterAttributes attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        return checked(CapBase + (CapPerConstitution * attributes.Constitution));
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
}
