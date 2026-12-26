using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 最低一档的 AI：HP 过低先给自己治疗；不然先打这一回合打得着的，敌人先打学生、学生都打不着才打烬；谁都打不着就朝最近的走，
/// 然后防御，不会防御的不防。
/// </summary>
/// <remarks>
/// 每个人的面板都一样：HP 100、防御 20、命中率 0.9、闪避率 0.2、暴击几率 0.25、暴击倍率 1.5；普通攻击的伤害式子是 40，
/// 挨着命中是 30 点。随机源一下给 0、一下给 0.99：命中、不暴击。
/// </remarks>
public class BattleAiTests
{
    private static readonly CombatConfig SamePanels = TestBattles.Config(
        panel: TestBattles.FlatPanel(hp: 100, defense: 20, hitRate: 0.9, dodgeRate: 0.2, critChance: 0.25, critMultiplier: 1.5));

    [Fact]
    public void 学生打最近的敌人_站着就打得着就不走()
    {
        var battle = Start(8, 5, [Jin(new(0, 0)), Student("xuesheng", 6, new(3, 2)), Foe("diren1", 5, new(4, 2)), Foe("diren2", 4, new(6, 2))]);
        battle.EndTurn();
        var (student, near) = (battle.Current, Get(battle, "diren1"));

        var steps = BattleAi.PlayTurn(battle);

        var cast = Assert.IsType<AiCast>(Assert.Single(steps));
        Assert.Equal((student, student.BasicAttack, near), (cast.Actor, cast.Skill, cast.Target));
        Assert.Equal(new Strike(Hit: true, Critical: false, Damage: 30), Assert.Single(cast.Use.Strikes).Strike);
        Assert.Equal(70, near.Hp);
        Assert.Same(near, battle.Current);
    }

    [Fact]
    public void 学生打不着就走过去再打()
    {
        var battle = Start(8, 5, [Jin(new(0, 0)), Student("xuesheng", 6, new(0, 2)), Foe("diren1", 5, new(4, 2)), Foe("diren2", 4, new(7, 4))]);
        battle.EndTurn();
        var near = Get(battle, "diren1");

        var steps = BattleAi.PlayTurn(battle);

        Assert.Equal(2, steps.Count);
        var walk = Assert.IsType<AiWalk>(steps[0]);
        Assert.Equal(1, GridDistance.Between(walk.Path[^1], near.Cell));
        Assert.Same(near, Assert.IsType<AiCast>(steps[1]).Target);
        Assert.Equal(70, near.Hp);
    }

    [Fact]
    public void 敌人先打这一回合打得着的学生_烬挨着也不打烬()
    {
        var battle = Start(8, 3, [Jin(new(0, 0)), Student("xuesheng", 6, new(4, 0)), Foe("diren1", 5, new(1, 0))]);
        var (jin, student) = (battle.Current, Get(battle, "xuesheng"));
        battle.EndTurn();
        battle.EndTurn();

        var steps = BattleAi.PlayTurn(battle);

        Assert.IsType<AiWalk>(steps[0]);
        Assert.Same(student, Assert.IsType<AiCast>(steps[1]).Target);
        Assert.Equal(70, student.Hp);
        Assert.Equal(100, jin.Hp);
    }

    [Fact]
    public void 学生都打不着才打烬()
    {
        var battle = Start(12, 3, [Jin(new(0, 0)), Student("xuesheng", 6, new(11, 2)), Foe("diren1", 5, new(1, 0))]);
        var jin = battle.Current;
        battle.EndTurn();
        battle.EndTurn();

        var steps = BattleAi.PlayTurn(battle);

        Assert.Same(jin, Assert.IsType<AiCast>(Assert.Single(steps)).Target);
        Assert.Equal(70, jin.Hp);
    }

