using Tinderhearth.Rules.Foundation.Content;

namespace Tinderhearth.Rules.Foundation.Maps;

/// <summary>
/// 在城区里走动与换图那一份配置（代码仓 <c>data/config/maps.json</c>）：朝出口推多久才换图、出征的加载页至少停多久、
/// 出征打输了黑屏停多久。
/// </summary>
/// <remarks>每一格都用 <c>required</c>：缺了载入被拒，不拿 0 悄悄顶上。</remarks>
public sealed record MapConfig
{
    public const string ContentPath = "config/maps.json";

    /// <summary>朝出口一直推着走多少秒才换图，要为正。</summary>
    /// <remarks>约半秒照工作区根 desc/经营规则.md 的「在城区里走动」；它是手感量，作者实机再调。</remarks>
    public required double ExitHoldSeconds
    {
        get;
        init => field = value > 0 && double.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(ExitHoldSeconds), $"{ContentPath} 的 ExitHoldSeconds 要为正，实际 {value}");
    }

    /// <summary>加载页至少停多少秒，要为正：出发进战斗区域、回家各过一张，免得一闪而过。</summary>
    /// <remarks>工作区根 desc/战斗规则.md 的「准备页」写的是过加载页；停多久是手感量，作者实机再调。</remarks>
    public required double LoadingMinSeconds
    {
        get;
        init => field = value > 0 && double.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(LoadingMinSeconds), $"{ContentPath} 的 LoadingMinSeconds 要为正，实际 {value}");
    }

    /// <summary>出征打输了先黑屏停多少秒，再弹收场那个窗，要为正。撤出关卡不黑屏。</summary>
    /// <remarks>工作区根 desc/战斗规则.md 的「委托失败」写的是短暂黑屏；停多久是手感量，作者实机再调。</remarks>
    public required double DefeatBlackoutSeconds
    {
        get;
        init => field = value > 0 && double.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(
                nameof(DefeatBlackoutSeconds), $"{ContentPath} 的 DefeatBlackoutSeconds 要为正，实际 {value}");
    }

    public static MapConfig Parse(string json) => ContentJson.Parse<MapConfig>(json, ContentPath);

    /// <summary>从内容目录里读这一份。缺了这一份当场抛。</summary>
    public static MapConfig Load(ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.Resolve("config").TryGetValue(ContentPath, out var entry)
            ? Parse(entry.Text)
            : throw new FileNotFoundException($"缺少 {ContentPath}");
    }
}
