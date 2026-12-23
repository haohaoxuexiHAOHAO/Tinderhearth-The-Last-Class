using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 标记目标与「标记」：花 MP、有冷却、够得着 5 格、必中，挂上数据里写的层数与回合数；挂着的人闪避率按层数降低，
/// 瞄准时写的命中几率跟着变；剩几回合在他自己的回合结束时减 1，到 0 解除；再挂一次层数照加、到上限为止，剩几回合取长的；
/// AI 不放它。
/// </summary>
/// <remarks>
/// 每个人的面板都一样：HP 100、MP 20、没有防御、命中率 0.8、闪避率 0.3、不暴击。挨着时闪避乘 0.5，所以没标记时命中几率
/// 0.8 − 0.3 × 0.5 = 0.65；挂 1 层（每层 0.1）是 0.8 − 0.2 × 0.5 = 0.7。标记目标照测试那一份：花 5 MP、冷却 3、距离 5、
/// 1 层、3 回合。一间 8 × 3 的屋：烬 (0,0)、学生 (0,2)、敌人 (1,1) 斜着挨着他们两个，出手顺序烬、学生、敌人。
/// 「轻标记」挂 1 层 1 回合，「重标记」挂 2 层 5 回合，都冷却 1、不花 MP，只有学生会，用来看再挂一次怎么叠。
/// </remarks>
public class BattleMarkTests
{
    private static readonly SkillDefinition Brief = TestBattles.MarkTarget with
    {
        Id = "brief_mark",
        Cooldown = 1,
        MpCost = 0,
        TargetStatus = TestBattles.Marks(layers: 1, turns: 1),
    };

    private static readonly SkillDefinition Deep = TestBattles.MarkTarget with
    {
        Id = "deep_mark",
        Cooldown = 1,
        MpCost = 0,
        TargetStatus = TestBattles.Marks(layers: 2, turns: 5),
    };

    /// <summary>敌人 (5,1) 隔 5 格，敌人 (6,1) 隔 6 格。标记目标不掷骰：随机源一个数都不给。</summary>
    [Fact]
    public void 标记目标花5MP_冷却3_够得着5格_必中_挂上数据里写的层数与回合数()
    {
        var battle = Start(TestBattles.NoRolls, [Foe("diren1", 5, 1), Foe("diren2", 6, 1)]);
        var (jin, near, far) = (battle.Current, Get(battle, "diren1"), Get(battle, "diren2"));
        var mark = jin.Skills.Single(s => s.Id == TestBattles.MarkTarget.Id);

        Assert.Equal(SkillRefusal.OutOfRange, battle.RefusalFor(mark, far));
        var use = battle.UseSkill(mark, near);

        Assert.True(use.Used);
        Assert.Empty(use.Strikes);
        Assert.Equal((15, 3), (jin.Mp, jin.CooldownLeft(mark)));
        Assert.Contains(CombatStatusIds.Marked, near.Statuses);
        Assert.Equal((1, 3), (near.StackOf(CombatStatusIds.Marked)!.Layers, near.StackOf(CombatStatusIds.Marked)!.TurnsLeft));
        Assert.Null(far.StackOf(CombatStatusIds.Marked));
    }

    /// <summary>人人都会：每个上场的人技能栏上都有它，排在防御后面。</summary>
    [Fact]
    public void 人人都会标记目标_排在防御后面()
    {
        var battle = Start(TestBattles.NoRolls);

        Assert.All(battle.Combatants, c => Assert.Equal(
            [c.BasicAttack.Id, TestBattles.Defend.Id, TestBattles.MarkTarget.Id], c.Skills.Take(3).Select(s => s.Id)));
    }

    /// <summary>烬标记挨着的敌人：他的闪避率从 0.3 降到 0.2，烬与学生瞄他写的命中几率都从 0.65 变成 0.7。</summary>
    [Fact]
    public void 挂着标记的人闪避率按层数降低_瞄准时写的命中几率跟着变()
    {
        var battle = Start(TestBattles.NoRolls);
        var (jin, enemy) = (battle.Current, Enemy(battle));
        Assert.Equal(0.65, battle.Preview(jin.BasicAttack, enemy)!.HitChance, precision: 10);

        Mark(battle, enemy);

        Assert.Equal(0.2, enemy.PanelNow(TestBattles.Statuses.StackRatio).DodgeRate, precision: 10);
        Assert.Equal(0.3, enemy.Panel.DodgeRate, precision: 10);
        Assert.Equal(0.7, battle.Preview(jin.BasicAttack, enemy)!.HitChance, precision: 10);
        battle.EndTurn();
        var student = battle.Current;
        Assert.Equal(0.7, battle.Preview(student.BasicAttack, enemy)!.HitChance, precision: 10);
    }

