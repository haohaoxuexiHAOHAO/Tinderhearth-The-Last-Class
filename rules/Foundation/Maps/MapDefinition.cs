using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;

namespace Tinderhearth.Rules.Foundation.Maps;

/// <summary>一张能走动的图：基地，或城区里的一片。它叫什么、场景在哪、有哪几条出口、每条通向哪张图的哪条出口。</summary>
/// <remarks>
/// 哪张图挨着哪张图是一张表，写在数据文件里（代码仓 data/maps/ 下一张图一份，设计仓 decisions/ADR-0022-内容清单的家是数据文件.md）；
/// 出口摆在哪、多宽、人到那边站在哪由作者在场景里摆。两边按出口的名字对上：场景里那个出口节点叫什么，这里的 Id 就写什么，
/// 对不上的由 <see cref="MapSceneCheck"/> 一次列全。每一格都用 <c>required</c>，缺了载入被拒，并点名哪一份、哪一格。
/// </remarks>
public sealed record MapDefinition
{
    public const string ContentDirectory = "maps";

    /// <summary>稳定标识，出口按它指这张图，场景里那张图的节点也写它。</summary>
    public required string Id
    {
        get;
        init => field = string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("图的 Id 不得为空", nameof(Id))
            : value;
    }

    /// <summary>这张图叫什么，文本表里的键。走近通向它的出口时写的就是这个名字。</summary>
    public required string NameKey
    {
        get;
        init => field = TextKey.Require(value, $"图的 {nameof(NameKey)}");
    }

    /// <summary>这张图的场景，<c>res://</c> 开头、<c>.tscn</c> 结尾。走进这张图时照它载入。</summary>
    public required string Scene
    {
        get;
        init => field = value is not null
            && value.StartsWith("res://", StringComparison.Ordinal)
            && value.EndsWith(".tscn", StringComparison.Ordinal)
            ? value
            : throw new ArgumentException($"图的 {nameof(Scene)} 要写成 res://…/…tscn 那样的场景路径，实际「{value}」", nameof(Scene));
    }

    /// <summary>是不是基地：离开时整张摘下留着、回来挂回去，地、背包、日期与没存档的改动都还在。全库正好一张。</summary>
    /// <remarks>别的图上没有要留的东西，进来时载入、离开时释放；留着它们只是白占内存。</remarks>
    public required bool Home { get; init; }

    /// <summary>这张图的出口，至少一条：一条都没有的图，走进去就出不来。</summary>
    public required IReadOnlyList<MapExitLink> Exits
    {
        get;
        init => field = value is { Count: > 0 } && value.All(e => e is not null)
            ? value
            : throw new ArgumentException($"图的 {nameof(Exits)} 至少要有一条，也不许有空的一条", nameof(Exits));
    }

    /// <summary>这张图上叫这个名字的那条出口；没有为 <c>null</c>。</summary>
    public MapExitLink? ExitOf(string exitId) => Exits.FirstOrDefault(e => e.Id == exitId);

    public static MapDefinition Parse(string json, string whatForDiagnostics) => ContentJson.Parse<MapDefinition>(json, whatForDiagnostics);
}

/// <summary>一条出口通向哪：哪张图的哪条出口。人从这里出去，就站到那条出口那边的到达点上。</summary>
public sealed record MapExitLink
{
    /// <summary>这条出口叫什么，与场景里那个出口节点同名。</summary>
    public required string Id
    {
        get;
        init => field = NonEmpty(value, nameof(Id));
    }

    /// <summary>通向哪张图：那张图的标识。</summary>
    public required string ToMap
    {
        get;
        init => field = NonEmpty(value, nameof(ToMap));
    }

    /// <summary>到了那张图从哪条出口进来：那条出口的名字。人站到它的到达点上、脸朝图里。</summary>
    public required string ToExit
    {
        get;
        init => field = NonEmpty(value, nameof(ToExit));
    }

    private static string NonEmpty(string value, string field) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException($"出口的 {field} 不得为空", field)
            : value;
}
