using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 接管学生：烬的回合里对一名学生用指挥，接管他这一轮，他获得「受到指挥」，到他这一回合结束为止；每轮一人，不占回合、不耗 MP，
/// 用过照旧能重置，下一轮不指挥就回到 AI。规则在工作区根 desc/战斗规则.md 的「玩家操作谁」与 desc/技能.md、desc/状态.md 那两行。
/// </summary>
public class BattleTakeOverTests
{
    [Fact]
    public void 对学生用指挥就接管他这一轮_不占回合也不耗MP_他获得受到指挥()
    {
        var battle = Party();
        var (jin, first) = (battle.Current, Get(battle, "xuesheng"));
        var mp = jin.Mp;

        var use = battle.UseSkill(Command(jin), first);

        Assert.True(use.Used);
        Assert.Same(first, battle.TakenOver);
        Assert.Contains(CombatStatusIds.Commanded, first.Statuses);
        Assert.Same(jin, battle.Current);
        Assert.Equal((5, false, mp), (battle.ActionPoints, battle.TurnActionUsed, jin.Mp));
        Assert.Empty(use.Strikes);
        Assert.Null(use.Aid);
    }

    [Fact]
    public void 每轮只能指挥一人_用过之后那一格放不了()
    {
        var battle = Party();
        var (jin, first, second) = (battle.Current, Get(battle, "xuesheng"), Get(battle, "xuesheng2"));
        TestBattles.CommandOn(battle, first);

        Assert.Equal(SkillRefusal.CommandUsed, battle.RefusalFor(Command(jin)));
        Assert.Equal(SkillRefusal.CommandUsed, battle.UseSkill(Command(jin), second).Refusal);
        Assert.Same(first, battle.TakenOver);
        Assert.DoesNotContain(CombatStatusIds.Commanded, second.Statuses);
    }

    /// <summary>指挥只对站着的学生：点烬自己、敌人、倒下的学生都被拒，什么都不改。</summary>
    [Fact]
    public void 指挥点烬自己_敌人与倒下的学生都被拒_什么都不改()
    {
        var oneHit = TestBattles.Config(
            panel: TestBattles.FlatPanel(hp: 100, defense: 0, hitRate: 1, dodgeRate: 0, critChance: 0, critMultiplier: 1));
        var battle = TestBattles.Start(
            6,
            3,
            [
                (TestBattles.Character("jin", agility: 9), CombatSide.Ally, new GridCell(0, 0)),
                (TestBattles.Character("xuesheng", agility: 6), CombatSide.Ally, new GridCell(0, 2)),
                (TestBattles.Character("xuesheng2", agility: 5), CombatSide.Ally, new GridCell(4, 2)),
                (TestBattles.Character("diren1", agility: 5), CombatSide.Enemy, new GridCell(1, 1)),
            ],
            static () => 0.0,
            oneHit,
            [TestBattles.BasicAttackDealing(1000)]);
        var (first, second, enemy) = (Get(battle, "xuesheng"), Get(battle, "xuesheng2"), Get(battle, "diren1"));
        battle.EndTurn();
        battle.EndTurn();
        battle.EndTurn();
        battle.UseSkill(enemy.BasicAttack, first);
        battle.EndTurn();
        var jin = battle.Current;
        Assert.True(jin.IsProtagonist);

        foreach (var wrong in (Combatant[])[jin, enemy, first])
        {
            Assert.Equal(SkillRefusal.WrongTarget, battle.UseSkill(Command(jin), wrong).Refusal);
        }

        Assert.Null(battle.TakenOver);
        Assert.Null(battle.RefusalFor(Command(jin), second));
    }

    /// <summary>
    /// 指挥对友方学生一人放，距离不限：40 格宽的屋子另一头的学生也放得出；烬自己与敌人被拒（工作区根 desc/技能.md 的「基础技能」）。
    /// </summary>
    [Fact]
    public void 指挥对多远的学生都放得出_烬自己与敌人被拒()
    {
        var battle = TestBattles.Start(
            40,
            3,
            [
                (TestBattles.Character("jin", agility: 9), CombatSide.Ally, new GridCell(0, 0)),
                (TestBattles.Character("xuesheng", agility: 6), CombatSide.Ally, new GridCell(39, 2)),
                (TestBattles.Character("diren1", agility: 5), CombatSide.Enemy, new GridCell(1, 1)),
            ]);
        var (jin, far, enemy) = (battle.Current, Get(battle, "xuesheng"), Get(battle, "diren1"));
        var command = Command(jin);

        Assert.Equal(39, GridDistance.Between(jin.Cell, far.Cell));
        Assert.Null(battle.RefusalFor(command, far));
        Assert.Equal(SkillRefusal.WrongTarget, battle.RefusalFor(command, jin));
        Assert.Equal(SkillRefusal.WrongTarget, battle.RefusalFor(command, enemy));
    }

