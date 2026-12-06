using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 几种兵器攻击各有打法：够得着几格、剑扫面前三格每人各掷、匕首连刺三下每下各掷、人倒下了剩下的不打、分出胜负谁都不再打、
/// 斧只在算防御减免时少算一部分防御。
/// </summary>
/// <remarks>
/// 打法用测试自己写的技能，数定死：每个人 HP 100、没有防御、命中率 1、闪避率 0、不暴击，所以挨着打一下命中几率 95%（上限），
/// 打多少就是技能那一下写的数。命中掷 0 就中、掷 0.99 就不中；命中了还要再掷一次暴击，掷什么都不暴击。
/// 够得着几格与斧那一格读工程里那几个兵器攻击（<see cref="ShippedCombat"/>），因为距离与比例写在它们的数据里。
/// </remarks>
public class BattleWeaponTests
{
    private const double Hit = 0.0;
    private const double Miss = 0.99;
    private const double NoCritical = 0.5;

    private static readonly CombatConfig Flat = TestBattles.Config(
        panel: TestBattles.FlatPanel(hp: 100, defense: 0, hitRate: 1, dodgeRate: 0, critChance: 0, critMultiplier: 1));

    /// <summary>剑那一种范围，每下 40。</summary>
    private static readonly SkillDefinition Sweep = TestBattles.BasicAttack with
    {
        Id = "sweep",
        Area = SkillArea.Arc,
        Damage = TestBattles.Hits(40),
    };

    /// <summary>
    /// 矛戳击够得着 2 格，弓箭射击 4 格，其余 1 格：站在正好那么远的敌人打得着，再远一格的被拒，什么都不掷。
    /// </summary>
    [Theory]
    [InlineData("sword_attack", 1)]
    [InlineData("axe_chop", 1)]
    [InlineData("spear_thrust", 2)]
    [InlineData("hammer_strike", 1)]
    [InlineData("dagger_stab", 1)]
    [InlineData("bow_shot", 4)]
    public void 工程里的兵器攻击够得着几格_够不着的被拒(string weaponId, int reach)
    {
        var weapon = ShippedCombat.Content().Skills[weaponId];
        var battle = TestBattles.Start(
            reach + 2,
            3,
            [
                (TestBattles.Character("jin") with { SkillIds = [weaponId] }, CombatSide.Ally, new GridCell(0, 1)),
                (TestBattles.Character("xuesheng"), CombatSide.Ally, new GridCell(0, 2)),
                (TestBattles.Character("diren1"), CombatSide.Enemy, new GridCell(reach, 1)),
                (TestBattles.Character("diren2"), CombatSide.Enemy, new GridCell(reach + 1, 1)),
            ],
            config: Flat,
            skills: [weapon]);
        var jin = battle.Current;

        Assert.Same(weapon, jin.BasicAttack);
        Assert.Null(battle.RefusalFor(jin.BasicAttack, Get(battle, "diren1")));
        Assert.Equal(SkillRefusal.OutOfRange, battle.RefusalFor(jin.BasicAttack, Get(battle, "diren2")));
        Assert.Equal(SkillRefusal.OutOfRange, battle.UseSkill(jin.BasicAttack, Get(battle, "diren2")).Refusal);
    }

    /// <summary>
    /// 烬 (2,2) 点正上那个敌人：打到正上、右上、左上那一排，照点的、顺时针、逆时针的先后各掷各的；右上那个没中。
    /// 隔一格的那个敌人不在那一排里，不挨打。
    /// </summary>
    [Fact]
    public void 剑直着点打横着一排_每人各掷命中与暴击()
    {
        var battle = Start(
            [Foe("diren1", 2, 1), Foe("diren2", 3, 1), Foe("diren3", 1, 1), Foe("diren4", 2, 0)],
            TestBattles.Rolls(Hit, NoCritical, Miss, Hit, NoCritical));
        var (north, northEast, northWest, behind) = (Get(battle, "diren1"), Get(battle, "diren2"), Get(battle, "diren3"), Get(battle, "diren4"));

        var use = battle.UseSkill(battle.Current.BasicAttack, north);

        Assert.Equal([north, northEast, northWest], use.Strikes.Select(s => s.Target));
        Assert.Equal([true, false, true], use.Strikes.Select(s => s.Strike.Hit));
        Assert.Equal((60, 100, 60, 100), (north.Hp, northEast.Hp, northWest.Hp, behind.Hp));
    }

