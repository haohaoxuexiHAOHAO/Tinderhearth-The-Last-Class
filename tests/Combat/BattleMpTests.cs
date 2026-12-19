using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 技能消耗 MP 与自然恢复：开打时 MP 是满的，放技能扣它写的 MP，不够的被拒、原因单独一种，技能栏与 AI 照同一道判断；
/// 自己的回合开始时、与行动力回满同一刻，HP 与 MP 各回一次，都不超过上限，倒下的人不回。
/// </summary>
/// <remarks>
/// 每个人的面板都一样：HP 100、MP 10、没有防御、命中率 1、闪避率 0、不暴击；自然恢复每回合 HP 5、MP 2，用例要别的数时另给。
/// 一间 6 × 3 的屋：烬 (0,0)、学生 (0,2)、敌人 (1,1) 斜着挨着他们两个，出手顺序烬、学生、敌人。烬另外会一个打人的技能「灵击」，
/// 花 4 点 MP、每下 10；普通攻击每下 30。命中掷 0 就中、掷 0.99 就不中；命中了还要再掷一次暴击，掷什么都不暴击。
/// </remarks>
public class BattleMpTests
{
    private const double Hit = 0.0;
    private const double Miss = 0.99;
    private const double NoCritical = 0.5;

    /// <summary>不是普通攻击、要花 MP 的一个打人的技能。</summary>
    private static readonly SkillDefinition Spark = TestBattles.BasicAttack with
    {
        Id = "spark",
        NameKey = "skill.spark.name",
        DescriptionKey = "skill.spark.description",
        IsBasicAttack = false,
        BasicAttackOrder = null,
        MpCost = 4,
        Damage = TestBattles.Hits(10),
    };

    private static readonly SkillDefinition Thirty = TestBattles.BasicAttackDealing(30);

    /// <summary>第一回合开始时也照常回，只是 HP 与 MP 本来就满，回的那一下不超过上限。</summary>
    [Fact]
    public void 开打时MP等于MP上限()
    {
        var battle = Start(TestBattles.NoRolls);

        Assert.All(battle.Combatants, c => Assert.Equal((c.Panel.MpMax, c.Panel.HpMax), (c.Mp, c.Hp)));
        Assert.Equal(10, battle.Current.Mp);
    }

    /// <summary>出手那一下付 MP，打没打中都不退：灵击没中，烬的 MP 照样从 10 扣到 6。</summary>
    [Fact]
    public void 施放一个技能扣它写的MP_没打中也不退()
    {
        var battle = Start(TestBattles.Rolls(Miss));
        var jin = battle.Current;

        var use = battle.UseSkill(Spark, Enemy(battle));

        Assert.False(Assert.Single(use.Strikes).Strike.Hit);
        Assert.Equal(6, jin.Mp);
    }

    /// <summary>
    /// 灵击花 12 点，烬只有 10 点：放不了，原因是 MP 不够，不看对谁放也是这一句，技能栏上那一格就照这一道换成不可用那一张。
    /// 被拒的那一下什么都不改，也不掷骰；普通攻击照常放得了。
    /// </summary>
    [Fact]
    public void MP不够的技能被拒_原因单独一种_什么都不改也不掷骰()
    {
        var costly = Spark with { MpCost = 12 };
        var battle = Start(TestBattles.NoRolls, skill: costly);
        var (jin, enemy) = (battle.Current, Enemy(battle));

        Assert.Equal(SkillRefusal.NotEnoughMp, battle.RefusalFor(costly));
        Assert.Equal(SkillRefusal.NotEnoughMp, battle.RefusalFor(costly, enemy));
        var use = battle.UseSkill(costly, enemy);

        Assert.Equal(SkillRefusal.NotEnoughMp, use.Refusal);
        Assert.Empty(use.Strikes);
        Assert.Equal((10, 100), (jin.Mp, enemy.Hp));
        Assert.Equal((jin.FullActionPoints, false, 0), (battle.ActionPoints, battle.TurnActionUsed, jin.CooldownLeft(costly)));
        Assert.Null(battle.RefusalFor(jin.BasicAttack));
    }