    /// <summary>
    /// 闪避率只有 0.05 的敌人挂上 1 层：闪避率降到 −0.05 照减，命中几率 0.8 + 0.025 = 0.825；只在算出命中几率之后才限制在上下限之间
    /// （工作区根 desc/角色面板.md 的「面板上的每一项」）。
    /// </summary>
    [Fact]
    public void 闪避率减到0以下照减_命中几率最后才限制()
    {
        var nimbleLess = TestBattles.Config(panel: Panel(dodgeRate: 0.05));
        var battle = Start(TestBattles.NoRolls, config: nimbleLess);
        var (jin, enemy) = (battle.Current, Enemy(battle));

        Mark(battle, enemy);

        Assert.Equal(-0.05, enemy.PanelNow(TestBattles.Statuses.StackRatio).DodgeRate, precision: 10);
        Assert.Equal(0.825, battle.Preview(jin.BasicAttack, enemy)!.HitChance, precision: 10);
    }

    /// <summary>
    /// 烬在第一轮标记敌人，3 回合：学生的回合结束不减；敌人自己的回合结束各减 1，挂上的那一轮也算，第一、二、三轮各一次，
    /// 第三轮他的回合结束时解除，命中几率回到 0.65。
    /// </summary>
    [Fact]
    public void 剩几回合在持有者自己的回合结束时减1_挂上的那一轮也算_到0解除()
    {
        var battle = Start(TestBattles.NoRolls);
        var (jin, enemy) = (battle.Current, Enemy(battle));
        Mark(battle, enemy);
        var marked = enemy.StackOf(CombatStatusIds.Marked)!;

        battle.EndTurn();
        Assert.Equal(3, marked.TurnsLeft);
        battle.EndTurn();
        Assert.Same(enemy, battle.Current);
        battle.EndTurn();
        Assert.Equal(2, marked.TurnsLeft);
        EndRound(battle);
        Assert.Equal(1, marked.TurnsLeft);
        EndRound(battle);

        Assert.Null(enemy.StackOf(CombatStatusIds.Marked));
        Assert.DoesNotContain(CombatStatusIds.Marked, enemy.Statuses);
        Assert.Equal(0.65, battle.Preview(jin.BasicAttack, enemy)!.HitChance, precision: 10);
    }

    /// <summary>
    /// 第一轮烬挂 1 层 3 回合，学生再挂 1 层 1 回合：2 层，剩几回合取长的那个，还是 3。敌人回合结束剩 2；第二轮学生挂 2 层 5 回合：
    /// 4 层，剩 5 回合，不是相加的 7。4 层每层 0.1 一共降 0.3439，闪避率剩 −0.0439。
    /// </summary>
    [Fact]
    public void 再挂一次层数照加_剩几回合取长的那个_不相加()
    {
        var battle = Start(TestBattles.NoRolls, studentKnows: [Brief, Deep]);
        var enemy = Enemy(battle);
        Mark(battle, enemy);
        battle.EndTurn();
        Assert.True(battle.UseSkill(Brief, enemy).Used);
        var marked = enemy.StackOf(CombatStatusIds.Marked)!;
        Assert.Equal((2, 3), (marked.Layers, marked.TurnsLeft));

        NextTurnOf(battle, Get(battle, "xuesheng"));
        Assert.Equal(2, marked.TurnsLeft);
        Assert.True(battle.UseSkill(Deep, enemy).Used);

        Assert.Equal((4, 5), (marked.Layers, marked.TurnsLeft));
        Assert.Equal(0.3 - 0.3439, enemy.PanelNow(TestBattles.Statuses.StackRatio).DodgeRate, precision: 10);
    }