    [Fact]
    public void 谁都打不着就朝走过去最近的那个对面的人走_能走多远走多远_然后防御()
    {
        // 敌人到学生旁边要走 9 格，到烬旁边要走 12 格，这一回合只有 5 点行动力。
        var battle = Start(14, 3, [Jin(new(0, 0)), Student("xuesheng", 6, new(3, 2)), Foe("diren1", 5, new(13, 1))], roll: TestBattles.NoRolls);
        var (jin, student) = (battle.Current, Get(battle, "xuesheng"));
        battle.EndTurn();
        battle.EndTurn();
        var enemy = battle.Current;

        var steps = BattleAi.PlayTurn(battle);

        Assert.Equal(2, steps.Count);
        Assert.Equal(5, Assert.IsType<AiWalk>(steps[0]).Path.Count);
        Assert.Equal(5, GridDistance.Between(enemy.Cell, student.Cell));
        var cast = Assert.IsType<AiCast>(steps[1]);
        Assert.Equal((enemy.Defend, enemy), (cast.Skill, cast.Target));
        Assert.Contains(CombatStatusIds.Block, enemy.Statuses);
        Assert.Same(jin, battle.Current);
    }

    [Fact]
    public void 走不过去也打不着就原地防御()
    {
        // 第 3 列一整列是墙，敌人在墙的另一边。
        var battle = Start(
            7,
            3,
            [Jin(new(0, 0)), Student("xuesheng", 6, new(0, 2)), Foe("diren1", 5, new(6, 1))],
            roll: TestBattles.NoRolls,
            walls: [new(3, 0), new(3, 1), new(3, 2)]);
        battle.EndTurn();
        battle.EndTurn();
        var enemy = battle.Current;

        var steps = BattleAi.PlayTurn(battle);

        Assert.Same(enemy.Defend, Assert.IsType<AiCast>(Assert.Single(steps)).Skill);
        Assert.Equal(new GridCell(6, 1), enemy.Cell);
    }

    [Fact]
    public void 角色定义上没写防御的敌人_打不着也不防()
    {
        var bare = TestBattles.Character("diren1", agility: 5) with { SkillIds = [TestBattles.BasicAttack.Id] };
        var battle = Start(14, 3, [Jin(new(0, 0)), Student("xuesheng", 6, new(3, 2)), (bare, CombatSide.Enemy, new(13, 1))], roll: TestBattles.NoRolls);
        battle.EndTurn();
        battle.EndTurn();
        var enemy = battle.Current;
        Assert.Null(enemy.Defend);

        var steps = BattleAi.PlayTurn(battle);

        Assert.IsType<AiWalk>(Assert.Single(steps));
        Assert.Empty(enemy.Statuses);
        Assert.NotSame(enemy, battle.Current);
    }

    /// <summary>
    /// 没被接管的学生 HP 低于上限的 30%（战斗配置里那一条线）时，先给自己放紧急治疗：放了就用掉了这一回合那一件，
    /// 这一回合就此结束，挨着敌人也不打。面板给 MP 50、防御 0，敌人第一轮一下打掉他 75 点，剩 25；回 HP 上限的 25%，到 50，
    /// MP 付 20 再回上限的 10%，到 35。
    /// </summary>
    [Fact]
    public void HP过低的学生先给自己放紧急治疗_这一回合就此结束()
    {
        var battle = LowStudent(damage: 75, mp: 50, TestBattles.Rolls(0.0, 0.99, 0.99));
        var student = battle.Current;
        Assert.Equal(25, student.Hp);

        var steps = BattleAi.PlayTurn(battle);

        var cast = Assert.IsType<AiCast>(Assert.Single(steps));
        Assert.Equal((student, TestBattles.EmergencyTreatment.Id, student), (cast.Actor, cast.Skill.Id, cast.Target));
        Assert.Equal((50, 35), (student.Hp, student.Mp));
        Assert.NotSame(student, battle.Current);
    }

