using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 战斗区域里的目标与撤离：清完目标不结束这一关；主角站在入口那一格，用掉这一回合那一件占回合的事撤离，清完了是委托完成、
/// 没清完是撤出关卡；不在入口、不是主角、那一件用掉了都撤不了，被拒与只问一下都不改局面。烬倒下照旧是失败。
/// </summary>
/// <remarks>规矩在工作区根 desc/战斗规则.md 的「完成标准」「撤离与退出」与「失败判定」。每个人一下就能打倒对面的人，同 <see cref="BattleOutcomeTests"/>。</remarks>
public class BattleObjectiveTests
{
    private static readonly CombatConfig OneHit = TestBattles.Config(
        panel: TestBattles.FlatPanel(hp: 100, defense: 0, hitRate: 1, dodgeRate: 0, critChance: 0, critMultiplier: 1));

    private static readonly SkillDefinition[] OneHitAttack = [TestBattles.BasicAttackDealing(1000)];

    private static readonly GridCell Entrance = new(0, 1);
    private static readonly GridCell TargetCell = new(1, 1);

    [Fact]
    public void 清完目标不结束这一关_敌人全死了也照旧一轮一轮走()
    {
        var battle = Area(otherEnemy: false);
        var (jin, target) = (battle.Current, Get(battle, "diren1"));

        battle.UseSkill(jin.BasicAttack, target);

        Assert.True(target.IsDown);
        Assert.Equal(0, battle.TargetsLeft);
        Assert.Null(battle.Outcome);

        battle.EndTurn();
        Assert.NotEmpty(BattleAi.PlayTurn(battle));   // 学生没人可打，照最低一档防御，这一回合照常结束
        Assert.Equal(2, battle.Round);
        Assert.Same(jin, battle.Current);
        Assert.Null(battle.Outcome);
    }

    [Fact]
    public void 主角站在入口那一格撤离_清完了是委托完成_不是目标的敌人还站着也一样()
    {
        var battle = Area();
        var (jin, target, other) = (battle.Current, Get(battle, "diren1"), Get(battle, "diren2"));
        battle.UseSkill(jin.BasicAttack, target);
        Assert.Equal(WithdrawRefusal.TurnActionUsed, battle.RefusalToWithdraw());

        EndTurns(battle, 3);
        Assert.Same(jin, battle.Current);
        Assert.False(other.IsDown);

        Assert.Null(battle.Withdraw());

        Assert.Equal(BattleOutcome.Completed, battle.Outcome);
        Assert.True(battle.TurnActionUsed);
    }

    [Fact]
    public void 目标没清完就撤离是撤出关卡()
    {
        var battle = Area();
        Assert.Equal(1, battle.TargetsLeft);

        Assert.Null(battle.Withdraw());

        Assert.Equal(BattleOutcome.Retreated, battle.Outcome);
    }

    [Fact]
    public void 撤得了的时候只问一下什么都不改_确认之前就当没发生()
    {
        var battle = Area();

        Assert.Null(battle.RefusalToWithdraw());

        Assert.Equal((5, false), (battle.ActionPoints, battle.TurnActionUsed));
        Assert.Null(battle.Outcome);
    }

    [Fact]
    public void 不在入口那一格撤不了_被拒的那一下什么都不改()
    {
        var battle = Area(jinAt: new GridCell(1, 0));
        var before = (battle.ActionPoints, battle.TurnActionUsed);

        Assert.Equal(WithdrawRefusal.NotOnEntrance, battle.RefusalToWithdraw());
        Assert.Equal(WithdrawRefusal.NotOnEntrance, battle.Withdraw());

        Assert.Equal(before, (battle.ActionPoints, battle.TurnActionUsed));
        Assert.Null(battle.Outcome);
    }

    [Fact]
    public void 只有主角撤得了_接管的学生站在入口也撤不了()
    {
        var battle = TestBattles.Start(
            6,
            3,
            [Jin(new GridCell(1, 0)), Student(Entrance), Foe("diren1", 5, TargetCell)],
            static () => 0.0,
            OneHit,
            OneHitAttack,
            entrance: Entrance,
            targets: [TargetCell]);
        var student = Get(battle, "xuesheng");
        TestBattles.CommandOn(battle, student);

        battle.EndTurn();

        Assert.Same(student, battle.Current);
        Assert.Equal(WithdrawRefusal.NotProtagonist, battle.RefusalToWithdraw());
    }