    /// <summary>烬 (2,2) 点右上那个敌人：打到右上、正右、正上那个拐角；正上站的是学生，自己这一边的不挨打；右下那个敌人不在里面。</summary>
    [Fact]
    public void 剑斜着点打拐角那三格_自己这一边的不挨打()
    {
        var battle = Start(
            [Foe("diren1", 3, 1), Foe("diren2", 3, 2), Foe("diren3", 3, 3)],
            TestBattles.Rolls(Hit, NoCritical, Hit, NoCritical),
            student: new GridCell(2, 1));
        var (northEast, east, southEast) = (Get(battle, "diren1"), Get(battle, "diren2"), Get(battle, "diren3"));

        var use = battle.UseSkill(battle.Current.BasicAttack, northEast);

        Assert.Equal([northEast, east], use.Strikes.Select(s => s.Target));
        Assert.Equal((60, 60, 100), (northEast.Hp, east.Hp, southEast.Hp));
        Assert.Equal(100, Get(battle, "xuesheng").Hp);
    }

    /// <summary>
    /// 打到几个人时每人照他自己的面板算命中：闪避率随敏捷涨，每点 0.1，挨着时闪避乘 0.5。敏捷 2 的命中几率 90%，敏捷 6 的 70%，
    /// 同掷一个 0.8，前一个中、后一个不中。
    /// </summary>
    [Fact]
    public void 打到几个人时每人照他自己的面板各算命中()
    {
        var dodgy = TestBattles.Config(panel: Flat.Panel with { DodgeRate = new PanelConversion { Base = 0, PerPoint = 0.1 } });
        var battle = Start(
            [Foe("diren1", 2, 1, agility: 2), Foe("diren2", 3, 1, agility: 6)],
            TestBattles.Rolls(0.8, NoCritical, 0.8),
            config: dodgy);
        var (slow, quick) = (Get(battle, "diren1"), Get(battle, "diren2"));
        var jin = battle.Current;

        Assert.Equal(0.9, battle.Preview(jin.BasicAttack, slow)!.HitChance, precision: 10);
        Assert.Equal(0.7, battle.Preview(jin.BasicAttack, quick)!.HitChance, precision: 10);

        var use = battle.UseSkill(jin.BasicAttack, slow);

        Assert.Equal([true, false], use.Strikes.Select(s => s.Strike.Hit));
    }

    /// <summary>连刺三下，每下 30：中、不中、中，每下各掷，打完剩 40；每下打完剩多少照先后记着。</summary>
    [Fact]
    public void 匕首连刺三下_每下各掷命中与暴击各算伤害()
    {
        var stab = TestBattles.BasicAttack with { Id = "stab", Damage = TestBattles.Hits(30, times: 3) };
        var battle = Start([Foe("diren1", 2, 1)], TestBattles.Rolls(Hit, NoCritical, Miss, Hit, NoCritical), weapon: stab);
        var enemy = Get(battle, "diren1");

        var use = battle.UseSkill(battle.Current.BasicAttack, enemy);

        Assert.Equal([true, false, true], use.Strikes.Select(s => s.Strike.Hit));
        Assert.All(use.Strikes, s => Assert.Same(enemy, s.Target));
        Assert.Equal([70, 70, 40], use.Strikes.Select(s => s.HpAfter));
        Assert.Equal(40, enemy.Hp);
    }

    /// <summary>每下 60：两下就倒下，第三下不再刺，也不再掷骰（随机数只给了两下的）。还有一个敌人站着，这一场没分出胜负。</summary>
    [Fact]
    public void 连刺到一半人倒下了_剩下的不再打()
    {
        var stab = TestBattles.BasicAttack with { Id = "stab", Damage = TestBattles.Hits(60, times: 3) };
        var battle = Start([Foe("diren1", 2, 1), Foe("diren2", 4, 4)], TestBattles.Rolls(Hit, NoCritical, Hit, NoCritical), weapon: stab);
        var enemy = Get(battle, "diren1");

        var use = battle.UseSkill(battle.Current.BasicAttack, enemy);

        Assert.Equal(2, use.Strikes.Count);
        Assert.True(enemy.IsDown);
        Assert.Equal(0, use.Strikes[^1].HpAfter);
        Assert.Null(battle.Outcome);
    }

