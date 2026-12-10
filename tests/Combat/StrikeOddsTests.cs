using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>一个技能打一个人：命中几率、伤害与暴击照 desc 的公式算，算完向下取整、最少 1 点。</summary>
/// <remarks>
/// 配置照 <see cref="TestBattles.Config"/>：命中 5%–95%，闪避的距离倍率 0.5、0.75、1，K 为 60，「格挡」少一半。
/// 不给技能就用一个只有常数 40 的物理技能，攻击默认 100%。
/// </remarks>
public class StrikeOddsTests
{
    private static readonly CombatConfig Config = TestBattles.Config();
    private static readonly SkillDefinition Forty = TestBattles.BasicAttackDealing(40);

    [Theory]
    [InlineData(1, 0.8)]    // 0.9 − 0.2 × 0.5
    [InlineData(2, 0.75)]   // 0.9 − 0.2 × 0.75
    [InlineData(3, 0.7)]    // 0.9 − 0.2 × 1
    [InlineData(9, 0.7)]    // 比那一串还远的取最后一个
    public void 命中几率是攻方命中率减守方面板闪避率乘距离倍率(int distance, double expected)
    {
        var odds = Compute(Panel(hitRate: 0.9), Panel(dodgeRate: 0.2), distance: distance);

        Assert.Equal(expected, odds.HitChance, precision: 10);
    }

    [Theory]
    [InlineData(2.0, 0.0, 0.95)]
    [InlineData(0.1, 1.0, 0.05)]   // 0.1 − 1 × 0.5 是负的
    public void 命中几率限制在5到95之间(double hitRate, double dodgeRate, double expected)
    {
        var odds = Compute(Panel(hitRate: hitRate), Panel(dodgeRate: dodgeRate));

        Assert.Equal(expected, odds.HitChance, precision: 10);
    }

    /// <summary>工作区根 desc/各类公式计算.md 的「命中」：命中几率四舍五入成整数百分比，正好一半的往上进。</summary>
    [Theory]
    [InlineData(0.05, 5)]
    [InlineData(0.95, 95)]
    [InlineData(0.955, 96)]
    [InlineData(0.825, 83)]
    [InlineData(0.145, 15)]
    [InlineData(0.785, 79)]
    [InlineData(0.8049, 80)]
    [InlineData(0.7999999999, 80)]
    [InlineData(1.0, 100)]
    public void 命中几率四舍五入成整数百分比(double chance, int expected)
    {
        Assert.Equal(expected, StrikeOdds.PercentOf(chance));
        Assert.Equal(expected, new StrikeOdds(HitChance: chance, CriticalChance: 0, Damage: 1, CriticalDamage: 1).HitPercent);
    }

    /// <summary>需求文档里那个例子：「5 + 力量 × 60%」、力量 10、攻击 100%、防御 0、不暴击，打 11。</summary>
    [Fact]
    public void 技能的伤害照它的式子算()
    {
        var skill = Skill(5, Term(AttributeKind.Strength, AttributeOf.Caster, 0.6));

        var odds = Compute(Panel(), Panel(defense: 0), skill: skill, attackerAttributes: Attributes(strength: 10));

        Assert.Equal(11, odds.Damage);
    }

    [Fact]
    public void 式子里的几项各代各的属性_相加()
    {
        // 1 + 力量 × 50% + 敏捷 × 200% = 1 + 3 + 14。
        var skill = Skill(
            1, Term(AttributeKind.Strength, AttributeOf.Caster, 0.5), Term(AttributeKind.Agility, AttributeOf.Caster, 2));

        var odds = Compute(Panel(), Panel(defense: 0), skill: skill, attackerAttributes: Attributes(strength: 6, agility: 7));

        Assert.Equal(18, odds.Damage);
    }

