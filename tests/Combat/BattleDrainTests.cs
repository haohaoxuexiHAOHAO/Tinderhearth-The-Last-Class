using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 掉血那四种：灼烧、流血在挂着的人自己的回合开始时扣 HP，中毒在他回合结束时扣 HP 与 MP，麻痹在他放完一个技能时掷一次、
/// 中了扣 HP。扣几点是几层叠起来的那么多、向下取整，屏障不挡、格挡不减；回合开始时先扣再自然恢复；扣到 0 当场倒下，
/// 这一回合跳过，胜负照旧判，不算谁的击杀；叠满了照叠满的那几层扣。开打时挂着的不记日志。
/// </summary>
/// <remarks>
/// 每个人的面板都一样：HP 100、MP 40、不暴击，自然恢复不给就是 0。一间 8 × 3 的屋：烬 (0,0)、学生 (0,2)、敌人 (6,1)，
/// 谁都不挨着，出手顺序烬、学生、敌人；要第二个学生、第二个敌人的站 (1,2)、(7,2)，排在同一边的后面。
/// 开打时挂着的由用例给，回合由用例一个个结束，谁都不打。
/// </remarks>
public class BattleDrainTests
{
    private static readonly GridCell JinAt = new(0, 0);
    private static readonly GridCell StudentAt = new(0, 2);
    private static readonly GridCell EnemyAt = new(6, 1);
    private static readonly GridCell OtherStudentAt = new(1, 2);
    private static readonly GridCell OtherEnemyAt = new(7, 2);

    /// <summary>3 层、每层 4 点：4 + 3.6 + 3.24 = 10.84，扣 10 点；轮到他之前一点都不扣。</summary>
    [Fact]
    public void 灼烧在他自己的回合开始时扣HP_几层照叠加的式子算_向下取整()
    {
        var battle = Start(At(EnemyAt, TestBattles.Holding(CombatStatusIds.Burn, layers: 3)));
        var enemy = Enemy(battle);
        battle.EndTurn();
        Assert.Equal(100, enemy.Hp);

        battle.EndTurn();

        Assert.Equal(enemy, battle.Current);
        Assert.Equal(90, enemy.Hp);
        var drained = Assert.Single(battle.Log.OfType<BattleEvent.StatusDrained>());
        Assert.Equal(new BattleEvent.StatusDrained(enemy, CombatStatusIds.Burn, 3, 10, 0, 90, 40), drained);
    }

    /// <summary>先挂流血、再挂灼烧：轮到他时照挂上的先后各扣一下，日志里各一条。</summary>
    [Fact]
    public void 流血也在回合开始时扣_两样都挂照挂上的先后各扣一下()
    {
        var battle = Start(At(
            EnemyAt,
            TestBattles.Holding(CombatStatusIds.Bleed, perLayer: 6),
            TestBattles.Holding(CombatStatusIds.Burn, perLayer: 4)));

        battle.EndTurn();
        battle.EndTurn();

        Assert.Equal(
            [(CombatStatusIds.Bleed, 6, 94), (CombatStatusIds.Burn, 4, 90)],
            battle.Log.OfType<BattleEvent.StatusDrained>().Select(d => (d.StatusId, d.Hp, d.HpAfter)));
    }

    /// <summary>2 层、每层 3 点：3 + 2.7 = 5.7，学生那一回合结束时 HP、MP 各扣 5 点；那一回合开始时不扣。</summary>
    [Fact]
    public void 中毒在他自己的回合结束时扣HP与MP_两样扣一样多_回合开始时不扣()
    {
        var battle = Start(At(StudentAt, TestBattles.Holding(CombatStatusIds.Poison, layers: 2, perLayer: 3)));
        var student = Student(battle);
        battle.EndTurn();
        Assert.Equal((100, 40), (student.Hp, student.Mp));

        battle.EndTurn();

        Assert.Equal((95, 35), (student.Hp, student.Mp));
        var drained = Assert.Single(battle.Log.OfType<BattleEvent.StatusDrained>());
        Assert.Equal((5, 5), (drained.Hp, drained.Mp));
    }

    /// <summary>
    /// 烬挂着 1 层、每层 10 点的中毒。第一轮学生给他挂上屏障；第二轮他防御、挂着格挡结束回合：照样扣满 10 点，屏障一点不少。
    /// 治疗与屏障只掷一次暴击，给的那一个数就是它。
    /// </summary>
    [Fact]
    public void 只扣HP不算伤害_屏障不挡_格挡不减()
    {
        var battle = Start(At(JinAt, TestBattles.Holding(CombatStatusIds.Poison, perLayer: 10)), TestBattles.Rolls(0.5));
        var (jin, student) = (battle.Current, Student(battle));
        battle.EndTurn();
        Assert.True(battle.UseSkill(Skill(student, TestBattles.CondenseBarrier.Id), jin).Used);
        battle.EndTurn();
        battle.EndTurn();
        var barrier = jin.Barrier;
        Assert.True(barrier > 0);
        Assert.True(battle.UseSkill(Skill(jin, TestBattles.Defend.Id), jin).Used);
        Assert.Contains(CombatStatusIds.Block, jin.Statuses);

        battle.EndTurn();

        Assert.Equal(80, jin.Hp);
        Assert.Equal(barrier, jin.Barrier);
        Assert.All(battle.Log.OfType<BattleEvent.StatusDrained>(), d => Assert.Equal(10, d.Hp));
    }