    /// <summary>灵击花 6 点、MP 每回合回 1：放了剩 4；下一回合回到 5 还不够，它放不了；再下一回合回到 6，又放得了。</summary>
    [Fact]
    public void MP不够时那个技能放不了_回够了又放得了()
    {
        var spell = Spark with { MpCost = 6 };
        var battle = Start(TestBattles.Rolls(Miss), skill: spell, mpRegen: 1);
        var jin = battle.Current;

        Assert.True(battle.UseSkill(spell, Enemy(battle)).Used);
        Assert.Equal(4, jin.Mp);
        NextTurnOf(battle, jin);
        Assert.Equal((5, SkillRefusal.NotEnoughMp), (jin.Mp, battle.RefusalFor(spell)));
        NextTurnOf(battle, jin);

        Assert.Equal(6, jin.Mp);
        Assert.Null(battle.RefusalFor(spell));
    }

    /// <summary>
    /// 烬放灵击剩 6 点 MP；轮到学生、轮到敌人时他都不回；敌人打他 30 剩 70。下一轮轮到他自己，行动力回满的同一刻，
    /// HP 回 5 到 75、MP 回 2 到 8，各回一次。
    /// </summary>
    [Fact]
    public void 自己的回合开始时_与行动力回满同一刻_HP与MP各回一次()
    {
        var battle = Start(TestBattles.Rolls(Miss, Hit, NoCritical));
        var (jin, enemy) = (battle.Current, Enemy(battle));
        Assert.True(battle.UseSkill(Spark, enemy).Used);

        battle.EndTurn();
        Assert.Equal((100, 6), (jin.Hp, jin.Mp));
        battle.EndTurn();
        Assert.Same(enemy, battle.Current);
        Assert.True(battle.UseSkill(enemy.BasicAttack, jin).Used);
        Assert.Equal((70, 6), (jin.Hp, jin.Mp));

        battle.EndTurn();

        Assert.Same(jin, battle.Current);
        Assert.Equal((75, 8), (jin.Hp, jin.Mp));
        Assert.Equal(jin.FullActionPoints, battle.ActionPoints);
    }

    /// <summary>灵击花 1 点、敌人打 3 点：轮到烬时 HP 97 加 5、MP 9 加 2，都只回到上限 100 与 10。</summary>
    [Fact]
    public void 自然恢复不超过上限()
    {
        var spell = Spark with { MpCost = 1 };
        var battle = Start(TestBattles.Rolls(Miss, Hit, NoCritical), skill: spell, basicAttack: TestBattles.BasicAttackDealing(3));
        var (jin, enemy) = (battle.Current, Enemy(battle));
        Assert.True(battle.UseSkill(spell, enemy).Used);
        NextTurnOf(battle, enemy);
        Assert.True(battle.UseSkill(enemy.BasicAttack, jin).Used);
        Assert.Equal((97, 9), (jin.Hp, jin.Mp));

        NextTurnOf(battle, jin);

        Assert.Equal((100, 10), (jin.Hp, jin.Mp));
    }

    /// <summary>
    /// 敌人一下打倒学生甲；学生乙还站着，这一场接着打。之后两轮学生甲都轮不到自己的回合，HP 一直是 0，不会自己回血站起来。
    /// </summary>
    [Fact]
    public void 倒下的人轮不到自己的回合_不回血也不站起来()
    {
        var battle = TestBattles.Start(
            6,
            3,
            [
                (TestBattles.Character("jin"), CombatSide.Ally, new GridCell(0, 0)),
                (TestBattles.Character("xuesheng"), CombatSide.Ally, new GridCell(0, 2)),
                (TestBattles.Character("xuesheng2"), CombatSide.Ally, new GridCell(5, 2)),
                (TestBattles.Character("diren1"), CombatSide.Enemy, new GridCell(1, 1)),
            ],
            TestBattles.Rolls(Hit, NoCritical),
            Config(),
            [TestBattles.BasicAttackDealing(1000)]);
        var (student, enemy) = (Get(battle, "xuesheng"), Get(battle, "diren1"));
        NextTurnOf(battle, enemy);
        Assert.True(battle.UseSkill(enemy.BasicAttack, student).Used);
        Assert.True(student.IsDown);

        while (battle.Round < 4)
        {
            battle.EndTurn();
        }

        Assert.Equal(0, student.Hp);
        Assert.DoesNotContain(student, battle.Order);
        Assert.Null(battle.Outcome);
    }