    [Theory]
    [InlineData(10, 4, 4)]    // 1 + (10 − 4) × 50%
    [InlineData(2, 10, 1)]    // 1 + (2 − 10) × 50% 是负的，照算，最后取最少 1 点
    public void 属性可以写两人之差_差是负数时照算(int casterStrength, int targetStrength, int expected)
    {
        var skill = Skill(1, Term(AttributeKind.Strength, AttributeOf.CasterMinusTarget, 0.5));

        var odds = Compute(
            Panel(),
            Panel(defense: 0),
            skill: skill,
            attackerAttributes: Attributes(strength: casterStrength),
            defenderAttributes: Attributes(strength: targetStrength));

        Assert.Equal(expected, odds.Damage);
    }

    [Fact]
    public void 属性可以写目标的()
    {
        var skill = Skill(0, Term(AttributeKind.Constitution, AttributeOf.Target, 1));

        var odds = Compute(
            Panel(), Panel(defense: 0), skill: skill, attackerAttributes: Attributes(constitution: 99), defenderAttributes: Attributes(constitution: 7));

        Assert.Equal(7, odds.Damage);
    }

    [Fact]
    public void 伤害是技能的伤害乘攻击乘一减防御减免_暴击时再乘暴击倍率()
    {
        // 防御减免 = 20 ÷ (20 + 60) = 0.25。攻击 120% 是宝物、天赋与状态以后会给的那种。
        var odds = Compute(Panel(critMultiplier: 1.5), Panel(defense: 20));
        var stronger = Compute(Panel(attack: 1.2, critMultiplier: 1.5), Panel(defense: 20));

        Assert.Equal(30, odds.Damage);
        Assert.Equal(45, odds.CriticalDamage);
        Assert.Equal(36, stronger.Damage);
    }

    [Fact]
    public void 算完才向下取整()
    {
        // 40 × (1 − 8 ÷ 68) = 35.29…；暴击 × 1.45 是 51.17…
        var odds = Compute(Panel(critMultiplier: 1.45), Panel(defense: 8));

        Assert.Equal(35, odds.Damage);
        Assert.Equal(51, odds.CriticalDamage);
    }

    /// <summary>100 × 1.15 在浮点里是 114.99999999999999，直接取整会少 1 点。</summary>
    [Fact]
    public void 本该是整数的不因浮点误差少1点()
    {
        var odds = Compute(Panel(attack: 1.15), Panel(defense: 0), skill: TestBattles.BasicAttackDealing(100));

        Assert.Equal(115, odds.Damage);
    }

    [Theory]
    [InlineData(5, 32)]    // 有效防御 15：40 × (1 − 15 ÷ 75)
    [InlineData(20, 40)]   // 扣到 0
    [InlineData(50, 40)]   // 扣过头也只到 0，不放大伤害
    public void 穿透先从防御里扣_最少扣到0(int penetration, int expected)
    {
        var skill = Forty with { Damage = TestBattles.Hits(40, penetration: penetration) };

        var odds = Compute(Panel(), Panel(defense: 20), skill: skill);

        Assert.Equal(expected, odds.Damage);
    }

    /// <summary>
    /// 无视目标一部分防御：先按比例少算对方本来的防御，再减穿透，最少减到 0。防御 40、无视一半：有效防御 20，
    /// 40 × (1 − 20 ÷ 80) = 30；再穿透 10：有效防御 10，40 × (1 − 10 ÷ 70) = 34.28…；穿透 30 就减到 0。
    /// 先减穿透再按比例的话，穿透 10 时有效防御是 15，打 32，所以这一条分得出先后。
    /// </summary>
    [Theory]
    [InlineData(0.5, 0, 30)]
    [InlineData(0.5, 10, 34)]
    [InlineData(0.5, 30, 40)]
    [InlineData(1.0, 0, 40)]
    public void 无视的那一部分防御先少算_再减穿透(double ignored, int penetration, int expected)
    {
        var skill = Forty with { Damage = TestBattles.Hits(40, penetration: penetration, defenseIgnored: ignored) };

        var odds = Compute(Panel(), Panel(defense: 40), skill: skill);

        Assert.Equal(expected, odds.Damage);
    }

