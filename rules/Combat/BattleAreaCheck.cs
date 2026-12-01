using Tinderhearth.Rules.Foundation.Actors;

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

/// <summary>一块战斗区域装不装得下这一趟：入口、我方的格子、要清的目标、带去的人。不对的一次列全。</summary>
/// <remarks>
/// 出征过加载页进战斗区域，一进去就开打（工作区根 desc/战斗规则.md 的「准备页」与「战斗区域」）；清理区域要清的是指定的目标，
/// 不是全部敌人（同一份的「完成标准」）。所以一块区域要有入口那一格、够这一条最多带的人站的我方格子、至少一个要清的目标。
/// 场景里只摆敌人：我方是出征带来的，照准备页上的先后站上我方那几格，所以带去的每个人还要有自己那一份站位场景与小头像。
///
/// 出发那一下、挂上之前判，判不过就不出发，那一条留在板上。挂上之后才判得了的几样（站位落没落在地面上这一类）照旧由
/// <see cref="BattleRoom"/> 判。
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
}
