using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 一场讨伐记下的每一件事：每打一下一条，写着谁、用什么技能、打谁、命中几率、掷出的数、中没中、暴击没有、打了多少；
/// 挂上与解除状态，自然恢复，谁倒下，每一轮开头。只记这一场。
/// </summary>
/// <remarks>
/// 规则在工作区根 desc/战斗规则.md 的「画面上一直显示的」与 desc/各类公式计算.md 的「命中」。
/// 每个人的面板都一样：HP 100、MP 20、没有防御、命中率 0.9、闪避率 0.2、暴击几率 0.25、暴击倍率 1.5，自然恢复不给就是 0。
/// 挨着打一下命中几率 0.9 − 0.2 × 0.5，就是 80%；普通攻击每下 30，暴击 45。
/// 一间 6 × 3 的屋：烬 (0,0)、学生 (0,2)、敌人 (1,1) 斜着挨着他们两个，出手顺序烬、学生、敌人。
/// 命中那一掷是随机源给的数乘 100、取整、再加 1：给 0 掷出 1，给 0.79 掷出 80。暴击那一掷给 0.99 就不暴击，给 0 就暴击。
/// </remarks>
public class BattleLogTests
{
    private const double NoCritical = 0.99;
    private const double Critical = 0.0;

    private static readonly SkillDefinition Thirty = TestBattles.BasicAttackDealing(30);

    /// <summary>连刺三下，每下 10。</summary>
    private static readonly SkillDefinition Stab = TestBattles.BasicAttack with
    {
        Id = "stab",
        NameKey = "skill.stab.name",
        DescriptionKey = "skill.stab.description",
        IsBasicAttack = false,
        BasicAttackOrder = null,
        Damage = TestBattles.Hits(10, times: 3),
    };

    /// <summary>挂 1 层「标记」、只挂 1 回合，不花 MP：用来看到期那一下。</summary>
    private static readonly SkillDefinition BriefMark = TestBattles.MarkTarget with
    {
        Id = "brief_mark",
        Cooldown = 1,
        MpCost = 0,
        TargetStatus = TestBattles.Marks(layers: 1, turns: 1),
    };

    [Fact]
    public void 开打那一刻记第一轮_新的一轮开头再记一条()
    {
        var battle = Start(TestBattles.NoRolls);
        Assert.Equal([new BattleEvent.RoundStarted(1)], battle.Log);

        EndRound(battle);

        Assert.Equal([1, 2], battle.Log.OfType<BattleEvent.RoundStarted>().Select(r => r.Round));
        Assert.Equal(new BattleEvent.RoundStarted(2), battle.Log[^1]);
    }

    /// <summary>掷出 1 中了、暴击 45；掷出 81 没中，打了 0，也不掷暴击。</summary>
    [Fact]
    public void 每打一下记一条_谁用什么技能打谁_几率与掷出的数_中没中_暴击没有_打了多少()
    {
        var hit = Start(TestBattles.Rolls(0.0, Critical));
        var (jin, enemy) = (hit.Current, Enemy(hit));
        Assert.True(hit.UseSkill(jin.BasicAttack, enemy).Used);

        Assert.Equal(
            new BattleEvent.Struck(jin, jin.BasicAttack, enemy, HitPercent: 80, Roll: 1, new Strike(Hit: true, Critical: true, Damage: 45)),
            hit.Log[^1]);

        var miss = Start(TestBattles.Rolls(0.8));
        var (jin2, enemy2) = (miss.Current, Enemy(miss));
        Assert.True(miss.UseSkill(jin2.BasicAttack, enemy2).Used);

        Assert.Equal(
            new BattleEvent.Struck(jin2, jin2.BasicAttack, enemy2, HitPercent: 80, Roll: 81, new Strike(Hit: false, Critical: false, Damage: 0)),
            miss.Log[^1]);
    }

    /// <summary>连刺三下：掷出 1 中、51 中、96 没中，三条照打的先后。</summary>
    [Fact]
    public void 打几下的每下一条_照打的先后()
    {
        var battle = Start(TestBattles.Rolls(0.0, NoCritical, 0.5, NoCritical, 0.95), jinKnows: [Stab]);
        var (jin, enemy) = (battle.Current, Enemy(battle));
        var stab = jin.Skills.Single(s => s.Id == Stab.Id);

        Assert.True(battle.UseSkill(stab, enemy).Used);

        var strikes = battle.Log.OfType<BattleEvent.Struck>().ToList();
        Assert.All(strikes, s => Assert.Equal((jin, stab, enemy, 80), (s.Actor, s.Skill, s.Target, s.HitPercent)));
        Assert.Equal([1, 51, 96], strikes.Select(s => s.Roll));
        Assert.Equal(
            [new Strike(true, false, 10), new Strike(true, false, 10), new Strike(false, false, 0)],
            strikes.Select(s => s.Strike));
    }