    /// <summary>HP 正好在那条线上不算过低；过低了但 MP 不够放紧急治疗，也照旧打挨着的敌人。</summary>
    [Theory]
    [InlineData(70, 50)]
    [InlineData(75, 19)]
    public void HP不低于那条线或者治疗放不了_照旧打人(int damage, int mp)
    {
        var battle = LowStudent(damage, mp, TestBattles.Rolls(0.0, 0.99, 0.0, 0.99));
        var student = battle.Current;

        var steps = BattleAi.PlayTurn(battle);

        Assert.Same(student.BasicAttack, Assert.IsType<AiCast>(Assert.Single(steps)).Skill);
        Assert.Equal(100 - damage, student.Hp);
    }

    /// <summary>
    /// 学生走过去打一下：走路不进日志，那一步记的条数与走之前一样；打的那一步记到打的那一下为止。引擎层播完一步才把日志写到那里。
    /// </summary>
    [Fact]
    public void 每一步记下做完时日志有几条()
    {
        var battle = Start(8, 5, [Jin(new(0, 0)), Student("xuesheng", 6, new(0, 2)), Foe("diren1", 5, new(4, 2)), Foe("diren2", 4, new(7, 4))]);
        battle.EndTurn();
        var before = battle.Log.Count;

        var steps = BattleAi.PlayTurn(battle);

        var (walk, cast) = (Assert.IsType<AiWalk>(steps[0]), Assert.IsType<AiCast>(steps[1]));
        Assert.Equal(before, walk.Logged);
        var struck = Assert.IsType<BattleEvent.Struck>(battle.Log[cast.Logged - 1]);
        Assert.Equal((cast.Actor, cast.Skill, cast.Target), (struck.Actor, struck.Skill, struck.Target));
        Assert.InRange(cast.Logged, before + 1, battle.Log.Count);
    }

    /// <summary>引擎层播完一步，技能栏上方那一行才写到这个数：走三格少三点，出手之后剩下的减半、向下取整。</summary>
    [Fact]
    public void 每一步记下做完还剩几点行动力_出手之后减半()
    {
        var battle = Start(8, 5, [Jin(new(0, 0)), Student("xuesheng", 6, new(0, 2)), Foe("diren1", 5, new(4, 2)), Foe("diren2", 4, new(7, 4))]);
        battle.EndTurn();
        var full = battle.Current.FullActionPoints;

        var steps = BattleAi.PlayTurn(battle);

        var (walk, cast) = (Assert.IsType<AiWalk>(steps[0]), Assert.IsType<AiCast>(steps[1]));
        Assert.Equal(3, walk.Path.Count);
        Assert.Equal(full - 3, walk.ActionPointsLeft);
        Assert.Equal((full - 3) / 2, cast.ActionPointsLeft);
    }

    /// <summary>
    /// 走完行动力用完、再防御就用完了这一回合，当场轮到下一个人：那一步记他自己剩的 0，不是这时候轮到的那个人的。
    /// </summary>
    [Fact]
    public void 用完这一回合的那一步记零_不记下一个人的行动力()
    {
        var battle = Start(14, 3, [Jin(new(0, 0)), Student("xuesheng", 6, new(3, 2)), Foe("diren1", 5, new(13, 1))], roll: TestBattles.NoRolls);
        var jin = battle.Current;
        battle.EndTurn();
        battle.EndTurn();

        var steps = BattleAi.PlayTurn(battle);

        Assert.Equal(0, Assert.IsType<AiWalk>(steps[0]).ActionPointsLeft);
        Assert.Equal(0, Assert.IsType<AiCast>(steps[1]).ActionPointsLeft);
        Assert.Same(jin, battle.Current);
        Assert.True(battle.ActionPoints > 0);
    }

    [Fact]
    public void 同一局面_同一串随机数_AI做的是同一件事()
    {
        var first = PlayRounds(seed: 7, rounds: 6);
        var again = PlayRounds(seed: 7, rounds: 6);

        Assert.Equal(first, again);
        Assert.Contains(first, step => step.Contains("走到", StringComparison.Ordinal));
        Assert.Contains(first, step => step.Contains("basic_attack", StringComparison.Ordinal));
    }

