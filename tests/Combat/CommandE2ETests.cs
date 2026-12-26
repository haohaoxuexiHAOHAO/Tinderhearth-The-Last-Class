using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 主角的「指挥」那份需求的端到端：读工程里的角色、技能、配置与文本表，烬对学生用指挥，轮到学生时由玩家操作，他这一回合结束时
/// 「受到指挥」解除，下一轮烬又能指挥；失败路径：这一轮已经指挥过、对敌人或烬自己放，都被拒，被拒的那一下什么都不改。
/// </summary>
/// <remarks>
/// 读的是工程里那几份（<see cref="ShippedCombat"/>），只读不写。谁都不打人，不掷骰；敌人那几回合直接结束，不交给 AI。
/// 框哪几格、出手顺序里的指针、那面旗与镜头在引擎层，由作者照设计仓 reference/godot/出一趟征.md 的「跑一遍验收」实机看。
/// </remarks>
public class CommandE2ETests
{
    private static readonly CombatContent Combat = ShippedCombat.Content();

    private static readonly TextCatalog Text = ProjectText();

    private static SkillDefinition Command => Combat.Command;

    /// <summary>
    /// 第一轮烬对学生用指挥：不耗 MP、不扣行动力、不用掉那一件，日志写一句；轮到学生时 AI 不替他动，由玩家让他走一步。
    /// 他结束回合，「受到指挥」解除、日志写一句；第二轮轮到烬，那一格又放得了，再指挥他一次。
    /// </summary>
    [Fact]
    public void 主路径_烬指挥学生_轮到他时由玩家操作_他这一回合结束时解除_下一轮又能指挥()
    {
        var battle = Start();
        var (jin, student) = (Get(battle, "jin"), Get(battle, "xuesheng"));
        Assert.Equal(Command, jin.Skills[^1]);
        Assert.All(battle.Combatants.Where(c => c != jin), c => Assert.DoesNotContain(Command, c.Skills));
        Assert.Same(jin, battle.Current);
        var (mp, points) = (jin.Mp, battle.ActionPoints);

        Assert.True(battle.UseSkill(Command, student).Used);

        Assert.Same(student, battle.TakenOver);
        Assert.Contains(CombatStatusIds.Commanded, student.Statuses);
        Assert.Equal((mp, points, false), (jin.Mp, battle.ActionPoints, battle.TurnActionUsed));
        var applied = Assert.IsType<BattleEvent.StatusApplied>(battle.Log[^1]);
        Assert.Equal(
            $"{Name("jin")}对{Name("xuesheng")}使用[skill]{Text[Command.NameKey]}[/skill]。{Name("xuesheng")}获得[status]{Commanded}[/status]。",
            BattleLogText.LineOf(applied, Text));

        battle.EndTurn();

        Assert.Same(student, battle.Current);
        Assert.Throws<InvalidOperationException>(() => BattleAi.PlayTurn(battle));
        Assert.NotNull(battle.MoveTo(new GridCell(1, 0)));
        Assert.Contains(CombatStatusIds.Commanded, student.Statuses);

        battle.EndTurn();

        Assert.DoesNotContain(CombatStatusIds.Commanded, student.Statuses);
        var removed = Assert.Single(battle.Log.OfType<BattleEvent.StatusRemoved>(), r => r.Holder == student);
        Assert.Equal($"{Name("xuesheng")}的[status]{Commanded}[/status]解除了。", BattleLogText.LineOf(removed, Text));
        TurnOf(battle, jin);
        Assert.Equal(2, battle.Round);
        Assert.Null(battle.TakenOver);
        Assert.Null(battle.RefusalFor(Command));
        Assert.True(battle.UseSkill(Command, student).Used);
        Assert.Same(student, battle.TakenOver);
    }

    /// <summary>
    /// 对敌人、对烬自己放是对象不对；指挥过学生之后，这一轮再对谁放都是这一轮指挥过了。被拒的那几下接管谁、谁挂着什么、
    /// 冷却与日志都不动。
    /// </summary>
    [Fact]
    public void 失败路径_这一轮已经指挥过_对敌人或烬自己放_都被拒_什么都不改()
    {
        var battle = Start();
        var (jin, student, enemy) = (Get(battle, "jin"), Get(battle, "xuesheng"), Get(battle, "diren1"));
        var logged = battle.Log.Count;

        Assert.Equal(SkillRefusal.WrongTarget, battle.UseSkill(Command, enemy).Refusal);
        Assert.Equal(SkillRefusal.WrongTarget, battle.UseSkill(Command, jin).Refusal);

        Assert.Null(battle.TakenOver);
        Assert.All(battle.Combatants, c => Assert.Empty(c.Statuses));
        Assert.Equal((logged, 0), (battle.Log.Count, jin.CooldownLeft(Command)));
        Assert.Null(battle.RefusalFor(Command));

        Assert.True(battle.UseSkill(Command, student).Used);
        logged = battle.Log.Count;

        Assert.Equal(SkillRefusal.CommandUsed, battle.RefusalFor(Command));
        Assert.Equal(SkillRefusal.CommandUsed, battle.UseSkill(Command, student).Refusal);
        Assert.Equal(SkillRefusal.CommandUsed, battle.UseSkill(Command, enemy).Refusal);
        Assert.Same(student, battle.TakenOver);
        Assert.Equal(CombatStatusIds.Commanded, Assert.Single(student.Statuses));
        Assert.All(battle.Combatants.Where(c => c != student), c => Assert.Empty(c.Statuses));
        Assert.Equal(logged, battle.Log.Count);
    }

    /// <summary>
    /// 8 × 3 的一间空屋：烬 (2,1)、学生 (0,0)，敌人甲 (7,0)、敌人乙 (7,2) 离谁都远；都用角色定义上写的那一个兵器攻击。
    /// 出手顺序：烬、学生，再是敌人里敏捷高的先动。
    /// </summary>
    private static Battle Start()
    {
        var room = BattleRoom.Create(
            TestBattles.Floor(8, 3),
            [],
            [
                new StartingPosition(new GridCell(2, 1), "jin", CombatSide.Ally),
                new StartingPosition(new GridCell(0, 0), "xuesheng", CombatSide.Ally),
                new StartingPosition(new GridCell(7, 0), "diren1", CombatSide.Enemy),
                new StartingPosition(new GridCell(7, 2), "diren2", CombatSide.Enemy),
            ],
            Combat.Characters);
        return Battle.Start(room, Combat, TestBattles.NoRolls, new PartyGrowth(), loot: null);
    }

    /// <summary>结束回合，直到轮到这个人。</summary>
    private static void TurnOf(Battle battle, Combatant who)
    {
        while (battle.Current != who)
        {
            battle.EndTurn();
        }
    }

    private static string Name(string characterId) => Text[$"character.{characterId}.name"];

    private static string Commanded => Text["status.commanded.name"];

    private static TextCatalog ProjectText()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        return new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
    }

    private static Combatant Get(Battle battle, string id) => battle.Combatants.Single(c => c.Character.Id == id);
}
