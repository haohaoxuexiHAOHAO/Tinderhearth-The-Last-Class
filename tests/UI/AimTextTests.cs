using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Combat;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 瞄准时写的那一行：命中几率写整数百分比、伤害写不暴击时一下的数，打几下的再写下数；范围不只一个人的技能，
/// 指着一个打得着的人时只写点下去会被打到的那几个。治疗写真回得了的那几点，屏障写放完能挡几点。
/// </summary>
/// <remarks>
/// 那一场里每个人的面板都一样：HP 100、没有防御、命中率 1、闪避率 0、不暴击，所以挨着打一下命中几率 95%（上限），
/// 打多少就是技能那一下写的数。
/// </remarks>
public class AimTextTests
{
    private static readonly StrikeOdds Odds = new(HitChance: 0.8, CriticalChance: 0.25, Damage: 30, CriticalDamage: 45);

    /// <summary>剑那一种范围：打挨着的人，面前三格。</summary>
    private static readonly SkillDefinition Sweep = TestBattles.BasicAttack with
    {
        Id = "sweep",
        Area = SkillArea.Arc,
        Damage = TestBattles.Hits(40),
    };

    /// <summary>连刺三下，每下 12。</summary>
    private static readonly SkillDefinition Stab = TestBattles.BasicAttack with { Id = "stab", Damage = TestBattles.Hits(12, times: 3) };

    [Fact]
    public void 写命中几率与不暴击时的伤害()
    {
        Assert.Equal("80% 30", AimText.For(Odds, hits: 1));
    }

    [Fact]
    public void 打几下的再写乘号与下数()
    {
        Assert.Equal("80% 30×3", AimText.For(Odds, hits: 3));
    }

    /// <summary>头顶写的几率就是那一份的整数几率：真打时与掷出的数比的、日志里记的是同一个数。0.825 写 83。</summary>
    [Fact]
    public void 写的几率是那一份的整数几率()
    {
        var odds = Odds with { HitChance = 0.825 };

        Assert.Equal(83, odds.HitPercent);
        Assert.Equal("83% 30", AimText.For(odds, hits: 1));
    }

    /// <summary>
    /// 烬 (2,2) 拿剑：敌人在正上 (2,1)、右上 (3,1)、正左 (1,2)。指着正上的：会被打到的是正上与右上（左上空着），
    /// 正左那个不写；指着正左的：只有它（左上、左下都空着）。没指着人时，打得着的每个人都写。
    /// </summary>
    [Fact]
    public void 范围技能指着一个人时只写会被打到的那几个_没指着时打得着的都写()
    {
        var battle = JinHolding(Sweep);
        var (north, northEast, west) = (At(battle, 2, 1), At(battle, 3, 1), At(battle, 1, 2));

        Assert.Equal([north, northEast], Targets(AimText.Lines(battle, Sweep, new GridCell(2, 1), Fake)));
        Assert.Equal([west], Targets(AimText.Lines(battle, Sweep, new GridCell(1, 2), Fake)));
        Assert.Equal([north, northEast, west], Targets(AimText.Lines(battle, Sweep, hovered: null, Fake)));
        Assert.Equal([north, northEast, west], Targets(AimText.Lines(battle, Sweep, new GridCell(0, 0), Fake)));
        Assert.All(AimText.Lines(battle, Sweep, hovered: null, Fake), line => Assert.Equal("95% 40", line.Text));
    }

    /// <summary>只打一个人的技能，指着谁都照旧：打得着的每个人都写，打几下的写下数。</summary>
    [Fact]
    public void 只打一个人的技能指着谁都写打得着的每个人_打几下的写下数()
    {
        var battle = JinHolding(Stab);

        var lines = AimText.Lines(battle, Stab, new GridCell(2, 1), Fake);

        Assert.Equal([At(battle, 2, 1), At(battle, 3, 1), At(battle, 1, 2)], Targets(lines));
        Assert.All(lines, line => Assert.Equal("95% 12×3", line.Text));
    }

    [Fact]
    public void 不打人也不治疗不挂屏障的技能谁都不写()
    {
        var battle = JinHolding(Sweep);

        Assert.Empty(AimText.Lines(battle, TestBattles.Defend, new GridCell(2, 2), Fake));
    }

    /// <summary>
    /// 敌人第一轮打学生 30 点，第二轮烬瞄准紧急治疗：给得着的是他自己与挨着的学生，写回到上限为止真回得了的那几点 ——
    /// 学生回 25 点 HP、MP 满着回 0；烬 HP 满着回 0，MP 先付 20 再回 5。隔 5 格的学生乙与对面的人不写。
    /// </summary>
    [Fact]
    public void 治疗写给得着的每个自己人回几点HP与MP_回到上限为止_给自己放的先付MP再回()
    {
        var battle = Squad(TestBattles.Rolls(0.0, 0.99));
        var (jin, near) = (Get(battle, "jin"), Get(battle, "xuesheng"));
        EndTurns(battle, 3);
        Assert.True(battle.UseSkill(battle.Current.BasicAttack, near).Used);
        battle.EndTurn();
        var heal = jin.Skills.Single(s => s.Id == TestBattles.EmergencyTreatment.Id);

        var lines = AimText.Lines(battle, heal, hovered: null, Fake);

        Assert.Equal([(jin, "hp+0 mp+5"), (near, "hp+25 mp+0")], lines);
    }

