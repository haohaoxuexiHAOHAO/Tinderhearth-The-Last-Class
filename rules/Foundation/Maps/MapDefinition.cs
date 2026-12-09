using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;

namespace Tinderhearth.Rules.Foundation.Maps;

/// <summary>一张能走动的图：基地、城区里的一片，或一栋房子里面。它叫什么、场景在哪、有哪几条出口与哪几扇门、各通向哪。</summary>
/// <remarks>
/// 哪张图挨着哪张图是一张表，写在数据文件里（代码仓 data/maps/ 下一张图一份，设计仓 decisions/ADR-0022-内容清单的家是数据文件.md）；
/// 出口与门摆在哪、多大、人到那边站在哪由作者在场景里摆。两边按名字对上：场景里那个出口或门的节点叫什么，这里的 Id 就写什么，
/// 对不上的由 <see cref="MapSceneCheck"/> 一次列全。门也写在这张表里、不在场景里互相拖：两个场景互相引用，载入一个先要载入另一个。
/// 每一格都用 <c>required</c>，缺了载入被拒，并点名哪一份、哪一格。
/// </remarks>
public sealed record MapDefinition
{
    public const string ContentDirectory = "maps";

    /// <summary>稳定标识，出口与门按它指这张图。</summary>
    public required string Id
    {
        get;
        init => field = string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("图的 Id 不得为空", nameof(Id))
            : value;
    }

    /// <summary>这张图叫什么，文本表里的键。出口旁那一行与门的按键提示里填的都是这个名字。</summary>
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

    /// <summary>这张图是一片区域，还是一栋建筑里面。门的按键提示照两边各是哪一种写进入、离开还是前往。</summary>
    public required MapKind Kind
    {
        get;
        init => field = Enum.IsDefined(value)
            ? value
            : throw new ArgumentOutOfRangeException(
                nameof(Kind), $"图的 {nameof(Kind)} 认不出：{value}（只有 {string.Join("、", Enum.GetNames<MapKind>())}）");
    }

    /// <summary>是不是基地：离开时整张摘下留着、回来挂回去，地、背包、日期与没存档的改动都还在。全库正好一张。</summary>
    /// <remarks>别的图上没有要留的东西，进来时载入、离开时释放；留着它们只是白占内存。</remarks>
    public required bool Home { get; init; }

    /// <summary>这张图边上的出口：朝那一向推着走够了换图。可以一条都没有（房子里面只有门），出口与门合起来至少要有一个。</summary>
    public required IReadOnlyList<MapExitLink> Exits
    {
        get;
        init => field = value is not null && value.All(e => e is not null)
            ? value
            : throw new ArgumentException($"图的 {nameof(Exits)} 不许缺，也不许有空的一条", nameof(Exits));
    }

    /// <summary>这张图上的门：站在门口点一下就换图。可以一扇都没有。</summary>
    public required IReadOnlyList<MapDoorLink> Doors
    {
        get;
        init => field = value is not null && value.All(d => d is not null)
            ? value
            : throw new ArgumentException($"图的 {nameof(Doors)} 不许缺，也不许有空的一扇", nameof(Doors));
    }

    /// <summary>这张图上叫这个名字的那条出口；没有为 <c>null</c>。</summary>
    public MapExitLink? ExitOf(string exitId) => Exits.FirstOrDefault(e => e.Id == exitId);

    /// <summary>这张图上叫这个名字的那扇门；没有为 <c>null</c>。</summary>
    public MapDoorLink? DoorOf(string doorId) => Doors.FirstOrDefault(d => d.Id == doorId);

    public static MapDefinition Parse(string json, string whatForDiagnostics) => ContentJson.Parse<MapDefinition>(json, whatForDiagnostics);
}

/// <summary>一条出口通向哪：哪张图的哪条出口。人从这里出去，就站到那条出口那边的到达点上。</summary>
public sealed record MapExitLink
{
    /// <summary>这条出口叫什么，与场景里那个出口节点同名。</summary>
    public required string Id
    {
        get;
        init => field = MapLinks.NonEmpty(value, "出口", nameof(Id));
    }

    /// <summary>通向哪张图：那张图的标识。</summary>
    public required string ToMap
    {
        get;
        init => field = MapLinks.NonEmpty(value, "出口", nameof(ToMap));
    }

    /// <summary>到了那张图从哪条出口进来：那条出口的名字。人站到它的到达点上、脸朝图里。</summary>
    public required string ToExit
    {
        get;
        init => field = MapLinks.NonEmpty(value, "出口", nameof(ToExit));
    }

    /// <summary>从这条出口出去走的那一趟。</summary>
    public MapRoute Route => new(ToMap, ToExit, PassageKind.Exit);
}

/// <summary>一扇门通向哪：哪张图的哪扇门。人从这里进出，就站到那扇门那边的到达点上。</summary>
public sealed record MapDoorLink
{
    /// <summary>这扇门叫什么，与场景里那个门节点同名。</summary>
    public required string Id
    {
        get;
        init => field = MapLinks.NonEmpty(value, "门", nameof(Id));
    }

    /// <summary>通向哪张图：那张图的标识。</summary>
    public required string ToMap
    {
        get;
        init => field = MapLinks.NonEmpty(value, "门", nameof(ToMap));
    }

    /// <summary>到了那张图从哪扇门进来：那扇门的名字。人站到它的到达点上、脸朝那扇门声明的方向。</summary>
    public required string ToDoor
    {
        get;
        init => field = MapLinks.NonEmpty(value, "门", nameof(ToDoor));
    }

    /// <summary>从这扇门进出走的那一趟。</summary>
    public MapRoute Route => new(ToMap, ToDoor, PassageKind.Door);
}

/// <summary>出口与门那几格共用的核对。</summary>
internal static class MapLinks
{
    public static string NonEmpty(string value, string what, string field) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException($"{what}的 {field} 不得为空", field)
            : value;
}
