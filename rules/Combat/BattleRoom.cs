using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Combat;

/// <summary>一场讨伐开打时，谁站在哪一格、是哪一边的、是不是要清的目标、带的是哪一个兵器攻击。</summary>
/// <param name="Cell">站在哪一格。</param>
/// <param name="CharacterId">站的是谁，指一份角色定义。</param>
/// <param name="Side">站在哪一边：我方或敌方。</param>
/// <param name="Target">是不是这条委托要清的目标：只有敌人能是。讨伐那一间屋里谁都不是。</param>
/// <param name="BasicAttackId">
/// 这一趟带的兵器攻击：出征带来的人在准备页上挑的那一个，开打时就是他的普通攻击。不给就用角色定义上写的那一个；
/// 出征前换得了的只有主角和学生（工作区根 desc/技能.md 的「基础技能」），所以敌人与场景里摆的友军都不给，敌人给了开打被拒。
/// </param>
/// <param name="Statuses">
/// 开打时他身上已经挂着的状态：作者在讨伐那一间屋里给站着的人配，用来看状态的效果与样子。开打那一刻挂上，不记日志，
/// 没有施加的人。只收按层数记的那几个（<see cref="CombatStatusIds.Stacking"/>），别的摆进来被拒。不给就是一样都没挂。
/// </param>
public sealed record StartingPosition(
    GridCell Cell,
    string CharacterId,
    CombatSide Side,
    bool Target = false,
    string? BasicAttackId = null,
    IReadOnlyList<StatusApplication>? Statuses = null);

/// <summary>一场讨伐打的那一间屋：哪几格是地面、哪几格是墙，谁站在哪；战斗区域还有入口那一格与要清的目标。</summary>
/// <remarks>
/// 屋子由作者在 Godot 里摆，这里只收摆好的结果，并在载入时一次全报摆错的地方，点名是哪一格。地面以外的格子
/// （墙与屋子外面）都走不进去。站位的先后就是场景里的先后：敏捷一样时按它排（工作区根 desc/战斗规则.md 的「轮与回合」）。
///
/// 我方要有烬、而且只有一个，因为我方阶段永远是他第一个动；还要至少一名学生，因为学生全部倒下判失败
/// （工作区根 desc/战斗规则.md 的「失败判定」），一名学生都没有的屋子开打就是一个说不通的局面。
///
/// 出征进的战斗区域有入口那一格，也有要清的目标，两样要么都有、要么都没有：清理区域清掉指定的目标才算达成，
/// 达成之后要走回入口撤离（同一份的「完成标准」与「撤离与退出」）。有目标没入口，清完了走不出去；有入口没目标，
/// 撤离永远算撤出关卡。入口那一格开打时不站敌人：入口附近不放敌人（同一份的「地图怎么拼」）。
/// </remarks>
public sealed class BattleRoom
{
    private BattleRoom(
        IReadOnlySet<GridCell> floor, IReadOnlySet<GridCell> walls, IReadOnlyList<StartingPosition> positions, GridCell? entrance)
    {
        Floor = floor;
        Walls = walls;
        Positions = positions;
        Entrance = entrance;
    }

    /// <summary>走得进去的格子。</summary>
    public IReadOnlySet<GridCell> Floor { get; }

    /// <summary>墙。只用来画；走不走得进去只看 <see cref="Floor"/>。</summary>
    public IReadOnlySet<GridCell> Walls { get; }

    /// <summary>开打时谁站在哪，照场景里的先后。</summary>
    public IReadOnlyList<StartingPosition> Positions { get; }

    /// <summary>入口那一格：主角站在这里撤离。出征进的战斗区域才有；讨伐那一间屋没有，是 <c>null</c>。</summary>
    public GridCell? Entrance { get; }

    /// <summary>有没有要清的目标：有的话清完不结束，走回入口撤离；没有的话敌人全部死亡就判胜利。</summary>
    public bool HasObjective => Entrance is not null;

    /// <summary>这一格是不是地面。</summary>
    public bool IsFloor(GridCell cell) => Floor.Contains(cell);

    /// <summary>核摆好的那一间屋；摆错的地方一次全报，一行一处。</summary>
    /// <param name="floor">地面那几格。</param>
    /// <param name="walls">墙那几格。</param>
    /// <param name="positions">站位，照场景里的先后。</param>
    /// <param name="characters">角色定义，站位按标识指它们。</param>
    /// <param name="entrance">入口那一格；讨伐那一间屋不给。</param>
    public static BattleRoom Create(
        IEnumerable<GridCell> floor,
        IEnumerable<GridCell> walls,
        IEnumerable<StartingPosition> positions,
        IReadOnlyDictionary<string, CharacterDefinition> characters,
        GridCell? entrance = null)
    {
        ArgumentNullException.ThrowIfNull(floor);
        ArgumentNullException.ThrowIfNull(walls);
        ArgumentNullException.ThrowIfNull(positions);
        ArgumentNullException.ThrowIfNull(characters);

        var floorSet = floor.ToHashSet();
        var wallSet = walls.ToHashSet();
        var list = positions.ToList();
        var problems = Problems(floorSet, wallSet, list, characters, entrance);
        return problems.Count == 0
            ? new BattleRoom(floorSet, wallSet, list, entrance)
            : throw new InvalidDataException($"这一间屋有 {problems.Count} 处摆得不对：\n{string.Join("\n", problems)}");
    }

