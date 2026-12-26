using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Combat;

/// <summary>AI 在一个回合里做的一步。引擎层照这几步一样一样播出来，规则层这时候已经算完了。</summary>
/// <param name="Actor">谁做的。</param>
/// <param name="Logged">
/// 这一步做完时这一场的日志有几条（<see cref="Battle.Log"/>）。引擎层播完这一步，日志那一页才写到这里：
/// 一回合在规则层一下算完，不记这个数的话，敌人那一下还没播，日志里已经写着打了多少。
/// </param>
/// <param name="ActionPointsLeft">
/// 这一步做完时他还剩几点行动力；这一步用完了这一回合的是 0。引擎层播完这一步，技能栏上方那一行才写到这个数，理由同
/// <paramref name="Logged"/>。
/// </param>
public abstract record AiStep(Combatant Actor, int Logged, int ActionPointsLeft);

/// <summary>走了一段路。</summary>
/// <param name="Actor">谁走的。</param>
/// <param name="Path">走过的那一条路，不含起点、含终点。</param>
/// <param name="Logged">这一步做完时这一场的日志有几条。</param>
/// <param name="ActionPointsLeft">走完还剩几点行动力。</param>
public sealed record AiWalk(Combatant Actor, IReadOnlyList<GridCell> Path, int Logged, int ActionPointsLeft)
    : AiStep(Actor, Logged, ActionPointsLeft);

/// <summary>施放了一个技能。</summary>
/// <param name="Actor">谁放的。</param>
/// <param name="Skill">放的哪个技能。</param>
/// <param name="Target">对谁放的。</param>
/// <param name="Use">放成了什么样。</param>
/// <param name="Logged">这一步做完时这一场的日志有几条：这一下用完了这一回合的，轮到下一个人的那几条也算在里面。</param>
/// <param name="ActionPointsLeft">放完还剩几点行动力：占回合的放完减半，这一下用完了这一回合的是 0。</param>
public sealed record AiCast(Combatant Actor, SkillDefinition Skill, Combatant Target, SkillUse Use, int Logged, int ActionPointsLeft)
    : AiStep(Actor, Logged, ActionPointsLeft);

/// <summary>没人操作的人自己打一个回合：照战斗智慧最低一档。</summary>
/// <remarks>
/// 照工作区根 desc/战斗规则.md 的「战斗智慧」最低一档与「敌人」：HP 过低（<see cref="AiConfig.LowHpRatio"/>）时先给自己放治疗技能，
/// 放出去了就用掉了这一回合那一件，这一回合就此结束；HP 低时往后退归分档的行为。不过低、或者治疗放不了，就先找这一回合打得着的
/// 对面的人，敌人先找学生、学生都打不着才找烬，同一拨里挑走过去花得最少的，走过去用普通攻击打他。这一回合谁都打不着，
/// 就朝走过去花得最少的那个对面的人走，能走多远走多远，然后防御；一步都走不动也照样防御，不会防御的敌人就不防。
/// 更高的几档、指令与协作攻击归设计仓台账 GP-36，现在谁都照这一档动。
///
/// 每一步只看局面、照固定的先后挑（花得一样少时先看站位在场景里的先后，再看格子从上到下、从左到右），所以同一局面、
/// 同一串随机数，做的是同一件事。放不放得了一个技能照规则层那一道（<see cref="Battle.RefusalFor(SkillDefinition)"/>），
/// 与技能栏上那一格可不可用是同一道：冷却中、MP 不够的都不挑。
/// </remarks>
public static class BattleAi
{
    /// <summary>替轮到的那个人打完这一回合，交回他做的那几步。分出胜负了就什么都不做。</summary>
    /// <exception cref="InvalidOperationException">轮到的是这一轮被接管的学生：他这一回合由玩家操作。</exception>
    public static IReadOnlyList<AiStep> PlayTurn(Battle battle)
    {
        ArgumentNullException.ThrowIfNull(battle);
        var steps = new List<AiStep>();
        if (battle.Outcome is not null)
        {
            return steps;
        }

        var me = battle.Current;
        if (me == battle.TakenOver)
        {
            throw new InvalidOperationException($"{me} 这一轮被接管了，轮到他时由玩家操作");
        }

        if (IsLow(battle, me) && HealOnSelf(battle, me) is { } heal && TryCast(battle, heal, me, steps))
        {
            if (StillMyTurn(battle, me))
            {
                battle.EndTurn();
            }

            return steps;
        }

        var thisTurn = battle.MapOfCurrent(battle.ActionPoints);
        var attacked = false;
        if (battle.RefusalFor(me.BasicAttack) is null && FirstInReach(battle, me, thisTurn) is { } plan)
        {
            WalkTo(battle, plan.Cell, steps);
            attacked = TryCast(battle, me.BasicAttack, plan.Target, steps);
        }
        else if (Nearest(battle, me, battle.MapOfCurrent(int.MaxValue)) is { } goal)
        {
            WalkToward(battle, goal, thisTurn, steps);
        }

        if (!attacked && StillMyTurn(battle, me) && me.Defend is { } defend)
        {
            _ = TryCast(battle, defend, me, steps);
        }

        if (StillMyTurn(battle, me))
        {
            battle.EndTurn();
        }

        return steps;
    }

