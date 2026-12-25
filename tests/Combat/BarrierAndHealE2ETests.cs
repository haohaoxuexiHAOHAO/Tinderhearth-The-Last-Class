using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 凝聚屏障与紧急治疗那份需求的端到端：读工程里的角色、技能、配置与文本表，烬给挨了打的学生治疗；烬给自己挂上屏障之后挨打，
/// 先扣屏障、再扣 HP，日志写出挡下的那一截；失败路径：点敌人、点 4 格外的人、MP 不够都放不出来，被拒的那一下什么都不改。
/// </summary>
/// <remarks>
/// 读的是工程里那几份（<see cref="ShippedCombat"/>），只读不写；回多少、挡多少从读进来的那一份里算，不抄占位值。随机源由用例给：
/// 命中那一掷给 0，暴击那一掷给 0.999，治疗与屏障只掷暴击那一下。敌人那一下照规则层直接放，不交给 AI。
/// 头顶写的数、冒数、护罩与手感在引擎层，由作者照设计仓 reference/godot/出一趟征.md 的「跑一遍验收」实机看。
/// </remarks>
public class BarrierAndHealE2ETests
{
    private const double Hit = 0.0;

    private const double NoCritical = 0.999;

    private static readonly CombatContent Combat = ShippedCombat.Content();

    private static SkillDefinition Heal => Combat.Skills["emergency_treatment"];

    private static SkillDefinition Barrier => Combat.Skills["condense_barrier"];

    /// <summary>
    /// 第一轮敌人甲（锤）打挨着他的学生一下；第二轮烬给学生放紧急治疗：瞄准时写的就是放出来的，回他 HP 上限的那几成、
    /// 乘烬的魔法攻击、回到上限为止，MP 付掉数据里写的那么多；日志记一条，写出来的那一句填的是回了的那几点。
    /// </summary>
    [Fact]
    public void 主路径_烬给挨了打的学生治疗_回的照数据算_日志写一条()
    {
        var battle = Start(Rolls(Hit, NoCritical, NoCritical), studentCell: new(2, 0), hammerCell: new(3, 0));
        var (jin, student, hammer) = (Get(battle, "jin"), Get(battle, "xuesheng"), Get(battle, "diren1"));
        Assert.Contains(Heal, jin.Skills);
        Assert.Contains(Heal, student.Skills);
        Assert.DoesNotContain(Heal, hammer.Skills);
        TurnOf(battle, hammer);
        Assert.True(battle.UseSkill(hammer.BasicAttack, student).Used);
        TurnOf(battle, jin);
        var hurt = student.Hp;
        Assert.True(hurt < student.Panel.HpMax);

        var preview = battle.PreviewAid(Heal, student);
        var use = battle.UseSkill(Heal, student);

        var expected = Math.Min(
            student.Panel.HpMax - hurt, (int)Math.Floor(Heal.Heal!.HpRatio * student.Panel.HpMax * jin.Panel.MagicAttack));
        Assert.True(use.Used);
        Assert.Equal(preview, use.Aid);
        Assert.Equal((hurt + expected, expected), (student.Hp, use.Aid!.Value.Hp));
        Assert.Equal(jin.Panel.MpMax - Heal.MpCost, jin.Mp);
        var healed = Assert.IsType<BattleEvent.Healed>(battle.Log[^1]);
        Assert.Equal((jin, student, expected), (healed.Actor, healed.Target, healed.Hp));
        var (jinName, studentName) = (ProjectText()["character.jin.name"], ProjectText()["character.xuesheng.name"]);
        Assert.Equal(
            $"{jinName}对{studentName}使用[skill]{ProjectText()[Heal.NameKey]}[/skill]。{studentName}恢复 {healed.Hp} 点 HP、{healed.Mp} 点 MP。",
            BattleLogText.LineOf(healed, ProjectText()));
    }

    /// <summary>
    /// 第一轮烬给自己挂上屏障：能挡体质 × 数据里那个系数、乘魔法攻击那么多。敌人甲打他一下：屏障先挡，挡得住多少挡多少，
    /// 挡不下的才扣 HP；日志那一下后面写出屏障挡下了几点。
    /// </summary>
    [Fact]
    public void 主路径_烬给自己挂屏障之后挨打_先扣屏障再扣HP_日志写出挡下的那一截()
    {
        var battle = Start(Rolls(NoCritical, Hit, NoCritical), studentCell: new(0, 0), hammerCell: new(3, 1));
        var (jin, hammer) = (Get(battle, "jin"), Get(battle, "diren1"));

        Assert.True(battle.UseSkill(Barrier, jin).Used);
        var raised = (int)Math.Floor(Barrier.Barrier!.Amount(jin.Attributes) * jin.Panel.MagicAttack);
        Assert.True(raised > 0);
        Assert.Equal(raised, jin.Barrier);
        Assert.Empty(jin.Statuses);
        TurnOf(battle, hammer);
        var damage = battle.Preview(hammer.BasicAttack, jin)!.Damage;

        var strike = Assert.Single(battle.UseSkill(hammer.BasicAttack, jin).Strikes);

        var absorbed = Math.Min(raised, damage);
        Assert.Equal(new Strike(Hit: true, Critical: false, Damage: damage, Absorbed: absorbed), strike.Strike);
        Assert.Equal((jin.Panel.HpMax - (damage - absorbed), raised - absorbed), (jin.Hp, jin.Barrier));
        Assert.Equal((jin.Hp, jin.Barrier), (strike.HpAfter, strike.BarrierAfter));
        var struck = battle.Log.OfType<BattleEvent.Struck>().Last();
        var jinName = ProjectText()["character.jin.name"];
        var taken = damage - absorbed;
        Assert.EndsWith(
            $"[status]{ProjectText()["status.barrier.name"]}[/status]挡下 {absorbed} 点，"
                + (taken > 0 ? $"{jinName}受到 {taken} 点伤害。" : $"{jinName}没有受到伤害。"),
            BattleLogText.LineOf(struck, ProjectText()));
    }

