using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Combat;

/// <summary>战斗区域里摆的一个站位：节点名、站的是谁、哪一边、是不是要清的目标。</summary>
/// <param name="Name">场景里那个节点的名字，报错时点它。</param>
/// <param name="CharacterId">站在这里的是谁。</param>
/// <param name="Side">站在哪一边。</param>
/// <param name="Target">是不是这条委托要清的目标。</param>
public sealed record AreaSpot(string Name, string CharacterId, CombatSide Side, bool Target);

/// <summary>一块战斗区域里作者摆的那几样，引擎那一侧从还没挂上的场景里读出来交过来。</summary>
/// <param name="HasEntrance">入口那一格接上没有。</param>
/// <param name="AllyCells">我方的格子有几格；那个节点没接上是 <c>null</c>。</param>
/// <param name="Spots">区域里摆的站位。</param>
/// <param name="HeadIcons">区域里配了小头像的角色。</param>
public sealed record BattleAreaLayout(bool HasEntrance, int? AllyCells, IReadOnlyList<AreaSpot> Spots, IReadOnlySet<string> HeadIcons);

/// <summary>一块战斗区域的格子那一层：地面、墙，站位、入口与我方那几格各落在哪一格。引擎那一侧从还没挂上的场景里算出来。</summary>
/// <param name="Floor">地面那几格。</param>
/// <param name="Walls">墙那几格。</param>
/// <param name="SpotCells">每个站位落在哪一格，与 <see cref="BattleAreaLayout.Spots"/> 一一对应。</param>
/// <param name="Entrance">入口落在哪一格；没接上是 <c>null</c>。</param>
/// <param name="AllyCells">我方那几格，照场景里的先后：带去的人照准备页上的先后一人一格站上去。</param>
public sealed record BattleAreaCells(
    IReadOnlySet<GridCell> Floor,
    IReadOnlySet<GridCell> Walls,
    IReadOnlyList<GridCell> SpotCells,
    GridCell? Entrance,
    IReadOnlyList<GridCell> AllyCells);

/// <summary>一块战斗区域装不装得下这一趟：入口、我方的格子、要清的目标、带去的人。不对的一次列全。</summary>
/// <remarks>
/// 出征过加载页进战斗区域，一进去就开打（工作区根 desc/战斗规则.md 的「准备页」与「战斗区域」）；清理区域要清的是指定的目标，
/// 不是全部敌人（同一份的「完成标准」）。所以一块区域要有入口那一格、够这一条最多带的人站的我方格子、至少一个要清的目标。
/// 场景里只摆敌人：我方是出征带来的，照准备页上的先后站上我方那几格，所以带去的每个人还要有自己那一份站位场景与小头像。
///
/// 出发那一下、挂上之前判，判不过就不出发，那一条留在板上。照格子判的那几样（站位与入口落没落在地面上、入口那一格站没站敌人、
/// 我方那一份站位场景勾没勾目标）也在这一下判（<see cref="RoomProblems"/>），判的就是挂上之后 <see cref="BattleRoom"/> 那一套：
/// 挂上之后才发现的话，那一条已经离开委托板、记下今天出过征，讨伐却开不了打。
/// </remarks>
public static class BattleAreaCheck
{
    /// <summary>每个角色在战斗里那一份站位场景放在哪：这一层下面一个角色一份，文件名就是角色的标识。</summary>
    public const string ActorDirectory = "res://scenes/battle/actors";

    /// <summary>一个角色那一份站位场景的路径。</summary>
    public static string ActorSceneOf(string characterId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(characterId);
        return $"{ActorDirectory}/{characterId}.tscn";
    }