    /// <summary>
    /// 敌人挨着学生，普通攻击要花 5 点 MP：MP 上限 5 的敌人打他，MP 扣到 0；MP 上限 1 的不打，原地防御，MP 不动。
    /// 数据里普通攻击不许写 MP（技能定义载入时就拒），这里直接造一个，只为看 AI 挑技能照的是不是同一道判断。
    /// </summary>
    [Theory]
    [InlineData(5, true)]
    [InlineData(1, false)]
    public void AI不选MP不够的技能(int mpMax, bool attacks)
    {
        var battle = TestBattles.Start(
            6,
            3,
            [
                (TestBattles.Character("jin"), CombatSide.Ally, new GridCell(0, 0)),
                (TestBattles.Character("xuesheng"), CombatSide.Ally, new GridCell(4, 2)),
                (TestBattles.Character("diren1"), CombatSide.Enemy, new GridCell(5, 2)),
            ],
            attacks ? TestBattles.Rolls(Hit, NoCritical) : TestBattles.NoRolls,
            Config(mp: mpMax),
            [Thirty with { MpCost = 5 }]);
        var enemy = Get(battle, "diren1");
        NextTurnOf(battle, enemy);

        var cast = Assert.IsType<AiCast>(Assert.Single(BattleAi.PlayTurn(battle)));

        Assert.Equal(attacks ? enemy.BasicAttack : enemy.Defend, cast.Skill);
        Assert.Equal(attacks ? 0 : mpMax, enemy.Mp);
    }

    /// <summary>那一间屋开打：烬另外会给的那个技能（不给就是灵击），普通攻击每下给的那么多（不给就是 30）。</summary>
    private static Battle Start(
        Func<double> roll, SkillDefinition? skill = null, double mpRegen = 2, SkillDefinition? basicAttack = null)
    {
        var spell = skill ?? Spark;
        var jin = TestBattles.Character("jin") with { SkillIds = [TestBattles.BasicAttack.Id, spell.Id] };
        return TestBattles.Start(
            6,
            3,
            [
                (jin, CombatSide.Ally, new GridCell(0, 0)),
                (TestBattles.Character("xuesheng"), CombatSide.Ally, new GridCell(0, 2)),
                (TestBattles.Character("diren1"), CombatSide.Enemy, new GridCell(1, 1)),
            ],
            roll,
            Config(mpRegen: mpRegen),
            [basicAttack ?? Thirty, spell]);
    }

    /// <summary>HP 100、MP 给的那么多（不给是 10）、没有防御、命中率 1、闪避率 0、不暴击；自然恢复 HP 给的那么多、MP 给的那么多。</summary>
    private static CombatConfig Config(double mp = 10, double hpRegen = 5, double mpRegen = 2) => TestBattles.Config(
        panel: TestBattles.FlatPanel(
            hp: 100, defense: 0, hitRate: 1, dodgeRate: 0, critChance: 0, critMultiplier: 1, mp: mp, hpRegen: hpRegen, mpRegen: mpRegen));

    private static Combatant Enemy(Battle battle) => battle.Combatants.Single(c => c.Side == CombatSide.Enemy);

    private static Combatant Get(Battle battle, string id) => battle.Combatants.Single(c => c.Character.Id == id);

    /// <summary>结束回合，直到轮到这个人。</summary>
    private static void NextTurnOf(Battle battle, Combatant who)
    {
        do
        {
            battle.EndTurn();
        }
        while (battle.Current != who);
    }
}