    /// <summary>站到哪一格去打谁、走到那一格花多少。</summary>
    private sealed record Spot(Combatant Target, GridCell Cell, int Cost, IReadOnlyList<GridCell>? Path);

    /// <summary>HP 过低：低于上限的那么多（战斗配置里那一条线）。</summary>
    private static bool IsLow(Battle battle, Combatant me) => me.Hp < battle.Config.Ai.LowHpRatio * me.Panel.HpMax;

    /// <summary>这时候给自己放得出去的那个回 HP 的技能，照技能栏上的先后挑第一个；一个都放不出去是 <c>null</c>。</summary>
    private static SkillDefinition? HealOnSelf(Battle battle, Combatant me) =>
        me.Skills.FirstOrDefault(s => s.Heal is { HpRatio: > 0 } && battle.RefusalFor(s, me) is null);

    /// <summary>这一回合打得着的那一个：敌人先找学生、学生都打不着才找烬；同一拨里挑走过去花得最少的。</summary>
    private static Spot? FirstInReach(Battle battle, Combatant me, MovementMap thisTurn) =>
        TargetGroups(battle, me)
            .Select(group => Cheapest(group.Select(target => BestSpot(me, target, thisTurn))))
            .FirstOrDefault(spot => spot is not null);

    /// <summary>走过去花得最少的那个对面的人，不分学生与烬；一个都走不到是 <c>null</c>。</summary>
    private static Spot? Nearest(Battle battle, Combatant me, MovementMap anywhere) =>
        Cheapest(TargetGroups(battle, me).SelectMany(group => group).Select(target => BestSpot(me, target, anywhere)));

    /// <summary>对面站着的人分几拨、按先找哪一拨排：敌人先学生后烬（desc 的「敌人」：敌人优先攻击学生），我方只有一拨。</summary>
    private static IEnumerable<IEnumerable<Combatant>> TargetGroups(Battle battle, Combatant me)
    {
        var opposite = battle.Combatants.Where(c => c.Side != me.Side && !c.IsDown).ToList();
        if (me.Side == CombatSide.Enemy)
        {
            yield return opposite.Where(c => !c.IsProtagonist);
            yield return opposite.Where(c => c.IsProtagonist);
        }
        else
        {
            yield return opposite;
        }
    }

    /// <summary>打这个人要站的那一格：他在普通攻击的施放距离以内、这张图上走得到的格子里花得最少的；站着就打得着是原地那一格。</summary>
    private static Spot? BestSpot(Combatant me, Combatant target, MovementMap map)
    {
        // 不限的多远都打得着。
        var range = me.BasicAttack.Range ?? int.MaxValue;
        if (GridDistance.Between(me.Cell, target.Cell) <= range)
        {
            return new Spot(target, me.Cell, 0, null);
        }

        return map.Reachable
            .Where(c => GridDistance.Between(c.Key, target.Cell) <= range)
            .OrderBy(c => c.Value)
            .ThenBy(c => c.Key.Y)
            .ThenBy(c => c.Key.X)
            .Select(c => new Spot(target, c.Key, c.Value, map.PathTo(c.Key)))
            .FirstOrDefault();
    }

    private static Spot? Cheapest(IEnumerable<Spot?> spots) =>
        spots.OfType<Spot>().OrderBy(s => s.Cost).ThenBy(s => s.Target.Index).FirstOrDefault();

    /// <summary>沿走到那一格的那条路，走到这一回合走得到、停得下的最远一格。</summary>
    private static void WalkToward(Battle battle, Spot goal, MovementMap thisTurn, List<AiStep> steps)
    {
        if (goal.Path is not { } path)
        {
            return;
        }

        // 路上每一格花得越来越多，这一回合走得到的是前面那一段；里面站着同伴的那几格只许穿过去，停不下。
        for (var i = path.Count - 1; i >= 0; i--)
        {
            if (thisTurn.Reachable.ContainsKey(path[i]))
            {
                WalkTo(battle, path[i], steps);
                return;
            }
        }
    }

    private static void WalkTo(Battle battle, GridCell cell, List<AiStep> steps)
    {
        var me = battle.Current;
        if (cell != me.Cell && battle.MoveTo(cell) is { } path)
        {
            steps.Add(new AiWalk(me, path, battle.Log.Count, ActionPointsLeft(battle, me)));
        }
    }

    /// <summary>放得出来就放，记下这一步。</summary>
    private static bool TryCast(Battle battle, SkillDefinition skill, Combatant target, List<AiStep> steps)
    {
        var me = battle.Current;
        if (battle.RefusalFor(skill, target) is not null)
        {
            return false;
        }

        var use = battle.UseSkill(skill, target);
        steps.Add(new AiCast(me, skill, target, use, battle.Log.Count, ActionPointsLeft(battle, me)));
        return true;
    }

    private static bool StillMyTurn(Battle battle, Combatant me) => battle.Outcome is null && battle.Current == me;

    /// <summary>
    /// 这一步做完他还剩几点行动力。这一步用完了这一回合的，已经轮到下一个人，<see cref="Battle.ActionPoints"/> 是下一个人的：
    /// 回合只在行动力用完、那一件也用掉时才自己结束（<see cref="Turn.IsOver"/>），所以那时他剩 0。
    /// </summary>
    private static int ActionPointsLeft(Battle battle, Combatant me) => battle.Current == me ? battle.ActionPoints : 0;
}