    /// <summary>
    /// 瞄准时头顶写的、真掷时比的、日志里记的是同一个几率，掷出的数不大于它就中：80% 时掷出 80 正好中，81 正好不中。
    /// 0.29 乘出来是 28.999999999999996，抹掉尾巴之后掷出的是 30；离 1 只差一丝的那个数掷出的是 100，不会是 101。
    /// </summary>
    [Theory]
    [InlineData(0.0, 1, true)]
    [InlineData(0.29, 30, true)]
    [InlineData(0.79, 80, true)]
    [InlineData(0.8, 81, false)]
    [InlineData(0.99, 100, false)]
    [InlineData(0.9999999999999, 100, false)]
    public void 瞄准时写的_真掷时比的_日志里记的是同一个几率_掷出的数不大于它就中(double random, int roll, bool hit)
    {
        var battle = Start(TestBattles.Rolls(random, NoCritical));
        var (jin, enemy) = (battle.Current, Enemy(battle));
        var odds = battle.Preview(jin.BasicAttack, enemy)!;
        Assert.Equal("80% 30", AimText.For(odds, hits: 1));

        Assert.True(battle.UseSkill(jin.BasicAttack, enemy).Used);

        var struck = Assert.IsType<BattleEvent.Struck>(battle.Log[^1]);
        Assert.Equal(odds.HitPercent, struck.HitPercent);
        Assert.Equal((roll, hit), (struck.Roll, struck.Strike.Hit));
        Assert.Equal(struck.Roll <= struck.HitPercent, struck.Strike.Hit);
    }

    /// <summary>烬给敌人挂 1 层「标记」、3 回合；学生给自己挂「格挡」，到自己下一回合为止，没有回合数。</summary>
    [Fact]
    public void 挂上一个状态记一条_给谁挂了什么_几层几回合()
    {
        var battle = Start(TestBattles.NoRolls);
        var (jin, enemy) = (battle.Current, Enemy(battle));
        var mark = jin.Skills.Single(s => s.Id == TestBattles.MarkTarget.Id);

        Assert.True(battle.UseSkill(mark, enemy).Used);
        Assert.Equal(new BattleEvent.StatusApplied(jin, mark, enemy, CombatStatusIds.Marked, Layers: 1, Turns: 3), battle.Log[^1]);

        battle.EndTurn();
        var student = battle.Current;
        Assert.True(battle.UseSkill(student.Defend!, student).Used);
        Assert.Equal(
            new BattleEvent.StatusApplied(student, student.Defend!, student, CombatStatusIds.Block, Layers: 1, Turns: null),
            battle.Log[^1]);
    }

    /// <summary>
    /// 烬防御；学生给敌人挂 1 层只挂 1 回合的「标记」。敌人自己的回合结束时「标记」到期，记一条；第二轮轮到烬时他的「格挡」解除，
    /// 记在第二轮开头那一条后面。
    /// </summary>
    [Fact]
    public void 状态解除记一条_标记到期_格挡到自己下一回合()
    {
        var battle = Start(TestBattles.NoRolls, studentKnows: [BriefMark]);
        var (jin, enemy) = (battle.Current, Enemy(battle));
        Assert.True(battle.UseSkill(jin.Defend!, jin).Used);
        battle.EndTurn();
        var student = battle.Current;
        var brief = student.Skills.Single(s => s.Id == BriefMark.Id);
        Assert.True(battle.UseSkill(brief, enemy).Used);

        battle.EndTurn();
        battle.EndTurn();

        Assert.Equal(
            [
                new BattleEvent.RoundStarted(1),
                new BattleEvent.StatusApplied(jin, jin.Defend!, jin, CombatStatusIds.Block, Layers: 1, Turns: null),
                new BattleEvent.StatusApplied(student, brief, enemy, CombatStatusIds.Marked, Layers: 1, Turns: 1),
                new BattleEvent.StatusRemoved(enemy, CombatStatusIds.Marked),
                new BattleEvent.RoundStarted(2),
                new BattleEvent.StatusRemoved(jin, CombatStatusIds.Block),
            ],
            battle.Log);
    }

    /// <summary>
    /// 自然恢复 HP 5、MP 2。烬花 5 点 MP 标记敌人，敌人打他 3 点。第二轮轮到烬：HP 回到上限只回了 3，MP 回 2。
    /// 学生与敌人一点都没少，轮到他们时都不记。
    /// </summary>
    [Fact]
    public void 轮到一个人时记他自然恢复了几点_回到上限为止_两项都没回不记()
    {
        var battle = Start(TestBattles.Rolls(0.0, NoCritical), hpRegen: 5, mpRegen: 2, basicAttack: TestBattles.BasicAttackDealing(3));
        var (jin, enemy) = (battle.Current, Enemy(battle));
        Assert.True(battle.UseSkill(jin.Skills.Single(s => s.Id == TestBattles.MarkTarget.Id), enemy).Used);
        battle.EndTurn();
        battle.EndTurn();
        Assert.True(battle.UseSkill(enemy.BasicAttack, jin).Used);
        Assert.Equal((97, 15), (jin.Hp, jin.Mp));

        EndRound(battle);

        Assert.Equal(new BattleEvent.Regenerated(jin, Hp: 3, Mp: 2), Assert.Single(battle.Log.OfType<BattleEvent.Regenerated>()));
        Assert.Equal((100, 17), (jin.Hp, jin.Mp));
    }

