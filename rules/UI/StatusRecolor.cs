using Tinderhearth.Rules.Foundation.Content;

namespace Tinderhearth.Rules.UI;

/// <summary>对照表的一行：色板里的一个颜色，挂着寒冷、诅咒时各换成哪一个，都写色板里那一项的名字。</summary>
/// <param name="From">原来的那一个。</param>
/// <param name="Chill">挂着寒冷时换成的冷色。</param>
/// <param name="Cursed">挂着诅咒时换成的紫色。</param>
public sealed record StatusRecolorRow(string From, string Chill, string Cursed);

/// <summary>
/// 寒冷、诅咒让整个人换色的那一张对照表：他身上每个颜色照表换成色板里对应的冷色、紫色，不出色板以外的颜色
/// （工作区根 desc/战斗规则.md 的「状态在身上的样子」）。一个颜色一行，表在 <see cref="ContentPath"/>。
/// </summary>
/// <remarks>
/// 起步的那一格由代码仓 tools/status_recolor.py 配：寒冷配到冷色那几条里明暗最近的一档，诅咒配到紫色那几条里明暗最近的一档，
/// 描边那两档不换，轮廓照旧；作者看了哪格不顺眼改哪格，色板多了颜色重跑一次只补新的那几行。两样都挂着时照寒冷。
/// 照颜色的值换，所以色板里两项不许同一个值（色板自己的测试判）。
/// </remarks>
public sealed class StatusRecolor
{
    /// <summary>那张表在内容里的路径。</summary>
    public const string ContentPath = "config/status_recolor.json";

    /// <summary>寒冷。</summary>
    public const string Chill = "chill";

    /// <summary>诅咒。</summary>
    public const string Cursed = "cursed";

    private readonly Dictionary<string, IReadOnlyDictionary<PixelColor, PixelColor>> _maps;

    private StatusRecolor(Dictionary<string, IReadOnlyDictionary<PixelColor, PixelColor>> maps)
    {
        _maps = maps;
    }

    /// <summary>换色的那几种状态，照先后：两样都挂着时照前面那一个。</summary>
    public static IReadOnlyList<string> Statuses { get; } = [Chill, Cursed];

    /// <summary>读那张表并核：每一格的名字都在色板里，一个颜色只有一行；不对的一次全报。</summary>
    /// <param name="json">表的原文。</param>
    /// <param name="palette">色板：项名与颜色。</param>
    public static StatusRecolor Parse(string json, IReadOnlyDictionary<string, PixelColor> palette)
    {
        ArgumentNullException.ThrowIfNull(palette);
        var table = ContentJson.Parse<Table>(json, ContentPath);
        var problems = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var chill = new Dictionary<PixelColor, PixelColor>();
        var cursed = new Dictionary<PixelColor, PixelColor>();
        foreach (var (row, index) in (table.Rows ?? []).Select((row, index) => (row, index)))
        {
            string[] names = [row.From, row.Chill, row.Cursed];
            var unknown = names.Where(name => !palette.ContainsKey(name ?? "")).ToList();
            if (unknown.Count > 0)
            {
                problems.Add($"{ContentPath} 第 {index + 1} 行写的「{string.Join("」「", unknown)}」不在色板里");
                continue;
            }

            if (!seen.Add(row.From))
            {
                problems.Add($"{ContentPath} 里「{row.From}」写了不止一行");
                continue;
            }

            chill[palette[row.From]] = palette[row.Chill];
            cursed[palette[row.From]] = palette[row.Cursed];
        }

        return problems.Count == 0
            ? new StatusRecolor(new Dictionary<string, IReadOnlyDictionary<PixelColor, PixelColor>>(StringComparer.Ordinal)
            {
                [Chill] = chill,
                [Cursed] = cursed,
            })
            : throw new InvalidDataException($"{ContentPath} 有 {problems.Count} 处不对：\n{string.Join("\n", problems)}");
    }

    /// <summary>从内容里读那张表；缺了当场报错。</summary>
    public static StatusRecolor Load(ContentCatalog catalog, IReadOnlyDictionary<string, PixelColor> palette)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.Resolve("config").TryGetValue(ContentPath, out var entry)
            ? Parse(entry.Text, palette)
            : throw new FileNotFoundException($"缺少 {ContentPath}：寒冷、诅咒换色的那张对照表，跑 python tools/status_recolor.py 写出来");
    }

    /// <summary>挂着这几种时照哪一种换色：寒冷优先，两样都没挂是 <c>null</c>。</summary>
    public static string? Which(IEnumerable<string> held)
    {
        ArgumentNullException.ThrowIfNull(held);
        var set = held.ToHashSet(StringComparer.Ordinal);
        return Statuses.FirstOrDefault(set.Contains);
    }

    /// <summary>这一种换色照的那一份：原来的颜色换成哪一个。</summary>
    public IReadOnlyDictionary<PixelColor, PixelColor> MapFor(string statusId) =>
        _maps.TryGetValue(statusId, out var map)
            ? map
            : throw new ArgumentOutOfRangeException(nameof(statusId), statusId, "只有寒冷、诅咒换色");

    /// <summary>这几个颜色里表里没有那一行的，照先后、不重复：一张图用到的颜色都要有一行。</summary>
    public IReadOnlyList<PixelColor> Missing(IEnumerable<PixelColor> used)
    {
        ArgumentNullException.ThrowIfNull(used);
        return [.. used.Distinct().Where(color => !_maps[Chill].ContainsKey(color))];
    }

    private sealed record Table(IReadOnlyList<StatusRecolorRow>? Rows);
}