    /// <summary>烬每回合什么都不做，其余的人都交给 AI，打几轮，把每一步写成一行字。</summary>
    private static List<string> PlayRounds(int seed, int rounds)
    {
        var random = new Random(seed);
        var battle = Start(
            10,
            6,
            [
                Jin(new(0, 0)),
                Student("xuesheng", 6, new(1, 2)),
                Student("xuesheng2", 5, new(0, 4)),
                Foe("diren1", 5, new(8, 1)),
                Foe("diren2", 4, new(9, 4)),
            ],
            roll: random.NextDouble);
        var log = new List<string>();
        while (battle.Outcome is null && battle.Round <= rounds)
        {
            if (battle.Current.IsProtagonist)
            {
                battle.EndTurn();
                continue;
            }

            log.AddRange(BattleAi.PlayTurn(battle).Select(Describe));
        }

        log.Add($"收场：{battle.Outcome?.ToString() ?? "还在打"}");
        return log;
    }

    private static string Describe(AiStep step) => step switch
    {
        AiWalk walk => $"{walk.Actor.Index} 走到 {walk.Path[^1]}",
        AiCast cast => $"{cast.Actor.Index} 对 {cast.Target.Index} 放 {cast.Skill.Id}：{cast.Use}",
        _ => throw new ArgumentOutOfRangeException(nameof(step), step, "没见过的一步"),
    };

    private static Battle Start(
        int width,
        int height,
        (CharacterDefinition, CombatSide, GridCell)[] positions,
        Func<double>? roll = null,
        IReadOnlyCollection<GridCell>? walls = null) =>
        TestBattles.Start(width, height, positions, roll ?? HitNoCrit(), SamePanels, [TestBattles.BasicAttackDealing(40)], walls);

    /// <summary>
    /// 8 × 3 的一间屋：烬 (0,0)、学生 (3,1)、敌人 (4,1) 挨着学生；面板 HP 100、防御 0、命中率 1、闪避率 0，MP 照给的。
    /// 第一轮敌人用打这么多的普通攻击打学生一下，打到第二轮轮到学生、还没让 AI 动。
    /// </summary>
    private static Battle LowStudent(int damage, int mp, Func<double> roll)
    {
        var config = TestBattles.Config(
            panel: TestBattles.FlatPanel(hp: 100, mp: mp, defense: 0, hitRate: 1, dodgeRate: 0, critChance: 0.25, critMultiplier: 1.5));
        var battle = TestBattles.Start(
            8, 3, [Jin(new(0, 0)), Student("xuesheng", 6, new(3, 1)), Foe("diren1", 5, new(4, 1))], roll, config,
            [TestBattles.BasicAttackDealing(damage)]);
        var student = Get(battle, "xuesheng");
        battle.EndTurn();
        battle.EndTurn();
        Assert.True(battle.UseSkill(battle.Current.BasicAttack, student).Used);
        battle.EndTurn();
        battle.EndTurn();
        Assert.Same(student, battle.Current);
        return battle;
    }

    /// <summary>一下给 0、一下给 0.99：每一下都命中、不暴击。AI 命中了才掷暴击，所以两个数正好一对一对用掉。</summary>
    private static Func<double> HitNoCrit()
    {
        var next = 0;
        return () => next++ % 2 == 0 ? 0.0 : 0.99;
    }

    private static (CharacterDefinition, CombatSide, GridCell) Jin(GridCell cell) => (TestBattles.Character("jin", agility: 9), CombatSide.Ally, cell);

    private static (CharacterDefinition, CombatSide, GridCell) Student(string id, int agility, GridCell cell) =>
        (TestBattles.Character(id, agility: agility), CombatSide.Ally, cell);

    private static (CharacterDefinition, CombatSide, GridCell) Foe(string id, int agility, GridCell cell) =>
        (TestBattles.Character(id, agility: agility), CombatSide.Enemy, cell);

    private static Combatant Get(Battle battle, string id) => battle.Combatants.Single(c => c.Character.Id == id);
}