    /// <summary>屏障写放完能挡几点：「10 + 体质 × 100%」，体质 5 是 15；只回 HP 的治疗只写 HP 那一半。</summary>
    [Fact]
    public void 屏障写放完能挡几点_只回HP的治疗只写HP那一半()
    {
        var hpOnly = TestBattles.EmergencyTreatment with { Heal = new SkillHeal { HpRatio = 0.25, MpRatio = 0 } };
        var battle = Squad(TestBattles.NoRolls, skills: [hpOnly]);
        var (jin, near) = (Get(battle, "jin"), Get(battle, "xuesheng"));
        var barrier = jin.Skills.Single(s => s.Id == TestBattles.CondenseBarrier.Id);

        Assert.Equal([(jin, "blocks 15"), (near, "blocks 15")], AimText.Lines(battle, barrier, hovered: null, Fake));
        Assert.Equal(
            [(jin, "hp+0"), (near, "hp+0")],
            AimText.Lines(battle, jin.Skills.Single(s => s.Id == hpOnly.Id), hovered: null, Fake));
    }

    private static readonly TextCatalog Fake = new(new Dictionary<string, string>
    {
        [BattleScreenText.AimHealKey] = "hp+{0} mp+{1}",
        [BattleScreenText.AimHealHpKey] = "hp+{0}",
        [BattleScreenText.AimHealMpKey] = "mp+{0}",
        [BattleScreenText.BlocksKey] = "blocks {0}",
    });

    /// <summary>
    /// 6 × 3 的一间屋：烬 (0,0) 先出手、学生 (1,0) 挨着他、学生乙 (5,0) 隔 5 格、敌人 (1,1)；HP 100、MP 50、没有防御、命中率 1、
    /// 闪避率 0、不暴击，普通攻击打 30。
    /// </summary>
    private static Battle Squad(Func<double> roll, IEnumerable<SkillDefinition>? skills = null) => TestBattles.Start(
        6,
        3,
        [
            (TestBattles.Character("jin", agility: 9), CombatSide.Ally, new GridCell(0, 0)),
            (TestBattles.Character("xuesheng"), CombatSide.Ally, new GridCell(1, 0)),
            (TestBattles.Character("xuesheng2"), CombatSide.Ally, new GridCell(5, 0)),
            (TestBattles.Character("diren1"), CombatSide.Enemy, new GridCell(1, 1)),
        ],
        roll,
        TestBattles.Config(
            panel: TestBattles.FlatPanel(hp: 100, mp: 50, defense: 0, hitRate: 1, dodgeRate: 0, critChance: 0, critMultiplier: 1)),
        [TestBattles.BasicAttackDealing(30), .. skills ?? []]);

    private static Combatant Get(Battle battle, string id) => battle.Combatants.Single(c => c.Character.Id == id);

    private static void EndTurns(Battle battle, int count)
    {
        for (var i = 0; i < count; i++)
        {
            battle.EndTurn();
        }
    }

    /// <summary>5 × 5 的一间屋：烬 (2,2) 拿给的那个技能，学生 (0,4)，敌人在正上 (2,1)、右上 (3,1)、正左 (1,2)。</summary>
    private static Battle JinHolding(SkillDefinition weapon)
    {
        var flat = TestBattles.Config(
            panel: TestBattles.FlatPanel(hp: 100, defense: 0, hitRate: 1, dodgeRate: 0, critChance: 0, critMultiplier: 1));
        return TestBattles.Start(
            5,
            5,
            [
                (TestBattles.Character("jin") with { SkillIds = [weapon.Id] }, CombatSide.Ally, new GridCell(2, 2)),
                (TestBattles.Character("xuesheng"), CombatSide.Ally, new GridCell(0, 4)),
                (TestBattles.Character("diren1"), CombatSide.Enemy, new GridCell(2, 1)),
                (TestBattles.Character("diren2"), CombatSide.Enemy, new GridCell(3, 1)),
                (TestBattles.Character("diren3"), CombatSide.Enemy, new GridCell(1, 2)),
            ],
            config: flat,
            skills: [weapon]);
    }

    private static Combatant At(Battle battle, int x, int y) => battle.Combatants.Single(c => c.Cell == new GridCell(x, y));

    private static Combatant[] Targets(IReadOnlyList<(Combatant Target, string Text)> lines) => [.. lines.Select(l => l.Target)];
}
