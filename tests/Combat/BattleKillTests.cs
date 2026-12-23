using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 打死敌人那一刻就记下一次击杀：谁打死了谁、照两边此刻的等级折出来的击杀经验（工作区根 desc/战斗规则.md 的「经验与关系」与
/// desc/各类公式计算.md 的「经验」）。敌人打倒我方的不算击杀。
/// </summary>
/// <remarks>
/// 一间 4 × 2 的屋：烬 (0,0)、学生 (0,1)，敌人甲 (1,0) 挨着烬，敌人乙 (3,1) 在远处。每一下都打得中、一下就打倒人。
/// 角色定义照 <see cref="TestBattles.Character"/>：都是 1 级、基础经验 10。等级差修正照 <see cref="TestBattles.Growth"/>：
/// 不比敌人高拿满、高 1 级拿一半、高 2 级以上拿 0。
/// </remarks>
public class BattleKillTests
{
    private static readonly CombatConfig OneHit = TestBattles.Config(
        panel: TestBattles.FlatPanel(hp: 100, defense: 0, hitRate: 1, dodgeRate: 0, critChance: 0, critMultiplier: 1));

    private static readonly SkillDefinition[] OneHitAttack = [TestBattles.BasicAttackDealing(1000)];

    private static Battle Start(PartyGrowth? growth = null) => TestBattles.Start(
        4,
        2,
        [
            (TestBattles.Character("jin", agility: 9), CombatSide.Ally, new GridCell(0, 0)),
            (TestBattles.Character("xuesheng", agility: 8), CombatSide.Ally, new GridCell(0, 1)),
            (TestBattles.Character("diren1", agility: 5), CombatSide.Enemy, new GridCell(1, 0)),
            (TestBattles.Character("diren2", agility: 4), CombatSide.Enemy, new GridCell(3, 1)),
        ],
        static () => 0.0,
        OneHit,
        OneHitAttack,
        growth: growth);

    private static Combatant Near(Battle battle) => battle.Combatants.Single(c => c.Character.Id == "diren1");

    [Fact]
    public void 我方打死敌人当场记一次击杀_写明谁打死了谁()
    {
        var battle = Start();
        Assert.Empty(battle.Kills);

        battle.UseSkill(battle.Current.BasicAttack, Near(battle));

        Assert.True(Near(battle).IsDown);
        Assert.Equal([new Kill("jin", "diren1", 10)], battle.Kills);
    }

    /// <summary>上场的人几级照他练到的那一级：烬练到 2 级，比敌人高 1 级，拿一半；练到 3 级，高 2 级，一点不拿，照样记一次。</summary>
    [Theory]
    [InlineData(100, 2, 5)]
    [InlineData(200, 3, 0)]
    public void 打死他的人比他高得越多拿得越少(int experience, int level, int expected)
    {
        var growth = new PartyGrowth();
        growth.Gain(TestBattles.Character("jin"), experience, TestBattles.Growth);
        var battle = Start(growth);
        Assert.Equal((level, 1), (battle.Current.Level, Near(battle).Level));

        battle.UseSkill(battle.Current.BasicAttack, Near(battle));

        Assert.Equal([new Kill("jin", "diren1", expected)], battle.Kills);
    }

    /// <summary>敌人打倒烬：倒下记进日志，不是击杀，谁都不拿击杀经验。</summary>
    [Fact]
    public void 敌人打倒我方不算击杀()
    {
        var battle = Start();
        var jin = battle.Current;
        battle.EndTurn();
        battle.EndTurn();
        Assert.Same(Near(battle), battle.Current);

        battle.UseSkill(battle.Current.BasicAttack, jin);

        Assert.True(jin.IsDown);
        Assert.Contains(battle.Log, e => e is BattleEvent.Downed downed && downed.Who == jin);
        Assert.Empty(battle.Kills);
    }
}