    /// <summary>这一间屋摆得不对的地方，一行一处；全对是空的。</summary>
    /// <remarks>
    /// <see cref="Create"/> 挂上场景时判的就是这一份；出征的战斗区域在出发那一下、挂上之前也拿它判一遍
    /// （<see cref="BattleAreaCheck.RoomProblems"/>），所以两处判的是同一套，不会一处放过、一处拦下。
    /// </remarks>
    /// <param name="floor">地面那几格。</param>
    /// <param name="walls">墙那几格。</param>
    /// <param name="positions">站位，照场景里的先后。</param>
    /// <param name="characters">角色定义，站位按标识指它们。</param>
    /// <param name="entrance">入口那一格；讨伐那一间屋不给。</param>
    public static IReadOnlyList<string> Problems(
        IEnumerable<GridCell> floor,
        IEnumerable<GridCell> walls,
        IEnumerable<StartingPosition> positions,
        IReadOnlyDictionary<string, CharacterDefinition> characters,
        GridCell? entrance = null)
    {
        ArgumentNullException.ThrowIfNull(floor);
        ArgumentNullException.ThrowIfNull(walls);
        ArgumentNullException.ThrowIfNull(positions);
        ArgumentNullException.ThrowIfNull(characters);

        var floorSet = floor.ToHashSet();
        var wallSet = walls.ToHashSet();
        var list = positions.ToList();
        var problems = new List<string>();

        if (floorSet.Count == 0)
        {
            problems.Add("这一间屋一格地面都没有");
        }

        foreach (var cell in floorSet.Intersect(wallSet).OrderBy(c => c.Y).ThenBy(c => c.X))
        {
            problems.Add($"{cell} 既是地面又是墙");
        }

        foreach (var position in list)
        {
            if (!floorSet.Contains(position.Cell))
            {
                problems.Add($"站位 {position.Cell}（{position.CharacterId}）不在地面上：是墙或在屋子外面");
            }

            if (!characters.ContainsKey(position.CharacterId))
            {
                problems.Add($"站位 {position.Cell} 的角色「{position.CharacterId}」不在 {CharacterDefinition.ContentDirectory}/ 里");
            }

            if (position.Side == CombatSide.Neutral)
            {
                problems.Add($"站位 {position.Cell}（{position.CharacterId}）的阵营只能是我方或敌方");
            }

            foreach (var status in (position.Statuses ?? []).Where(s => !CombatStatusIds.Stacking.Contains(s.StatusId)))
            {
                problems.Add($"站位 {position.Cell}（{position.CharacterId}）开打时挂的「{status.StatusId}」讨伐时还没有效果，挂不上："
                    + $"开打时挂得上的只有 {string.Join("、", CombatStatusIds.Stacking.Order(StringComparer.Ordinal))}");
            }
        }

        foreach (var crowded in list.GroupBy(p => p.Cell).Where(g => g.Count() > 1))
        {
            problems.Add($"{crowded.Key} 站了不止一个人：{string.Join("、", crowded.Select(p => p.CharacterId))}");
        }

        var allies = list.Where(p => p.Side == CombatSide.Ally).ToList();
        var protagonists = allies.Count(p => p.CharacterId == CharacterDefinition.ProtagonistId);
        if (protagonists != 1)
        {
            problems.Add($"我方要有烬（{CharacterDefinition.ProtagonistId}），而且只有一个，实际 {protagonists} 个");
        }

        if (list.Any(p => p.Side == CombatSide.Enemy && p.CharacterId == CharacterDefinition.ProtagonistId))
        {
            problems.Add($"烬（{CharacterDefinition.ProtagonistId}）只能站在我方");
        }

        if (allies.All(p => p.CharacterId == CharacterDefinition.ProtagonistId))
        {
            problems.Add("我方除了烬至少要有一名学生");
        }

        if (list.All(p => p.Side != CombatSide.Enemy))
        {
            problems.Add("敌方一个人都没有");
        }

        problems.AddRange(ObjectiveProblems(list, floorSet, entrance));
        return problems;
    }

    /// <summary>入口与要清的目标摆得对不对：目标只能是敌人，入口在地面上、开打时不站敌人，两样要么都有、要么都没有。</summary>
    private static IEnumerable<string> ObjectiveProblems(List<StartingPosition> positions, HashSet<GridCell> floor, GridCell? entrance)
    {
        var targets = positions.Where(p => p.Target).ToList();
        foreach (var ally in targets.Where(p => p.Side != CombatSide.Enemy))
        {
            yield return $"站位 {ally.Cell}（{ally.CharacterId}）不是敌方，不能是要清的目标";
        }

        if (entrance is not { } door)
        {
            if (targets.Count > 0)
            {
                yield return "有要清的目标却没有入口：清完之后走不回去撤离";
            }

            yield break;
        }

        if (!floor.Contains(door))
        {
            yield return $"入口 {door} 不在地面上：是墙或在屋子外面";
        }

        foreach (var enemy in positions.Where(p => p.Side == CombatSide.Enemy && p.Cell == door))
        {
            yield return $"入口 {door} 开打时站着敌人「{enemy.CharacterId}」：入口那一格不放敌人";
        }

        if (!targets.Any(p => p.Side == CombatSide.Enemy))
        {
            yield return "有入口却一个要清的目标都没有：敌方站位里至少一个要是目标";
        }
    }
}