    /// <summary>不对的地方，一行一处；全对是空的。</summary>
    /// <param name="area">那一块区域里摆的。</param>
    /// <param name="maxParty">这一条委托最多带几人：我方的格子要至少这么多。</param>
    /// <param name="party">这一趟带的人，照准备页上的先后。</param>
    /// <param name="sceneExists">工程里有没有这个场景，按 <c>res://</c> 路径问。</param>
    public static IReadOnlyList<string> Problems(BattleAreaLayout area, int maxParty, IReadOnlyList<string> party, Func<string, bool> sceneExists)
    {
        ArgumentNullException.ThrowIfNull(area);
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(sceneExists);

        var problems = new List<string>();
        if (!area.HasEntrance)
        {
            problems.Add("入口没接上 —— 场景根的 Entrance 要接一个 Marker2D，摆在入口那一格的脚底");
        }

        if (area.AllyCells is not { } cells)
        {
            problems.Add("我方的格子没接上 —— 场景根的 AllyCells 要接一个节点，下面一格一个 Marker2D，摆在那一格的脚底");
        }
        else if (cells < maxParty)
        {
            problems.Add($"我方的格子只有 {cells} 格，这一条最多带 {maxParty} 人 —— AllyCells 下面要至少 {maxParty} 个 Marker2D");
        }

        foreach (var spot in area.Spots.Where(s => s.Side != CombatSide.Enemy))
        {
            problems.Add($"站位「{spot.Name}」不是敌方的 —— 战斗区域里只摆敌人，我方是出征带来的，站在 AllyCells 那几格上");
        }

        if (!area.Spots.Any(s => s.Side == CombatSide.Enemy && s.Target))
        {
            problems.Add("一个要清的目标都没有 —— 敌方站位里至少一个要勾上 Target");
        }

        foreach (var id in party.Where(id => !sceneExists(ActorSceneOf(id))))
        {
            problems.Add($"带去的「{id}」没有战斗里那一份站位场景 —— 要有 {ActorSceneOf(id)}");
        }

        foreach (var id in party.Where(id => !area.HeadIcons.Contains(id)))
        {
            problems.Add($"带去的「{id}」在这块区域里没有小头像 —— 场景根的 Head Icons 里给他添一份（还没画的勾「暂无」）");
        }

        return problems;
    }

    /// <summary>
    /// 照格子判的那几样：带去的人照准备页上的先后站上我方那几格，再拿挂上之后的那一套（<see cref="BattleRoom.Problems"/>）判一遍。
    /// 一行一处；全对是空的。
    /// </summary>
    /// <remarks>
    /// <see cref="Problems"/> 不全对时这里不判，返回空的：没有入口、我方的格子不够、带去的人缺站位场景时，人站不上去，
    /// 格子那一层算不出来；两边都报的话，同一件事会报成两行。所以先把那几样改对，这几样才报得出来。
    /// </remarks>
    /// <param name="area">那一块区域里摆的。</param>
    /// <param name="cells">那一块区域的格子那一层。</param>
    /// <param name="maxParty">这一条委托最多带几人。</param>
    /// <param name="party">这一趟带的人，照准备页上的先后。</param>
    /// <param name="sceneExists">工程里有没有这个场景，按 <c>res://</c> 路径问。</param>
    /// <param name="actorIsTarget">带去的这个人，他那一份站位场景勾没勾 Target。</param>
    /// <param name="characters">角色定义，站位按标识指它们。</param>
    public static IReadOnlyList<string> RoomProblems(
        BattleAreaLayout area,
        BattleAreaCells cells,
        int maxParty,
        IReadOnlyList<string> party,
        Func<string, bool> sceneExists,
        Func<string, bool> actorIsTarget,
        IReadOnlyDictionary<string, CharacterDefinition> characters)
    {
        ArgumentNullException.ThrowIfNull(area);
        ArgumentNullException.ThrowIfNull(cells);
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(actorIsTarget);
        ArgumentNullException.ThrowIfNull(characters);
        if (Problems(area, maxParty, party, sceneExists).Count > 0 || cells.Entrance is null || cells.AllyCells.Count < party.Count)
        {
            return [];
        }

        if (cells.SpotCells.Count != area.Spots.Count)
        {
            throw new ArgumentException($"站位 {area.Spots.Count} 个，算出来的格子却有 {cells.SpotCells.Count} 个，两边要一一对应", nameof(cells));
        }

        // 与挂上时同一个摆法：带去的人排在最前面，敏捷一样时先动；场景里摆的敌人跟在后面。
        List<StartingPosition> positions =
        [
            .. party.Select((id, i) => new StartingPosition(cells.AllyCells[i], id, CombatSide.Ally, actorIsTarget(id))),
            .. area.Spots.Select((spot, i) => new StartingPosition(cells.SpotCells[i], spot.CharacterId, spot.Side, spot.Target)),
        ];
        return BattleRoom.Problems(cells.Floor, cells.Walls, positions, characters, cells.Entrance);
    }
}
