using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 移动重置：还没用过技能时，退回这一回合开始那一格，走掉的行动力还回来，换成了再走满一次的那一件也还回来
/// （工作区根 desc/战斗规则.md 的「占回合的事」）。用过技能之后、没走过的时候、换了人之后，都没有可退的。
/// </summary>
public class BattleMoveResetTests
{
    private static readonly GridCell JinStart = new(0, 0);

    [Fact]
    public void 走过之后退回这一回合开始那一格_行动力还回来()
    {
        var battle = Room();
        var jin = battle.Current;
        battle.MoveTo(new GridCell(3, 0));
        Assert.True(battle.CanResetMove);

        Assert.Equal(JinStart, battle.ResetMove());

        Assert.Equal(JinStart, jin.Cell);
        Assert.Equal(5, battle.ActionPoints);
        Assert.False(battle.TurnActionUsed);
        Assert.False(battle.CanResetMove);
        Assert.Same(jin, battle.Current);
    }

    [Fact]
    public void 走了好几段也一次退回开头那一格()
    {
        var battle = Room();
        var jin = battle.Current;
        battle.MoveTo(new GridCell(2, 0));
        battle.MoveTo(new GridCell(2, 2));

        battle.ResetMove();

        Assert.Equal(JinStart, jin.Cell);
        Assert.Equal(5, battle.ActionPoints);
    }

    [Fact]
    public void 换成再走满一次走过去的_那一件也还回来()
    {
        var battle = Room();
        var jin = battle.Current;
        battle.MoveTo(new GridCell(7, 0));
        Assert.True(battle.TurnActionUsed);

        battle.ResetMove();

        Assert.Equal(JinStart, jin.Cell);
        Assert.Equal(5, battle.ActionPoints);
        Assert.False(battle.TurnActionUsed);
        Assert.True(battle.UseSkill(jin.Defend!, jin).Used);
    }

    [Fact]
    public void 没走过就没有可退的_什么都不改()
    {
        var battle = Room();
        var jin = battle.Current;

        Assert.False(battle.CanResetMove);
        Assert.Null(battle.ResetMove());
        Assert.Equal(JinStart, jin.Cell);
        Assert.Equal(5, battle.ActionPoints);
    }

    [Fact]
    public void 用过技能之后退不回去_不占回合的也一样()
    {
        var battle = Room(skills: [TestBattles.Defend with { TakesTurn = false }]);
        var jin = battle.Current;
        battle.MoveTo(new GridCell(3, 0));

        Assert.True(battle.UseSkill(jin.Defend!, jin).Used);

        Assert.False(battle.CanResetMove);
        Assert.Null(battle.ResetMove());
        Assert.Equal(new GridCell(3, 0), jin.Cell);
        Assert.Equal(2, battle.ActionPoints);
    }

    [Fact]
    public void 换到下一个人_他还没走就没有可退的()
    {
        var battle = Room();
        battle.MoveTo(new GridCell(3, 0));

        battle.EndTurn();

        Assert.Equal("xuesheng", battle.Current.Character.Id);
        Assert.False(battle.CanResetMove);
    }

    /// <summary>12 × 4 的一间屋：烬 (0,0)、学生 (0,3)、敌人甲 (11,3)，行动力都是 5；敌人离得远，走几步都不挨着他。</summary>
    private static Battle Room(IReadOnlyList<SkillDefinition>? skills = null) => TestBattles.Start(
        12,
        4,
        [
            (TestBattles.Character("jin"), CombatSide.Ally, JinStart),
            (TestBattles.Character("xuesheng"), CombatSide.Ally, new GridCell(0, 3)),
            (TestBattles.Character("diren1"), CombatSide.Enemy, new GridCell(11, 3)),
        ],
        skills: skills);
}