    /// <summary>
    /// 学生站在 4 格外：点敌人是对象不对，点学生是够不着；紧急治疗要的 MP 改成比烬的上限多一点，那就开打就放不出来。
    /// 被拒的那几下 MP、HP 与日志都不动，也不掷骰。
    /// </summary>
    [Fact]
    public void 失败路径_点敌人_点4格外的人_MP不够都放不出来_什么都不改()
    {
        var battle = Start(TestBattles.NoRolls, studentCell: new(6, 1), hammerCell: new(3, 1));
        var (jin, student, hammer) = (Get(battle, "jin"), Get(battle, "xuesheng"), Get(battle, "diren1"));
        Assert.Equal(Heal.Range + 1, GridDistance.Between(jin.Cell, student.Cell));
        var logged = battle.Log.Count;

        Assert.Equal(SkillRefusal.WrongTarget, battle.UseSkill(Heal, hammer).Refusal);
        Assert.Equal(SkillRefusal.WrongTarget, battle.UseSkill(Barrier, hammer).Refusal);
        Assert.Equal(SkillRefusal.OutOfRange, battle.UseSkill(Heal, student).Refusal);
        Assert.Equal(SkillRefusal.OutOfRange, battle.UseSkill(Barrier, student).Refusal);
        Assert.Equal((jin.Panel.MpMax, 0, 0), (jin.Mp, hammer.Barrier, student.Barrier));
        Assert.Equal(logged, battle.Log.Count);

        var files = ShippedCombat.Files();
        var cost = $"\"mpCost\": {Heal.MpCost}";
        Assert.Contains(cost, files["skills/emergency_treatment.json"], StringComparison.Ordinal);
        var jinMax = Combat.PanelOf(Combat.Characters["jin"]).MpMax;
        files["skills/emergency_treatment.json"] = files["skills/emergency_treatment.json"]
            .Replace(cost, $"\"mpCost\": {jinMax + 1}", StringComparison.Ordinal);
        var poor = Start(TestBattles.NoRolls, studentCell: new(2, 0), hammerCell: new(3, 1), content: ShippedCombat.Content(files));
        var jinAgain = poor.Current;
        var heal = jinAgain.Skills.Single(s => s.Id == Heal.Id);

        Assert.Equal(SkillRefusal.NotEnoughMp, poor.UseSkill(heal, jinAgain).Refusal);
        Assert.Equal(jinMax, jinAgain.Mp);
    }

    /// <summary>
    /// 8 × 3 的一间空屋：烬 (2,1)，学生与敌人甲照给的格子，敌人乙 (7,2) 离谁都远；四个人都用角色定义上写的那一个兵器攻击。
    /// 出手顺序：烬、学生，再是敌人里敏捷高的先动。
    /// </summary>
    private static Battle Start(Func<double> roll, GridCell studentCell, GridCell hammerCell, CombatContent? content = null)
    {
        var shipped = content ?? Combat;
        var room = BattleRoom.Create(
            TestBattles.Floor(8, 3),
            [],
            [
                new StartingPosition(new GridCell(2, 1), "jin", CombatSide.Ally),
                new StartingPosition(studentCell, "xuesheng", CombatSide.Ally),
                new StartingPosition(hammerCell, "diren1", CombatSide.Enemy),
                new StartingPosition(new GridCell(7, 2), "diren2", CombatSide.Enemy),
            ],
            shipped.Characters);
        return Battle.Start(room, shipped, roll, new PartyGrowth(), loot: null);
    }

    private static Func<double> Rolls(params double[] values) => TestBattles.Rolls(values);

    /// <summary>结束回合，直到轮到这个人。</summary>
    private static void TurnOf(Battle battle, Combatant who)
    {
        while (battle.Current != who)
        {
            battle.EndTurn();
        }
    }

    private static TextCatalog ProjectText()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        return new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
    }

    private static Combatant Get(Battle battle, string id) => battle.Combatants.Single(c => c.Character.Id == id);
}