    [Fact]
    public void 被指挥的学生轮到他时由玩家操作_AI不替他动()
    {
        var battle = Party();
        var first = Get(battle, "xuesheng");
        TestBattles.CommandOn(battle, first);

        battle.EndTurn();

        Assert.Same(first, battle.Current);
        Assert.Throws<InvalidOperationException>(() => BattleAi.PlayTurn(battle));
        Assert.NotNull(battle.MoveTo(new GridCell(1, 2)));
    }

    /// <summary>受到指挥到他这一回合结束为止（工作区根 desc/状态.md）：轮到他时还挂着，他结束回合就解除，日志记一条。</summary>
    [Fact]
    public void 受到指挥在他这一回合结束时解除_日志记一条()
    {
        var battle = Party();
        var first = Get(battle, "xuesheng");
        TestBattles.CommandOn(battle, first);
        battle.EndTurn();
        Assert.Contains(CombatStatusIds.Commanded, first.Statuses);

        battle.EndTurn();

        Assert.DoesNotContain(CombatStatusIds.Commanded, first.Statuses);
        Assert.Equal(new BattleEvent.StatusRemoved(first, CombatStatusIds.Commanded), battle.Log[^1]);
        Assert.Same(first, battle.TakenOver);
    }

    /// <summary>
    /// 没轮到他就倒下了，受到指挥跟着解除：学生二身上一层灼烧扣 4 点，他只有 1 点 HP，轮到他时一开头就倒下，这一回合跳过。
    /// </summary>
    [Fact]
    public void 没轮到他就倒下了_受到指挥跟着解除()
    {
        var second = new GridCell(0, 4);
        var battle = Party(holding: new Dictionary<GridCell, StatusApplication[]>
        {
            [second] = [TestBattles.Holding(CombatStatusIds.Burn)],
        });
        var (doomed, enemy) = (Get(battle, "xuesheng2"), Get(battle, "diren1"));
        TestBattles.CommandOn(battle, doomed);
        battle.EndTurn();

        battle.EndTurn();

        Assert.True(doomed.IsDown);
        Assert.DoesNotContain(CombatStatusIds.Commanded, doomed.Statuses);
        var downed = battle.Log.ToList().IndexOf(new BattleEvent.Downed(doomed));
        Assert.Equal(new BattleEvent.StatusRemoved(doomed, CombatStatusIds.Commanded), battle.Log[downed + 1]);
        Assert.Same(enemy, battle.Current);
    }

    [Fact]
    public void 指挥只管这一轮_下一轮不指挥就回到AI_烬又能指挥()
    {
        var battle = Party();
        var first = Get(battle, "xuesheng");
        TestBattles.CommandOn(battle, first);

        do
        {
            battle.EndTurn();
        }
        while (battle.Round == 1);

        Assert.Null(battle.TakenOver);
        Assert.Null(battle.RefusalFor(Command(battle.Current)));
        battle.EndTurn();
        Assert.Same(first, battle.Current);
        Assert.NotEmpty(BattleAi.PlayTurn(battle));
    }

    /// <summary>指挥不算用过技能：走过再指挥，照旧能重置，退回去行动力还回来，指挥照旧在（工作区根 desc/战斗规则.md 的「占回合的事」）。</summary>
    [Fact]
    public void 用过指挥照旧能重置_重置不撤掉指挥()
    {
        var battle = Party();
        var (jin, first) = (battle.Current, Get(battle, "xuesheng"));
        Assert.NotNull(battle.MoveTo(new GridCell(2, 0)));
        TestBattles.CommandOn(battle, first);

        Assert.True(battle.CanResetMove);
        Assert.Equal(new GridCell(0, 0), battle.ResetMove());

        Assert.Equal(5, battle.ActionPoints);
        Assert.Same(first, battle.TakenOver);
        Assert.Contains(CombatStatusIds.Commanded, first.Statuses);
        Assert.Equal(SkillRefusal.CommandUsed, battle.RefusalFor(Command(jin)));
    }

    /// <summary>
    /// 8 × 5：烬 (0,0) 敏捷 9、学生 (0,2) 敏捷 6、学生二 (0,4) 敏捷 5，敌人 (7,2) 离得远。出手顺序烬、学生、学生二、敌人。
    /// </summary>
    private static Battle Party(IReadOnlyDictionary<GridCell, StatusApplication[]>? holding = null) => TestBattles.Start(
        8,
        5,
        [
            (TestBattles.Character("jin", agility: 9), CombatSide.Ally, new GridCell(0, 0)),
            (TestBattles.Character("xuesheng", agility: 6), CombatSide.Ally, new GridCell(0, 2)),
            (TestBattles.Character("xuesheng2", agility: 5), CombatSide.Ally, new GridCell(0, 4)),
            (TestBattles.Character("diren1", agility: 5), CombatSide.Enemy, new GridCell(7, 2)),
        ],
        holding: holding);

    /// <summary>烬会的指挥。</summary>
    private static SkillDefinition Command(Combatant jin) => jin.Skills.Single(s => s.Id == TestBattles.Command.Id);

    private static Combatant Get(Battle battle, string id) => battle.Combatants.Single(c => c.Character.Id == id);
}