    /// <summary>烬挂着 1 层、每层 4 点的灼烧，每回合回 5 点 HP：先扣到 96 再回到 100，日志里扣在前、回在后。开打时挂着的不记日志。</summary>
    [Fact]
    public void 回合开始时先掉血再自然恢复_开打时挂着的不记日志()
    {
        var battle = Start(At(JinAt, TestBattles.Holding(CombatStatusIds.Burn)), hpRegen: 5);

        Assert.Equal(100, battle.Current.Hp);
        Assert.Equal(
            [typeof(BattleEvent.RoundStarted), typeof(BattleEvent.StatusDrained), typeof(BattleEvent.Regenerated)],
            battle.Log.Select(e => e.GetType()));
        Assert.Equal(4, Assert.Single(battle.Log.OfType<BattleEvent.Regenerated>()).Hp);
    }

    /// <summary>
    /// 两个敌人，先动的那一个挂着扣得死人的灼烧：轮到他时当场倒下，他这一回合跳过，轮到另一个；之后的几轮他都不再扣，
    /// 也没有算谁的击杀。
    /// </summary>
    [Fact]
    public void 回合开始时扣到0当场倒下_这一回合跳过_倒下的不再扣_不算谁的击杀()
    {
        var battle = Start(At(EnemyAt, TestBattles.Holding(CombatStatusIds.Burn, perLayer: 200)), otherEnemy: true);
        var (enemy, other) = (Enemy(battle), battle.Combatants.Single(c => c.Cell == OtherEnemyAt));
        battle.EndTurn();
        battle.EndTurn();

        Assert.True(enemy.IsDown);
        Assert.Equal(other, battle.Current);
        Assert.Null(battle.Outcome);
        Assert.Equal(new BattleEvent.Downed(enemy), battle.Log.OfType<BattleEvent.Downed>().Single());

        for (var turn = 0; turn < 6; turn++)
        {
            battle.EndTurn();
        }

        Assert.Single(battle.Log.OfType<BattleEvent.StatusDrained>());
        Assert.Empty(battle.Kills);
    }

    /// <summary>唯一的敌人被扣倒：讨伐那一间屋没有要清的目标，敌人全部死亡判胜利。</summary>
    [Fact]
    public void 唯一的敌人被扣倒_判胜利()
    {
        var battle = Start(At(EnemyAt, TestBattles.Holding(CombatStatusIds.Bleed, perLayer: 200)));

        battle.EndTurn();
        battle.EndTurn();

        Assert.Equal(BattleOutcome.Victory, battle.Outcome);
    }

    /// <summary>烬开打时挂着扣得死人的流血：第一轮轮到他时就倒下，当场判失败。</summary>
    [Fact]
    public void 烬在自己的回合开始时被扣倒_当场判失败()
    {
        var battle = Start(At(JinAt, TestBattles.Holding(CombatStatusIds.Bleed, perLayer: 200)));

        Assert.Equal(BattleOutcome.Defeat, battle.Outcome);
        Assert.True(battle.Current.IsDown);
    }

    /// <summary>挂 1 回合的灼烧：第一轮他回合开始时扣一下，回合结束时到期解除，第二轮不再扣。</summary>
    [Fact]
    public void 挂几回合照旧在他回合结束时减_到期了不再扣()
    {
        var battle = Start(At(EnemyAt, TestBattles.Holding(CombatStatusIds.Burn, turns: 1)));
        var enemy = Enemy(battle);

        for (var turn = 0; turn < 5; turn++)
        {
            battle.EndTurn();
        }

        Assert.Equal(enemy, battle.Current);
        Assert.Null(enemy.StackOf(CombatStatusIds.Burn));
        Assert.Single(battle.Log.OfType<BattleEvent.StatusDrained>());
        Assert.Contains(new BattleEvent.StatusRemoved(enemy, CombatStatusIds.Burn), battle.Log);
    }

    /// <summary>
    /// 烬挂着 2 层、每层 5 点的麻痹（5 + 4.5 = 9.5，扣 9 点），几率 0.3：他防御完掷一次，掷出的小于 0.3 就扣，等于 0.3 不扣。
    /// 防御也是技能。
    /// </summary>
    [Theory]
    [InlineData(0.29, 91)]
    [InlineData(0.3, 100)]
    public void 麻痹在他放完一个技能时掷一次_小于几率就扣HP_防御也算(double roll, int hpAfter)
    {
        var battle = Start(At(JinAt, TestBattles.Holding(CombatStatusIds.Paralysis, layers: 2, perLayer: 5)), TestBattles.Rolls(roll));
        var jin = battle.Current;

        Assert.True(battle.UseSkill(Skill(jin, TestBattles.Defend.Id), jin).Used);

        Assert.Equal(hpAfter, jin.Hp);
        Assert.Equal(hpAfter < 100 ? 1 : 0, battle.Log.OfType<BattleEvent.StatusDrained>().Count());
    }