    /// <summary>
    /// 「标记」最多叠 3 层时：烬 1 层、学生 2 层，叠满；下一轮学生再挂 2 层，还是 3 层，剩几回合照样刷新成 5。
    /// </summary>
    [Fact]
    public void 层数到最多叠加为止_叠满之后再挂也照样刷新剩几回合()
    {
        var threeAtMost = TestBattles.Config(
            panel: Panel(),
            statuses: TestBattles.Statuses with
            {
                MaxLayers = new Dictionary<string, int>(TestBattles.Statuses.MaxLayers) { [CombatStatusIds.Marked] = 3 },
            });
        var battle = Start(TestBattles.NoRolls, config: threeAtMost, studentKnows: [Deep]);
        var enemy = Enemy(battle);
        Mark(battle, enemy);
        battle.EndTurn();
        Assert.True(battle.UseSkill(Deep, enemy).Used);
        var marked = enemy.StackOf(CombatStatusIds.Marked)!;
        Assert.Equal((3, 5), (marked.Layers, marked.TurnsLeft));
        NextTurnOf(battle, Get(battle, "xuesheng"));
        Assert.Equal(4, marked.TurnsLeft);

        Assert.True(battle.UseSkill(Deep, enemy).Used);

        Assert.Equal((3, 5), (marked.Layers, marked.TurnsLeft));
    }

    /// <summary>
    /// 敌人每回合只能走 1 格，离学生 3 格：这一回合打不着谁，标记目标倒是够得着、MP 也够。AI 照最低一档，不放它，朝学生走一格再防御。
    /// </summary>
    [Fact]
    public void AI照旧只用普通攻击与防御_不放标记目标()
    {
        var battle = Start(
            TestBattles.NoRolls,
            [(TestBattles.Character("diren1", actionPoints: 1), CombatSide.Enemy, new GridCell(3, 2))]);
        var enemy = Enemy(battle);
        NextTurnOf(battle, enemy);
        Assert.Null(battle.RefusalFor(enemy.Skills.Single(s => s.Id == TestBattles.MarkTarget.Id), Get(battle, "xuesheng")));

        var steps = BattleAi.PlayTurn(battle);

        Assert.IsType<AiWalk>(steps[0]);
        Assert.Equal(enemy.Defend, Assert.IsType<AiCast>(Assert.Single(steps.OfType<AiCast>())).Skill);
    }

    /// <summary>
    /// 一间 8 × 3 的屋：烬 (0,0)、学生 (0,2)，再摆给的那几个敌人（不给就是 (1,1) 那一个）。学生另外会给的那几个技能。
    /// </summary>
    private static Battle Start(
        Func<double> roll,
        (CharacterDefinition, CombatSide, GridCell)[]? foes = null,
        CombatConfig? config = null,
        SkillDefinition[]? studentKnows = null)
    {
        var extra = studentKnows ?? [];
        var student = TestBattles.Character("xuesheng") with { SkillIds = [TestBattles.BasicAttack.Id, .. extra.Select(s => s.Id)] };
        return TestBattles.Start(
            8,
            3,
            [
                (TestBattles.Character("jin"), CombatSide.Ally, new GridCell(0, 0)),
                (student, CombatSide.Ally, new GridCell(0, 2)),
                .. foes ?? [Foe("diren1", 1, 1)],
            ],
            roll,
            config ?? TestBattles.Config(panel: Panel()),
            extra);
    }

    /// <summary>HP 100、MP 20、没有防御、命中率 0.8、闪避率给的那么多（不给是 0.3）、不暴击。</summary>
    private static CombatPanelConfig Panel(double dodgeRate = 0.3) =>
        TestBattles.FlatPanel(hp: 100, defense: 0, hitRate: 0.8, dodgeRate: dodgeRate, critChance: 0, critMultiplier: 1, mp: 20);

    /// <summary>轮到的那个人用标记目标标记这个人。</summary>
    private static void Mark(Battle battle, Combatant target)
    {
        var mark = battle.Current.Skills.Single(s => s.Id == TestBattles.MarkTarget.Id);
        Assert.True(battle.UseSkill(mark, target).Used);
    }

    private static (CharacterDefinition, CombatSide, GridCell) Foe(string id, int x, int y) =>
        (TestBattles.Character(id), CombatSide.Enemy, new GridCell(x, y));

    private static Combatant Enemy(Battle battle) => battle.Combatants.First(c => c.Side == CombatSide.Enemy);

    private static Combatant Get(Battle battle, string id) => battle.Combatants.Single(c => c.Character.Id == id);

    /// <summary>结束回合，直到又轮到这个人。</summary>
    private static void NextTurnOf(Battle battle, Combatant who)
    {
        do
        {
            battle.EndTurn();
        }
        while (battle.Current != who);
    }

    /// <summary>从这一轮开头的烬起，一直结束回合到下一轮又轮到烬：每个人过完一个自己的回合。</summary>
    private static void EndRound(Battle battle)
    {
        var round = battle.Round;
        while (battle.Round == round)
        {
            battle.EndTurn();
        }
    }
}