    /// <summary>
    /// 敌人 (2,2) 拿剑点正上的烬，那一排里还有两名学生：烬一下倒下，当场判失败，两名学生不再挨打，也不再掷骰。
    /// </summary>
    [Fact]
    public void 打到一半分出胜负_谁都不再打()
    {
        var sweeper = TestBattles.Character("diren1") with { SkillIds = [Sweep.Id] };
        var battle = TestBattles.Start(
            5,
            5,
            [
                (TestBattles.Character("jin"), CombatSide.Ally, new GridCell(2, 1)),
                (TestBattles.Character("xuesheng"), CombatSide.Ally, new GridCell(3, 1)),
                (TestBattles.Character("xuesheng2"), CombatSide.Ally, new GridCell(1, 1)),
                (sweeper, CombatSide.Enemy, new GridCell(2, 2)),
            ],
            TestBattles.Rolls(Hit, NoCritical),
            Flat,
            [Sweep with { Damage = TestBattles.Hits(1000) }]);
        var jin = Get(battle, "jin");
        while (battle.Current.Side != CombatSide.Enemy)
        {
            battle.EndTurn();
        }

        var use = battle.UseSkill(battle.Current.BasicAttack, jin);

        Assert.Same(jin, Assert.Single(use.Strikes).Target);
        Assert.Equal(BattleOutcome.Defeat, battle.Outcome);
        Assert.All(battle.Combatants.Where(c => c.Character.Id.StartsWith("xuesheng", StringComparison.Ordinal)), s => Assert.Equal(100, s.Hp));
    }

    /// <summary>
    /// 工程里的斧劈砍无视目标一部分物理防御，比例写在它的数据里：对有防御的人，它比同一个式子不无视防御的那一份打得多，
    /// 命中与暴击的几率一样；对没有防御的人打得一样多。
    /// </summary>
    [Fact]
    public void 斧劈砍只在算防御减免时少算一部分防御_比例从数据读()
    {
        var axe = ShippedCombat.Content().Skills["axe_chop"];
        var plain = axe with { Id = "plain_axe", Damage = axe.Damage! with { DefenseIgnored = 0 } };
        var armored = TestBattles.Config(panel: TestBattles.FlatPanel(hp: 100, defense: 40, hitRate: 1, dodgeRate: 0, critChance: 0.25, critMultiplier: 1.5));

        var (withAxe, withPlain) = (Odds(axe, armored), Odds(plain, armored));
        var (bareAxe, barePlain) = (Odds(axe, Flat), Odds(plain, Flat));

        Assert.True(axe.Damage!.DefenseIgnored > 0);
        Assert.True(withAxe.Damage > withPlain.Damage, $"斧打 {withAxe.Damage}，不无视防御的打 {withPlain.Damage}");
        Assert.Equal((withPlain.HitChance, withPlain.CriticalChance), (withAxe.HitChance, withAxe.CriticalChance));
        Assert.Equal(barePlain, bareAxe);
    }

    /// <summary>烬拿这个技能站在 (2,2) 瞄准正上的敌人，算一下的那一份。</summary>
    private static StrikeOdds Odds(SkillDefinition weapon, CombatConfig config)
    {
        var battle = Start([Foe("diren1", 2, 1)], TestBattles.NoRolls, weapon: weapon, config: config);
        return battle.Preview(battle.Current.BasicAttack, Get(battle, "diren1"))!;
    }

    /// <summary>5 × 5 的一间屋：烬 (2,2) 拿给的兵器攻击（不给就是剑那一种），学生站在给的那一格（不给就在 (0,4)），再摆给的那几个敌人。</summary>
    private static Battle Start(
        (CharacterDefinition, CombatSide, GridCell)[] foes,
        Func<double> roll,
        SkillDefinition? weapon = null,
        GridCell? student = null,
        CombatConfig? config = null)
    {
        var held = weapon ?? Sweep;
        return TestBattles.Start(
            5,
            5,
            [
                (TestBattles.Character("jin") with { SkillIds = [held.Id] }, CombatSide.Ally, new GridCell(2, 2)),
                (TestBattles.Character("xuesheng"), CombatSide.Ally, student ?? new GridCell(0, 4)),
                .. foes,
            ],
            roll,
            config ?? Flat,
            [held]);
    }

    private static (CharacterDefinition, CombatSide, GridCell) Foe(string id, int x, int y, int agility = 5) =>
        (TestBattles.Character(id, agility: agility), CombatSide.Enemy, new GridCell(x, y));

    private static Combatant Get(Battle battle, string id) => battle.Combatants.Single(c => c.Character.Id == id);
}