    /// <summary>无视防御只在算防御减免时少算：对方没有防御时，无视多少都打一样多，命中、暴击也不变。</summary>
    [Fact]
    public void 无视防御只少算防御_别的都不碰()
    {
        var plain = Compute(Panel(critChance: 0.25, critMultiplier: 1.5), Panel(defense: 0, dodgeRate: 0.2));
        var ignoring = Compute(
            Panel(critChance: 0.25, critMultiplier: 1.5),
            Panel(defense: 0, dodgeRate: 0.2),
            skill: Forty with { Damage = TestBattles.Hits(40, defenseIgnored: 0.5) });

        Assert.Equal(plain, ignoring);
    }

    [Fact]
    public void 物理技能读物理那一套_魔法技能读魔法那一套()
    {
        var attacker = Panel(critChance: 0.1, critMultiplier: 1.5) with
        {
            MagicAttack = 2.0,
            MagicCritChance = 0.3,
            MagicCritMultiplier = 2.0,
        };
        var defender = Panel(defense: 20) with { MagicDefense = 60 };

        var physical = Compute(attacker, defender);
        var magic = Compute(attacker, defender, skill: Forty with { Damage = TestBattles.Hits(40, DamageKind.Magic) });

        Assert.Equal((30, 45, 0.1), (physical.Damage, physical.CriticalDamage, physical.CriticalChance));
        Assert.Equal((40, 80, 0.3), (magic.Damage, magic.CriticalDamage, magic.CriticalChance));   // 40 × 2 × (1 − 60 ÷ 120)
    }

    [Fact]
    public void 穿透伤害不算防御_攻击暴击与格挡照算_读它那一边()
    {
        var attacker = Panel(critMultiplier: 1.5) with { MagicAttack = 2.0, MagicCritMultiplier = 2.0 };
        var defender = Panel(defense: 1000) with { MagicDefense = 1000 };

        var physical = Compute(attacker, defender, skill: Forty with { Damage = TestBattles.Hits(40, DamageKind.PhysicalPenetrating) });
        var magic = Compute(attacker, defender, skill: Forty with { Damage = TestBattles.Hits(40, DamageKind.MagicPenetrating) });
        var blocked = Compute(
            attacker, defender, blocking: true, skill: Forty with { Damage = TestBattles.Hits(40, DamageKind.PhysicalPenetrating) });

        Assert.Equal((40, 60), (physical.Damage, physical.CriticalDamage));
        Assert.Equal((80, 160), (magic.Damage, magic.CriticalDamage));
        Assert.Equal((20, 30), (blocked.Damage, blocked.CriticalDamage));
    }

    [Fact]
    public void 真实伤害必定命中_写多少扣多少()
    {
        var attacker = Panel(attack: 3, hitRate: 0.1, critChance: 1, critMultiplier: 2);
        var defender = Panel(defense: 1000, dodgeRate: 1);

        var odds = Compute(attacker, defender, blocking: true, distance: 3, skill: Forty with { Damage = TestBattles.Hits(25, DamageKind.True) });

        Assert.Equal(new StrikeOdds(HitChance: 1, CriticalChance: 0, Damage: 25, CriticalDamage: 25), odds);
    }

    [Fact]
    public void 挂着格挡受到的伤害降低_降低多少从配置读()
    {
        var quarter = TestBattles.Config(damage: TestBattles.Damage with { BlockReduction = 0.25 });

        var half = Compute(Panel(critMultiplier: 1.5), Panel(defense: 20), blocking: true);
        var lighter = Compute(Panel(critMultiplier: 1.5), Panel(defense: 20), blocking: true, config: quarter);

        Assert.Equal((15, 22), (half.Damage, half.CriticalDamage));         // 30 × 0.5；45 × 0.5 = 22.5
        Assert.Equal((22, 33), (lighter.Damage, lighter.CriticalDamage));   // 30 × 0.75 = 22.5；45 × 0.75 = 33.75
    }