    /// <summary>没挂麻痹的放技能不掷那一次：随机源一个数都不给。</summary>
    [Fact]
    public void 没挂麻痹的放技能不掷那一次()
    {
        var battle = Start(new Dictionary<GridCell, StatusApplication[]>());
        var jin = battle.Current;

        Assert.True(battle.UseSkill(Skill(jin, TestBattles.Defend.Id), jin).Used);
    }

    /// <summary>两个学生，先动的那一个挂着扣得死人的麻痹：他防御完被电倒，这一回合当场结束，轮到另一个学生。</summary>
    [Fact]
    public void 麻痹把他电倒了_这一回合当场结束_轮到下一个()
    {
        var battle = Start(
            At(StudentAt, TestBattles.Holding(CombatStatusIds.Paralysis, perLayer: 200)), TestBattles.Rolls(0), otherStudent: true);
        battle.EndTurn();
        var student = battle.Current;
        Assert.Equal(StudentAt, student.Cell);

        Assert.True(battle.UseSkill(Skill(student, TestBattles.Defend.Id), student).Used);

        Assert.True(student.IsDown);
        Assert.Equal(OtherStudentAt, battle.Current.Cell);
        Assert.Null(battle.Outcome);
    }

    /// <summary>
    /// 灼烧最多叠 3 层时：开打时挂 2 层、再挂 2 层，叠满是 3 层，多的那一层丢掉；剩几回合取长的那个。
    /// 轮到他时照 3 层扣：每层 4 点，4 + 3.6 + 3.24 = 10.84，扣 10 点。
    /// </summary>
    [Fact]
    public void 叠满了不再加_照叠满的那几层扣()
    {
        var battle = Start(
            At(EnemyAt,
               TestBattles.Holding(CombatStatusIds.Burn, layers: 2, turns: 4),
               TestBattles.Holding(CombatStatusIds.Burn, layers: 2, turns: 6)),
            maxBurnLayers: 3);
        var enemy = Enemy(battle);
        var burn = enemy.StackOf(CombatStatusIds.Burn)!;
        Assert.Equal((3, 6), (burn.Layers, burn.TurnsLeft));

        battle.EndTurn();
        battle.EndTurn();

        Assert.Equal(90, enemy.Hp);
        Assert.Equal(3, Assert.Single(battle.Log.OfType<BattleEvent.StatusDrained>()).Layers);
    }

    /// <summary>开打时挂着的只收按层数记的那几个：挂一个讨伐还没有效果的「寒冷」，屋子被拒，说清挂得上的是哪几个。</summary>
    [Fact]
    public void 开打时挂的不是按层数记的那几个_屋子被拒()
    {
        var error = Assert.Throws<InvalidDataException>(() => Start(At(JinAt, TestBattles.Holding("chill"))));

        Assert.Contains("开打时挂的「chill」讨伐时还没有效果，挂不上", error.Message, StringComparison.Ordinal);
        Assert.Contains("bleed、burn、marked、paralysis、poison", error.Message, StringComparison.Ordinal);
    }

    private static Dictionary<GridCell, StatusApplication[]> At(GridCell cell, params StatusApplication[] statuses) =>
        new() { [cell] = statuses };

    private static Battle Start(
        Dictionary<GridCell, StatusApplication[]> holding,
        Func<double>? roll = null,
        double hpRegen = 0,
        bool otherStudent = false,
        bool otherEnemy = false,
        int? maxBurnLayers = null)
    {
        List<(CharacterDefinition, CombatSide, GridCell)> positions =
        [
            (TestBattles.Character("jin"), CombatSide.Ally, JinAt),
            (TestBattles.Character("xuesheng"), CombatSide.Ally, StudentAt),
            (TestBattles.Character("diren1"), CombatSide.Enemy, EnemyAt),
        ];
        if (otherStudent)
        {
            positions.Add((TestBattles.Character("xuesheng2"), CombatSide.Ally, OtherStudentAt));
        }

        if (otherEnemy)
        {
            positions.Add((TestBattles.Character("diren2"), CombatSide.Enemy, OtherEnemyAt));
        }

        var statuses = maxBurnLayers is { } most
            ? TestBattles.Statuses with
            {
                MaxLayers = new Dictionary<string, int>(TestBattles.Statuses.MaxLayers) { [CombatStatusIds.Burn] = most },
            }
            : TestBattles.Statuses;
        var config = TestBattles.Config(
            panel: TestBattles.FlatPanel(hp: 100, mp: 40, critChance: 0, hpRegen: hpRegen), statuses: statuses);
        return TestBattles.Start(8, 3, [.. positions], roll, config, holding: holding);
    }

    private static Combatant Enemy(Battle battle) => battle.Combatants.Single(c => c.Cell == EnemyAt);

    private static Combatant Student(Battle battle) => battle.Combatants.Single(c => c.Cell == StudentAt);

    private static SkillDefinition Skill(Combatant who, string id) => who.Skills.Single(s => s.Id == id);
}
