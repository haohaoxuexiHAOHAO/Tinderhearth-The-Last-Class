using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Combat;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 瞄准时写的那一行：命中几率写整数百分比、伤害写不暴击时一下的数，打几下的再写下数；范围不只一个人的技能，
/// 指着一个打得着的人时只写点下去会被打到的那几个。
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

        Assert.Equal([north, northEast], Targets(AimText.Lines(battle, Sweep, new GridCell(2, 1))));
        Assert.Equal([west], Targets(AimText.Lines(battle, Sweep, new GridCell(1, 2))));
        Assert.Equal([north, northEast, west], Targets(AimText.Lines(battle, Sweep, hovered: null)));
        Assert.Equal([north, northEast, west], Targets(AimText.Lines(battle, Sweep, new GridCell(0, 0))));
        Assert.All(AimText.Lines(battle, Sweep, hovered: null), line => Assert.Equal("95% 40", line.Text));
    }

    /// <summary>只打一个人的技能，指着谁都照旧：打得着的每个人都写，打几下的写下数。</summary>
    [Fact]
    public void 只打一个人的技能指着谁都写打得着的每个人_打几下的写下数()
    {
        var battle = JinHolding(Stab);

        var lines = AimText.Lines(battle, Stab, new GridCell(2, 1));

        Assert.Equal([At(battle, 2, 1), At(battle, 3, 1), At(battle, 1, 2)], Targets(lines));
        Assert.All(lines, line => Assert.Equal("95% 12×3", line.Text));
    }

    [Fact]
    public void 不造成伤害的技能谁都不写()
    {
        var battle = JinHolding(Sweep);

        Assert.Empty(AimText.Lines(battle, TestBattles.Defend, new GridCell(2, 2)));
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