    [Theory]
    [InlineData(DamageKind.Physical)]
    [InlineData(DamageKind.True)]
    public void 伤害最少1点_挂着格挡与暴击也一样(DamageKind kind)
    {
        var odds = Compute(
            Panel(critMultiplier: 1.5), Panel(defense: 1000), blocking: true, skill: Forty with { Damage = TestBattles.Hits(0.5, kind) });

        Assert.Equal((1, 1), (odds.Damage, odds.CriticalDamage));
    }

    [Fact]
    public void 暴击几率是攻方的那一项_限制在0到1之间()
    {
        Assert.Equal(0.25, Compute(Panel(critChance: 0.25), Panel()).CriticalChance, precision: 10);
        Assert.Equal(1.0, Compute(Panel(critChance: 1.5), Panel()).CriticalChance, precision: 10);
    }

    [Fact]
    public void 不造成伤害的技能算不出_隔0格当场报错()
    {
        Assert.Throws<ArgumentException>(() => Compute(Panel(), Panel(), skill: TestBattles.Defend));
        Assert.Throws<ArgumentOutOfRangeException>(() => Compute(Panel(), Panel(), distance: 0));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => Compute(Panel(), Panel(), distance: 0, skill: Forty with { Damage = TestBattles.Hits(1, DamageKind.True) }));
    }

    private static StrikeOdds Compute(
        CombatPanel attacker,
        CombatPanel defender,
        bool blocking = false,
        SkillDefinition? skill = null,
        int distance = 1,
        CombatConfig? config = null,
        CharacterAttributes? attackerAttributes = null,
        CharacterAttributes? defenderAttributes = null) => StrikeOdds.Compute(
            attacker: attacker,
            attackerAttributes: attackerAttributes ?? Attributes(),
            defender: defender,
            defenderAttributes: defenderAttributes ?? Attributes(),
            defenderBlocking: blocking,
            skill: skill ?? Forty,
            distance: distance,
            config: config ?? Config);

    /// <summary>一个物理技能：式子是给的常数加给的那几项。</summary>
    private static SkillDefinition Skill(double baseDamage, params DamageTerm[] terms) =>
        Forty with
        {
            Damage = new SkillDamage
            {
                Kind = DamageKind.Physical, Base = baseDamage, Terms = terms, DefenseIgnored = 0, Penetration = 0, Hits = 1,
            },
        };

    private static DamageTerm Term(AttributeKind attribute, AttributeOf of, double coefficient) =>
        new() { Attribute = attribute, Of = of, Coefficient = coefficient };

    private static CharacterAttributes Attributes(int strength = 0, int agility = 0, int constitution = 0, int intellect = 0) =>
        new() { Strength = strength, Agility = agility, Constitution = constitution, Intellect = intellect };

    /// <summary>一份面板：给的那几项物理与魔法同一个数，其余是不碍事的数。攻击默认 100%。</summary>
    private static CombatPanel Panel(
        double attack = 1,
        int defense = 0,
        double hitRate = 1,
        double dodgeRate = 0,
        double critChance = 0,
        double critMultiplier = 1) => new(
            HpMax: 100,
            MpMax: 10,
            HpRegen: 1,
            MpRegen: 1,
            PhysicalAttack: attack,
            MagicAttack: attack,
            PhysicalDefense: defense,
            MagicDefense: defense,
            ToughnessMax: 10,
            HitRate: hitRate,
            DodgeRate: dodgeRate,
            PhysicalCritChance: critChance,
            MagicCritChance: critChance,
            PhysicalCritMultiplier: critMultiplier,
            MagicCritMultiplier: critMultiplier);
}
