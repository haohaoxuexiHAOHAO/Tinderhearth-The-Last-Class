using Tinderhearth.Rules.Foundation.Content;

namespace Tinderhearth.Rules.Combat;

/// <summary>一块战斗区域：标识与它的场景。委托模板按标识指它，出发时照场景载入。</summary>
/// <remarks>
/// 一块区域一份数据（代码仓 <c>data/battle_areas/</c>），与出口表同一个理由：场景之间按路径找，不在场景里互相拖成导出，免得绕成一个圈。
/// 区域里入口在哪、我方站哪几格、敌人站哪、哪几个是要清的目标由作者在 Godot 里摆，进去之前由引擎那一侧核。
/// </remarks>
public sealed record BattleAreaDefinition
{
    public const string ContentDirectory = "battle_areas";

    /// <summary>稳定标识，委托模板的 <c>battleAreaId</c> 指它。</summary>
    public required string Id
    {
        get;
        init => field = string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("一块战斗区域的 Id 不得为空", nameof(Id))
            : value;
    }

    /// <summary>这块区域的场景，写成 <c>res://…/….tscn</c>。</summary>
    public required string Scene
    {
        get;
        init => field = value is not null && value.StartsWith("res://", StringComparison.Ordinal)
            && value.EndsWith(".tscn", StringComparison.Ordinal)
            ? value
            : throw new ArgumentException($"战斗区域的 Scene 要写成 res://…/….tscn，实际「{value}」", nameof(Scene));
    }

    public static BattleAreaDefinition Parse(string json, string whatForDiagnostics) =>
        ContentJson.Parse<BattleAreaDefinition>(json, whatForDiagnostics);
}

/// <summary>全部战斗区域，按标识取；读进来时与委托模板核过：每一份模板指的区域都在册。</summary>
public sealed class BattleAreas
{
    private BattleAreas(IReadOnlyDictionary<string, BattleAreaDefinition> areas) => Areas = areas;

    /// <summary>全部战斗区域，按标识取。</summary>
    public IReadOnlyDictionary<string, BattleAreaDefinition> Areas { get; }

    /// <summary>按标识取一块；不在册就抛。载入时核过模板指的都在册。</summary>
    public BattleAreaDefinition AreaOf(string id) =>
        Areas.TryGetValue(id, out var area)
            ? area
            : throw new InvalidOperationException($"战斗区域「{id}」不在 {BattleAreaDefinition.ContentDirectory}/ 里");

    /// <summary>从内容目录里读全部战斗区域，再与委托模板核一遍。</summary>
    public static BattleAreas Load(ContentCatalog catalog, CommissionContent commissions)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var areas = catalog.ResolveById(
            BattleAreaDefinition.ContentDirectory, e => BattleAreaDefinition.Parse(e.Text, e.RelativePath), a => a.Id);
        return Build(areas, commissions);
    }

    /// <summary>从已经读出来的区域建一份；对不上的一次全报。</summary>
    public static BattleAreas Build(IReadOnlyDictionary<string, BattleAreaDefinition> areas, CommissionContent commissions)
    {
        ArgumentNullException.ThrowIfNull(areas);
        ArgumentNullException.ThrowIfNull(commissions);

        var problems = new List<string>();
        foreach (var template in commissions.Templates.Values.OrderBy(t => t.Id, StringComparer.Ordinal)
            .Where(t => !areas.ContainsKey(t.BattleAreaId)))
        {
            problems.Add($"委托模板「{template.Id}」的战斗区域「{template.BattleAreaId}」不在 {BattleAreaDefinition.ContentDirectory}/ 里");
        }

        problems.AddRange(areas.Values.GroupBy(a => a.Scene, StringComparer.Ordinal).Where(g => g.Count() > 1)
            .Select(g => $"战斗区域 {string.Join("、", g.Select(a => $"「{a.Id}」"))} 用的是同一个场景 {g.Key}"));

        return problems.Count == 0
            ? new BattleAreas(areas)
            : throw new InvalidDataException($"战斗区域有 {problems.Count} 处对不上：\n{string.Join("\n", problems)}");
    }
}
