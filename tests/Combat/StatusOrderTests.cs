using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 状态照什么先后摆：负面的在前，再是正面、特殊，同一类里先挂上的在前（工作区根 desc/战斗规则.md 的「画面上一直显示的」）；
/// 身上挂着的照挂上的先后记，解除了再挂上排到最后，屏障挂着时也记着、挡完就拿掉。技能栏上方那一行画认得的那几个加屏障，
/// 每个画自己的图标，不借技能的。
/// </summary>
/// <remarks>
/// 一间 6 × 3 的屋：烬 (0,0)、学生 (0,2)、敌人 (1,0) 挨着烬。面板 HP 100、MP 20、防御 0，总命中、不暴击，随机源总给 0；
/// 防御改成不占回合，好在同一回合里再挂屏障；普通攻击一下打 100，比屏障挡得多。
/// </remarks>
public class StatusOrderTests
{
    private static readonly CombatConfig Config = TestBattles.Config(
        panel: TestBattles.FlatPanel(hp: 100, defense: 0, hitRate: 1, dodgeRate: 0, critChance: 0, critMultiplier: 1, mp: 20));

    [Fact]
    public void 负面的在前_再是正面_同一类里照挂上的先后()
    {
        Assert.Equal(
            [CombatStatusIds.Marked, CombatStatusIds.Block, CombatStatusIds.Barrier],
            CombatStatusIds.InDisplayOrder([CombatStatusIds.Block, CombatStatusIds.Marked, CombatStatusIds.Barrier]));
        Assert.Equal(
            [CombatStatusIds.Marked, CombatStatusIds.Barrier, CombatStatusIds.Block],
            CombatStatusIds.InDisplayOrder([CombatStatusIds.Barrier, CombatStatusIds.Block, CombatStatusIds.Marked]));
    }

    /// <summary>
    /// 技能栏上方那一行画图标的是认得的那几个加上屏障，格挡、标记、屏障都画自己的那一张；天气与白天黑夜只画在左上角那一块，不在这一行里。
    /// </summary>
    [Fact]
    public void 画图标的是认得的那几个加屏障_天气白天黑夜另算()
    {
        Assert.Equal(
            [.. CombatStatusIds.Known.Append(CombatStatusIds.Barrier).Order(StringComparer.Ordinal)],
            CombatStatusIds.Pictured.Order(StringComparer.Ordinal));
        Assert.Contains(CombatStatusIds.Block, CombatStatusIds.Pictured);
        Assert.Contains(CombatStatusIds.Marked, CombatStatusIds.Pictured);
        Assert.Empty(CombatStatusIds.Pictured.Intersect(CombatStatusIds.Ambient));
    }

    [Fact]
    public void 讨伐时认得的每一个都分得出是哪一类_认不得的当场抛()
    {
        foreach (var id in CombatStatusIds.Known.Append(CombatStatusIds.Barrier))
        {
            Assert.True(Enum.IsDefined(CombatStatusIds.KindOf(id)), id);
        }

        Assert.Equal(StatusKind.Negative, CombatStatusIds.KindOf(CombatStatusIds.Marked));
        Assert.Equal(StatusKind.Positive, CombatStatusIds.KindOf(CombatStatusIds.Block));
        Assert.Equal(StatusKind.Positive, CombatStatusIds.KindOf(CombatStatusIds.Barrier));
        Assert.All(CombatStatusIds.Draining, id => Assert.Equal(StatusKind.Negative, CombatStatusIds.KindOf(id)));
        Assert.Throws<ArgumentOutOfRangeException>(() => CombatStatusIds.KindOf("burning"));
    }

    /// <summary>掉血那四种都按层数记、都有自己的图标，分在回合开始、回合结束与放技能三拨里，一种只在一拨。</summary>
    [Fact]
    public void 掉血那四种按层数记_有自己的图标_各在一拨里扣()
    {
        Assert.All(CombatStatusIds.Draining, id =>
        {
            Assert.Contains(id, CombatStatusIds.Stacking);
            Assert.Contains(id, CombatStatusIds.Pictured);
        });
        Assert.Equal(
            [CombatStatusIds.Bleed, CombatStatusIds.Burn],
            CombatStatusIds.DrainAtTurnStart.Order(StringComparer.Ordinal));
        Assert.Equal([CombatStatusIds.Poison], CombatStatusIds.DrainAtTurnEnd);
        Assert.Empty(CombatStatusIds.DrainAtTurnStart.Intersect(CombatStatusIds.DrainAtTurnEnd));
        Assert.DoesNotContain(CombatStatusIds.Paralysis, CombatStatusIds.DrainAtTurnStart.Union(CombatStatusIds.DrainAtTurnEnd));
    }

    [Fact]
    public void 照挂上的先后记_解除了再挂上排到最后()
    {
        var battle = Start();
        var jin = battle.Current;
        Assert.True(battle.UseSkill(Skill(jin, TestBattles.Defend.Id), jin).Used);
        Assert.True(battle.UseSkill(Skill(jin, TestBattles.CondenseBarrier.Id), jin).Used);
        Assert.Equal([CombatStatusIds.Block, CombatStatusIds.Barrier], jin.AppliedInOrder);

        // 一轮过完，轮到烬时格挡解除，屏障还在；再防御一次，格挡排到屏障后面。
        TurnOf(battle, jin, round: 2);
        Assert.Equal([CombatStatusIds.Barrier], jin.AppliedInOrder);
        Assert.True(battle.UseSkill(Skill(jin, TestBattles.Defend.Id), jin).Used);

        Assert.Equal([CombatStatusIds.Barrier, CombatStatusIds.Block], jin.AppliedInOrder);
    }

    [Fact]
    public void 屏障挡完就从先后里拿掉()
    {
        var battle = Start();
        var (jin, foe) = (battle.Current, battle.Combatants.Single(c => c.Side == CombatSide.Enemy));
        Assert.True(battle.UseSkill(Skill(jin, TestBattles.CondenseBarrier.Id), jin).Used);
        Assert.True(jin.Barrier > 0);
        Assert.Equal([CombatStatusIds.Barrier], jin.AppliedInOrder);

        TurnOf(battle, foe, round: 1);
        Assert.True(battle.UseSkill(foe.BasicAttack, jin).Used);

        Assert.Equal(0, jin.Barrier);
        Assert.False(jin.IsDown);
        Assert.Empty(jin.AppliedInOrder);
    }

    private static Battle Start() => TestBattles.Start(
        6,
        3,
        [
            (TestBattles.Character("jin"), CombatSide.Ally, new GridCell(0, 0)),
            (TestBattles.Character("xuesheng"), CombatSide.Ally, new GridCell(0, 2)),
            (TestBattles.Character("diren1"), CombatSide.Enemy, new GridCell(1, 0)),
        ],
        static () => 0.0,
        Config,
        [TestBattles.Defend with { TakesTurn = false }, TestBattles.BasicAttackDealing(100)]);

    private static SkillDefinition Skill(Combatant who, string id) => who.Skills.Single(s => s.Id == id);

    /// <summary>一直结束回合，直到第 <paramref name="round"/> 轮轮到 <paramref name="who"/>。</summary>
    private static void TurnOf(Battle battle, Combatant who, int round)
    {
        while (battle.Current != who || battle.Round != round)
        {
            battle.EndTurn();
        }
    }
}