    /// <summary>只少了 MP 的人：回了 0 点 HP 那一项照样是 0，这一条照记。</summary>
    [Fact]
    public void 回满了一点没回的那一项是0()
    {
        var battle = Start(TestBattles.NoRolls, hpRegen: 5, mpRegen: 2);
        var (jin, enemy) = (battle.Current, Enemy(battle));
        Assert.True(battle.UseSkill(jin.Skills.Single(s => s.Id == TestBattles.MarkTarget.Id), enemy).Used);

        EndRound(battle);

        Assert.Equal(new BattleEvent.Regenerated(jin, Hp: 0, Mp: 2), Assert.Single(battle.Log.OfType<BattleEvent.Regenerated>()));
    }

    /// <summary>一下打 1000：敌人倒下记在打倒他的那一下后面；这是讨伐那一间屋，敌人死光就分出了胜负。</summary>
    [Fact]
    public void 有人倒下记一条_记在打倒他的那一下后面()
    {
        var battle = Start(TestBattles.Rolls(0.0, NoCritical), basicAttack: TestBattles.BasicAttackDealing(1000));
        var (jin, enemy) = (battle.Current, Enemy(battle));

        Assert.True(battle.UseSkill(jin.BasicAttack, enemy).Used);

        Assert.Equal(
            [
                new BattleEvent.RoundStarted(1),
                new BattleEvent.Struck(jin, jin.BasicAttack, enemy, HitPercent: 80, Roll: 1, new Strike(Hit: true, Critical: false, Damage: 1000)),
                new BattleEvent.Downed(enemy),
            ],
            battle.Log);
        Assert.Equal(BattleOutcome.Victory, battle.Outcome);
    }

    /// <summary>走路不进日志；指挥记一条给学生挂上受到指挥（工作区根 desc/文本展示规则.md 的「战斗日志」）。</summary>
    [Fact]
    public void 走路不记_指挥记一条挂上受到指挥()
    {
        var battle = Start(TestBattles.NoRolls);
        var (jin, student) = (battle.Current, battle.Combatants.Single(c => c.Character.Id == "xuesheng"));

        Assert.NotNull(battle.MoveTo(new GridCell(1, 0)));
        TestBattles.CommandOn(battle, student);

        Assert.Equal(
            [
                new BattleEvent.RoundStarted(1),
                new BattleEvent.StatusApplied(jin, TestBattles.Command, student, CombatStatusIds.Commanded, Layers: 1, Turns: null),
            ],
            battle.Log);
    }

    /// <summary>每一场一份：打过一场再开一场，新的那一场只有它自己的第一轮那一条。</summary>
    [Fact]
    public void 只记这一场()
    {
        var first = Start(TestBattles.Rolls(0.0, NoCritical));
        Assert.True(first.UseSkill(first.Current.BasicAttack, Enemy(first)).Used);

        var second = Start(TestBattles.NoRolls);

        Assert.Equal([new BattleEvent.RoundStarted(1)], second.Log);
        Assert.Equal(2, first.Log.Count);
    }

    /// <summary>那一间屋开打：烬与学生另外会给的那几个技能，普通攻击每下给的那么多（不给是 30），自然恢复给的那么多（不给是 0）。</summary>
    private static Battle Start(
        Func<double> roll,
        SkillDefinition[]? jinKnows = null,
        SkillDefinition[]? studentKnows = null,
        double hpRegen = 0,
        double mpRegen = 0,
        SkillDefinition? basicAttack = null)
    {
        var (forJin, forStudent) = (jinKnows ?? [], studentKnows ?? []);
        var jin = TestBattles.Character("jin", agility: 9) with { SkillIds = [TestBattles.BasicAttack.Id, .. forJin.Select(s => s.Id)] };
        var student = TestBattles.Character("xuesheng") with { SkillIds = [TestBattles.BasicAttack.Id, .. forStudent.Select(s => s.Id)] };
        var panel = TestBattles.FlatPanel(
            hp: 100, defense: 0, hitRate: 0.9, dodgeRate: 0.2, critChance: 0.25, critMultiplier: 1.5, mp: 20, hpRegen: hpRegen, mpRegen: mpRegen);
        return TestBattles.Start(
            6,
            3,
            [
                (jin, CombatSide.Ally, new GridCell(0, 0)),
                (student, CombatSide.Ally, new GridCell(0, 2)),
                (TestBattles.Character("diren1"), CombatSide.Enemy, new GridCell(1, 1)),
            ],
            roll,
            TestBattles.Config(panel: panel),
            [basicAttack ?? Thirty, .. forJin, .. forStudent]);
    }

    private static Combatant Enemy(Battle battle) => battle.Combatants.Single(c => c.Side == CombatSide.Enemy);

    /// <summary>一直结束回合，直到下一轮开始。</summary>
    private static void EndRound(Battle battle)
    {
        var round = battle.Round;
        while (battle.Round == round)
        {
            battle.EndTurn();
        }
    }
}