    [Fact]
    public void 这一回合那一件用掉了撤不了()
    {
        var battle = Area();
        var jin = battle.Current;

        battle.UseSkill(jin.Defend!, jin);

        Assert.Equal(WithdrawRefusal.TurnActionUsed, battle.RefusalToWithdraw());
        Assert.Equal(WithdrawRefusal.TurnActionUsed, battle.Withdraw());
        Assert.Null(battle.Outcome);
    }

    [Fact]
    public void 分出胜负之后撤不了()
    {
        var battle = Area();
        battle.Withdraw();

        Assert.Equal(WithdrawRefusal.BattleOver, battle.RefusalToWithdraw());
        Assert.Equal(WithdrawRefusal.BattleOver, battle.Withdraw());
        Assert.Equal(BattleOutcome.Retreated, battle.Outcome);
    }

    [Fact]
    public void 战斗区域里烬倒下是失败()
    {
        var battle = Area();
        var jin = battle.Current;
        EndTurns(battle, 2);
        var target = battle.Current;
        Assert.Same(Get(battle, "diren1"), target);

        battle.UseSkill(target.BasicAttack, jin);

        Assert.Equal(BattleOutcome.Defeat, battle.Outcome);
        Assert.Equal(1, battle.TargetsLeft);
    }

    [Fact]
    public void 还剩几个只数要清的目标_打倒不是目标的敌人不算()
    {
        var battle = TestBattles.Start(
            6,
            3,
            [Jin(Entrance), Student(new GridCell(0, 2)), Foe("diren1", 5, TargetCell), Foe("diren2", 4, new GridCell(0, 0))],
            static () => 0.0,
            OneHit,
            OneHitAttack,
            entrance: Entrance,
            targets: [TargetCell]);
        var jin = battle.Current;

        battle.UseSkill(jin.BasicAttack, Get(battle, "diren2"));

        Assert.Equal(1, battle.TargetsLeft);
        Assert.Null(battle.Outcome);
    }

    [Fact]
    public void 讨伐那一间屋没有入口_撤不了_敌人全部死亡照旧判胜利()
    {
        var battle = TestBattles.Start(
            6,
            3,
            [Jin(Entrance), Student(new GridCell(0, 2)), Foe("diren1", 5, TargetCell)],
            static () => 0.0,
            OneHit,
            OneHitAttack);
        Assert.False(battle.HasObjective);
        Assert.Null(battle.Entrance);
        Assert.Equal(WithdrawRefusal.NoEntrance, battle.RefusalToWithdraw());

        battle.UseSkill(battle.Current.BasicAttack, Get(battle, "diren1"));

        Assert.Equal(BattleOutcome.Victory, battle.Outcome);
    }

    /// <summary>
    /// 6 × 3：烬站在入口 (0,1)（或给的那一格），学生 (0,2)，要清的目标 (1,1) 挨着入口，不是目标的敌人 (5,0) 离得远。
    /// 出手顺序烬、学生、目标、另一个敌人。
    /// </summary>
    private static Battle Area(GridCell? jinAt = null, bool otherEnemy = true)
    {
        List<(CharacterDefinition, CombatSide, GridCell)> positions =
            [Jin(jinAt ?? Entrance), Student(new GridCell(0, 2)), Foe("diren1", 5, TargetCell)];
        if (otherEnemy)
        {
            positions.Add(Foe("diren2", 4, new GridCell(5, 0)));
        }

        return TestBattles.Start(6, 3, [.. positions], static () => 0.0, OneHit, OneHitAttack, entrance: Entrance, targets: [TargetCell]);
    }

    private static (CharacterDefinition, CombatSide, GridCell) Jin(GridCell cell) => (TestBattles.Character("jin", agility: 9), CombatSide.Ally, cell);

    private static (CharacterDefinition, CombatSide, GridCell) Student(GridCell cell) =>
        (TestBattles.Character("xuesheng", agility: 6), CombatSide.Ally, cell);

    private static (CharacterDefinition, CombatSide, GridCell) Foe(string id, int agility, GridCell cell) =>
        (TestBattles.Character(id, agility: agility), CombatSide.Enemy, cell);

    private static Combatant Get(Battle battle, string id) => battle.Combatants.Single(c => c.Character.Id == id);

    private static void EndTurns(Battle battle, int count)
    {
        for (var i = 0; i < count; i++)
        {
            battle.EndTurn();
        }
    }
}
