using System.Globalization;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 技能说明框里写什么：效果那一段照技能数据拼，数照施放者此刻的属性算好；消耗、冷却、距离、范围各一行；名字与描述取文本表；
/// 这一回合放不了的另写一行为什么。
/// </summary>
/// <remarks>
/// 拼法用一份假文本表看，每一句写成看得出填了什么的样子；工程里那一份另有几条，核每一句都在、照工程数据拼出来的中文读得通。
/// </remarks>
public class SkillInfoBoxTests
{
    private static readonly TextCatalog Fake = new(new Dictionary<string, string>
    {
        ["skill.basic_attack.name"] = "Basic",
        ["skill.basic_attack.description"] = "basic-desc",
        ["skill_nature.slash.name"] = "Slash",
        ["status.block.name"] = "Block",
        ["status.block.effect"] = "less {0}%",
        ["status.marked.name"] = "Marked",
        ["status.marked.effect"] = "each {0}%",
        ["status.barrier.name"] = "Shield",
        [SkillInfoBox.HealKey] = "heal {0}% hp {1}% mp",
        [SkillInfoBox.HealHpKey] = "heal {0}% hp",
        [SkillInfoBox.HealMpKey] = "heal {0}% mp",
        [SkillInfoBox.BarrierKey] = "{0} blocks {1}",
        [SkillInfoBox.BarrierExprKey] = "{0} blocks {1}, now {2}",
        [SkillInfoBox.AreaAllyKey] = "area ally",
        ["attribute.strength.name"] = "STR",
        ["attribute.agility.name"] = "AGI",
        ["attribute.constitution.name"] = "CON",
        ["attribute.intellect.name"] = "INT",
        [SkillInfoBox.FormulaHintKey] = "hold {0} for formula",
        [SkillInfoBox.DamageExprKey] = "deal {0} {1}, now {2}",
        [SkillInfoBox.DamageExprHitsKey] = "{0}x deal {1} {2}, now {3} each",
        [SkillInfoBox.CasterTermKey] = "{0}*{1}%",
        [SkillInfoBox.DifferenceFormulaKey] = "({0}-T.{0})*{1}%",
        [SkillInfoBox.DamageKey] = "deal {0} {1}",
        [SkillInfoBox.DamageHitsKey] = "{0}x deal {1} {2}",
        [SkillInfoBox.DamageFormulaKey] = "deal [{0}] {1}",
        [SkillInfoBox.DamageHitsFormulaKey] = "{0}x deal [{1}] {2}",
        [SkillInfoBox.TargetTermKey] = "T.{0}*{1}%",
        [SkillInfoBox.DifferenceTermKey] = "({0}-T.{1})*{2}%",
        [SkillInfoBox.TermJoinKey] = "+",
        [SkillInfoBox.TargetStatusKey] = "apply {0} {1} ({2}) for {3}",
        [SkillInfoBox.SelfStatusKey] = "gain {0}: {1}",
        [SkillInfoBox.EffectJoinKey] = "; ",
        [SkillInfoBox.CostNoneKey] = "cost none",
        [SkillInfoBox.CostMpKey] = "cost {0}mp",
        [SkillInfoBox.CooldownKey] = "cd {0}",
        [SkillInfoBox.RangeKey] = "range {0}",
        [SkillInfoBox.RangeNoneKey] = "range -",
        [SkillInfoBox.AreaEnemyKey] = "area one",
        [SkillInfoBox.AreaSelfKey] = "area self",
        [SkillInfoBox.AreaArcKey] = "area arc",
        [SkillInfoBox.UnusableKey] = "no: {0}",
        [SkillInfoBox.DefenseIgnoredKeys[DamageKind.Physical]] = "ignore {0}% pdef, {1}",
        [SkillInfoBox.DefenseIgnoredKeys[DamageKind.Magic]] = "ignore {0}% mdef, {1}",
        [SkillInfoBox.KindKeys[DamageKind.Physical]] = "phys",
        [SkillInfoBox.KindKeys[DamageKind.Magic]] = "magic",
        [SkillInfoBox.KindKeys[DamageKind.PhysicalPenetrating]] = "phys-pen",
        [SkillInfoBox.KindKeys[DamageKind.MagicPenetrating]] = "magic-pen",
        [SkillInfoBox.KindKeys[DamageKind.True]] = "true",
        [SkillInfoBox.UnusableKeys[SkillRefusal.BattleOver]] = "over",
        [SkillInfoBox.UnusableKeys[SkillRefusal.TurnActionUsed]] = "used",
        [SkillInfoBox.UnusableKeys[SkillRefusal.OnCooldown]] = "cd {0} left",
        [SkillInfoBox.UnusableKeys[SkillRefusal.NotEnoughMp]] = "mp {0}/{1}",
    });

    /// <summary>四项属性都是 5 的施放者。</summary>
    private static readonly CharacterAttributes Fives = Attributes(strength: 5);

    /// <summary>剑攻击的形状：斩击，5 + 力量 × 800%。</summary>
    private static readonly SkillDefinition Sword = TestBattles.BasicAttack with
    {
        Damage = Damage(5, Caster(AttributeKind.Strength, 8)),
    };

    [Fact]
    public void 效果照数据拼_数照施放者此刻的属性算好()
    {
        Assert.Equal("deal 45 phys", SkillInfoBox.For(Sword, Fives, TestBattles.Config(), Fake).Effect);
        Assert.Equal("deal 61 phys", SkillInfoBox.For(Sword, Attributes(strength: 7), TestBattles.Config(), Fake).Effect);
    }

    [Fact]
    public void 性质不写进效果_有没有性质效果都一样()
    {
        var plain = Sword with { NatureId = null };

        Assert.NotNull(Sword.NatureId);
        Assert.Equal(
            SkillInfoBox.For(plain, Fives, TestBattles.Config(), Fake).Effect,
            SkillInfoBox.For(Sword, Fives, TestBattles.Config(), Fake).Effect);
    }

    /// <summary>匕首刺击的形状：连刺三下，每下 1 + 敏捷 × 300%。</summary>
    [Fact]
    public void 打几下的写下数与每下多少()
    {
        var dagger = Sword with { Damage = Damage(1, Caster(AttributeKind.Agility, 3)) with { Hits = 3 } };

        Assert.Equal("3x deal 16 phys", SkillInfoBox.For(dagger, Fives, TestBattles.Config(), Fake).Effect);
    }

    /// <summary>斧劈砍的形状：无视目标 50% 物理防御，1 + 力量 × 800%。魔法那一种写魔法防御。</summary>
    [Fact]
    public void 无视几成防御写在伤害前面_照伤害的种类写哪一种防御()
    {
        var axe = Sword with { Damage = Damage(1, Caster(AttributeKind.Strength, 8)) with { DefenseIgnored = 0.5 } };
        var spell = Sword with
        {
            Damage = Damage(1, Caster(AttributeKind.Intellect, 2)) with { Kind = DamageKind.Magic, DefenseIgnored = 0.075 },
        };

        Assert.Equal("ignore 50% pdef, deal 41 phys", SkillInfoBox.For(axe, Fives, TestBattles.Config(), Fake).Effect);
        Assert.Equal("ignore 7.5% mdef, deal 11 magic", SkillInfoBox.For(spell, Fives, TestBattles.Config(), Fake).Effect);
    }

    /// <summary>1 + 力量 × 45%、力量 5 是 3.25：照真打时那样向下取整，写 3。</summary>
    [Fact]
    public void 算出来带小数的向下取整()
    {
        var weak = Sword with { Damage = Damage(1, Caster(AttributeKind.Strength, 0.45)) };

        Assert.Equal("deal 3 phys", SkillInfoBox.For(weak, Fives, TestBattles.Config(), Fake).Effect);
    }

    [Theory]
    [InlineData(DamageKind.PhysicalPenetrating, "phys-pen")]
    [InlineData(DamageKind.MagicPenetrating, "magic-pen")]
    [InlineData(DamageKind.True, "true")]
    public void 伤害的种类照数据写(DamageKind kind, string expected)
    {
        var skill = Sword with { Damage = Damage(1, Caster(AttributeKind.Strength, 8)) with { Kind = kind } };

        Assert.Equal($"deal 41 {expected}", SkillInfoBox.For(skill, Fives, TestBattles.Config(), Fake).Effect);
    }

    /// <summary>
    /// 10 + 智力 × 200% + (敏捷 − 目标的敏捷) × 300% + 目标的力量 × 50%：施放者那两项算成 20，看目标的那两项照式子写，
    /// 施放者减目标的那一项填施放者此刻的敏捷。
    /// </summary>
    [Fact]
    public void 式子看目标的属性时_施放者那几项算好_目标那几项照写()
    {
        var damage = Damage(
            10,
            Caster(AttributeKind.Intellect, 2),
            new DamageTerm { Attribute = AttributeKind.Agility, Of = AttributeOf.CasterMinusTarget, Coefficient = 3 },
            new DamageTerm { Attribute = AttributeKind.Strength, Of = AttributeOf.Target, Coefficient = 0.5 });
        var once = Sword with { Damage = damage };
        var thrice = Sword with { Damage = damage with { Hits = 3 } };

        Assert.Equal("deal [20+(5-T.AGI)*300%+T.STR*50%] phys", SkillInfoBox.For(once, Fives, TestBattles.Config(), Fake).Effect);
        Assert.Equal(
            "3x deal [20+(5-T.AGI)*300%+T.STR*50%] phys", SkillInfoBox.For(thrice, Fives, TestBattles.Config(), Fake).Effect);
    }

    /// <summary>常数是 0 的不写；施放者那几项算出小数的照写小数，要等目标那几项加上才取整。</summary>
    [Fact]
    public void 算不完的式子里常数是0不写_有小数照写()
    {
        var targetOnly = Sword with
        {
            Damage = Damage(0, new DamageTerm { Attribute = AttributeKind.Strength, Of = AttributeOf.Target, Coefficient = 0.5 }),
        };
        var fractional = Sword with
        {
            Damage = Damage(
                2,
                Caster(AttributeKind.Strength, 0.1),
                new DamageTerm { Attribute = AttributeKind.Strength, Of = AttributeOf.Target, Coefficient = 0.5 }),
        };

        Assert.Equal("deal [T.STR*50%] phys", SkillInfoBox.For(targetOnly, Fives, TestBattles.Config(), Fake).Effect);
        Assert.Equal("deal [2.5+T.STR*50%] phys", SkillInfoBox.For(fractional, Fives, TestBattles.Config(), Fake).Effect);
    }

    /// <summary>标记目标：施加 1 层「标记」，每层闪避率降 10%，持续 3 回合；几层、几回合、每层多少都照数据写。</summary>
    [Fact]
    public void 给对方挂的状态写几层_它做什么与持续几回合()
    {
        var deep = TestBattles.MarkTarget with { TargetStatus = TestBattles.Marks(layers: 2, turns: 4, perLayer: 0.075) };

        Assert.Equal("apply 1 Marked (each 10%) for 3", SkillInfoBox.For(TestBattles.MarkTarget, Fives, TestBattles.Config(), Fake).Effect);
        Assert.Equal("apply 2 Marked (each 7.5%) for 4", SkillInfoBox.For(deep, Fives, TestBattles.Config(), Fake).Effect);
    }

    /// <summary>防御给自己挂「格挡」：受到的伤害降低几成读战斗配置里那一格，配置改了说明跟着变。</summary>
    [Fact]
    public void 给自己挂格挡_填战斗配置里受到的伤害降低几成()
    {
        var lighter = TestBattles.Config(damage: TestBattles.Damage with { BlockReduction = 0.3 });

        Assert.Equal("gain Block: less 50%", SkillInfoBox.For(TestBattles.Defend, Fives, TestBattles.Config(), Fake).Effect);
        Assert.Equal("gain Block: less 30%", SkillInfoBox.For(TestBattles.Defend, Fives, lighter, Fake).Effect);
    }

    /// <summary>紧急治疗：回目标 HP 上限与 MP 上限的几成，是 0 的那一样不写；没有式子可看，按不按 Shift 都是这一句。</summary>
    [Fact]
    public void 治疗写回目标HP上限与MP上限的几成_是0的那一样不写()
    {
        var hpOnly = TestBattles.EmergencyTreatment with { Heal = new SkillHeal { HpRatio = 0.4, MpRatio = 0 } };
        var mpOnly = TestBattles.EmergencyTreatment with { Heal = new SkillHeal { HpRatio = 0, MpRatio = 0.075 } };

        var info = SkillInfoBox.For(TestBattles.EmergencyTreatment, Fives, TestBattles.Config(), Fake);

        Assert.Equal("heal 25% hp 10% mp", info.Effect);
        Assert.False(info.HasFormula);
        Assert.Equal("heal 40% hp", SkillInfoBox.For(hpOnly, Fives, TestBattles.Config(), Fake).Effect);
        Assert.Equal("heal 7.5% mp", SkillInfoBox.For(mpOnly, Fives, TestBattles.Config(), Fake).Effect);
    }

    /// <summary>
    /// 凝聚屏障：能挡「10 + 体质 × 100%」，体质 5 写 15，照施放者此刻的属性算、不乘魔法攻击；按住 Shift 写式子与现在是几点。
    /// 只有常数的没有式子可看。
    /// </summary>
    [Fact]
    public void 屏障写能挡几点_按住键写式子_只有常数的没有式子()
    {
        var flat = TestBattles.CondenseBarrier with { Barrier = new SkillBarrier { Base = 12, Terms = [] } };

        var info = SkillInfoBox.For(TestBattles.CondenseBarrier, Fives, TestBattles.Config(), Fake);

        Assert.Equal("Shield blocks 15", info.Effect);
        Assert.Equal("Shield blocks 10+CON*100%, now 15", info.EffectFormula);
        Assert.Equal(["Shield blocks 15", "hold Shift for formula"], info.ParagraphsFor(showFormula: false)[0]);
        Assert.False(SkillInfoBox.For(flat, Fives, TestBattles.Config(), Fake).HasFormula);
    }

    [Fact]
    public void 对自己或友方一人放的_距离写几格_范围写那一句()
    {
        var info = SkillInfoBox.For(TestBattles.EmergencyTreatment, Fives, TestBattles.Config(), Fake);

        Assert.Equal(("cost 20mp", "cd 3", "range 3", "area ally"), (info.Cost, info.Cooldown, info.Range, info.Area));
    }

    [Fact]
    public void 打人又给自己挂状态的_两段用分号连()
    {
        var guarded = Sword with { SelfStatusId = CombatStatusIds.Block };

        Assert.Equal("deal 45 phys; gain Block: less 50%", SkillInfoBox.For(guarded, Fives, TestBattles.Config(), Fake).Effect);
    }

    [Fact]
    public void 消耗冷却距离范围各一行_名字与描述取文本表()
    {
        var mark = SkillInfoBox.For(TestBattles.MarkTarget, Fives, TestBattles.Config(), Fake);
        var defend = SkillInfoBox.For(TestBattles.Defend, Fives, TestBattles.Config(), Fake);
        var sweep = SkillInfoBox.For(Sword with { Area = SkillArea.Arc }, Fives, TestBattles.Config(), Fake);

        Assert.Equal(("cost 5mp", "cd 3", "range 5", "area one"), (mark.Cost, mark.Cooldown, mark.Range, mark.Area));
        Assert.Equal(("cost none", "cd 1", "range -", "area self"), (defend.Cost, defend.Cooldown, defend.Range, defend.Area));
        Assert.Equal(("cost none", "range 1", "area arc"), (sweep.Cost, sweep.Range, sweep.Area));
        Assert.Equal(("Basic", "basic-desc"), (sweep.Name, sweep.Description));
    }

    /// <summary>名字下面那一块：效果一段，距离、范围、冷却、消耗一段，描述放在最后一段。没有式子可看的效果不写提示。</summary>
    [Fact]
    public void 能滚的那一块照desc的先后分段_描述放在最后()
    {
        var info = SkillInfoBox.For(TestBattles.MarkTarget, Fives, TestBattles.Config(), Fake);

        Assert.False(info.HasFormula);
        Assert.Equal(3, info.Paragraphs.Count);
        Assert.Equal([info.Effect], info.Paragraphs[0]);
        Assert.Equal(["range 5", "area one", "cd 3", "cost 5mp"], info.Paragraphs[1]);
        Assert.Equal([info.Description], info.Paragraphs[2]);
        Assert.Equal(info.Paragraphs, info.ParagraphsFor(showFormula: true));
    }

    [Fact]
    public void 有式子的效果_按住键换成式子_下面一行小提示跟着换()
    {
        var info = SkillInfoBox.For(Sword, Fives, TestBattles.Config(), Fake);

        Assert.True(info.HasFormula);
        Assert.Equal(["deal 45 phys", "hold Shift for formula"], info.ParagraphsFor(showFormula: false)[0]);
        Assert.Equal(["deal 5+STR*800% phys, now 45"], info.ParagraphsFor(showFormula: true)[0]);
        Assert.Equal(info.ParagraphsFor(false)[1], info.ParagraphsFor(true)[1]);
        Assert.Equal(info.ParagraphsFor(false)[2], info.ParagraphsFor(true)[2]);
    }

    [Fact]
    public void 式子写法_常数加每一项属性乘百分之几_属性写名字不代入数()
    {
        var dagger = Sword with { Damage = Damage(1, Caster(AttributeKind.Agility, 3)) with { Hits = 3 } };
        var axe = Sword with { Damage = Damage(1, Caster(AttributeKind.Strength, 8)) with { DefenseIgnored = 0.5 } };

        Assert.Equal("3x deal 1+AGI*300% phys, now 16 each", SkillInfoBox.For(dagger, Fives, TestBattles.Config(), Fake).EffectFormula);
        Assert.Equal("ignore 50% pdef, deal 1+STR*800% phys, now 41", SkillInfoBox.For(axe, Fives, TestBattles.Config(), Fake).EffectFormula);
    }

    [Fact]
    public void 式子看目标的属性时不写现在是几点_施放者那几项也照写名字()
    {
        var damage = Damage(
            10,
            Caster(AttributeKind.Intellect, 2),
            new DamageTerm { Attribute = AttributeKind.Agility, Of = AttributeOf.CasterMinusTarget, Coefficient = 3 },
            new DamageTerm { Attribute = AttributeKind.Strength, Of = AttributeOf.Target, Coefficient = 0.5 });
        var skill = Sword with { Damage = damage };

        Assert.Equal(
            "deal [10+INT*200%+(AGI-T.AGI)*300%+T.STR*50%] phys",
            SkillInfoBox.For(skill, Fives, TestBattles.Config(), Fake).EffectFormula);
    }

    [Fact]
    public void 只有常数没有式子可看_式子写法与算好的数一样()
    {
        var flat = Sword with { Damage = Damage(7) };

        var info = SkillInfoBox.For(flat, Fives, TestBattles.Config(), Fake);

        Assert.Equal(info.Effect, info.EffectFormula);
        Assert.False(info.HasFormula);
    }

    /// <summary>
    /// 每人 MP 20。开打时烬的技能都放得了；烬标记了敌人，这一回合占回合的都写出过手了；
    /// 下一轮标记目标还要冷却 2 回合，别的放得了。
    /// </summary>
    [Fact]
    public void 放得了的没有那一行_放不了的写为什么()
    {
        var battle = Start(mp: 20);
        var jin = battle.Current;
        var mark = jin.Skills.Single(s => s.Id == TestBattles.MarkTarget.Id);
        Assert.All(jin.Skills, skill => Assert.Null(SkillInfoBox.UnusableLine(battle, skill, Fake)));

        Assert.True(battle.UseSkill(mark, battle.Combatants.Single(c => c.Side == CombatSide.Enemy)).Used);

        Assert.All(jin.Skills, skill => Assert.Equal("no: used", SkillInfoBox.UnusableLine(battle, skill, Fake)));
        do
        {
            battle.EndTurn();
        }
        while (battle.Current != jin);

        Assert.Equal(2, battle.Round);
        Assert.Equal("no: cd 2 left", SkillInfoBox.UnusableLine(battle, mark, Fake));
        Assert.Null(SkillInfoBox.UnusableLine(battle, jin.BasicAttack, Fake));
    }

    [Fact]
    public void MP不够的写要几点与还剩几点()
    {
        var battle = Start(mp: 4);
        var mark = battle.Current.Skills.Single(s => s.Id == TestBattles.MarkTarget.Id);

        Assert.Equal("no: mp 5/4", SkillInfoBox.UnusableLine(battle, mark, Fake));
    }

    [Fact]
    public void 文本表里那一句的占位写错了_报出是哪一条()
    {
        var broken = new TextCatalog(new Dictionary<string, string>
        {
            [SkillInfoBox.CooldownKey] = "cd {1}",
        });

        var error = Assert.Throws<InvalidDataException>(() => SkillInfoBox.For(TestBattles.Defend, Fives, TestBattles.Config(), broken));
        Assert.Contains(SkillInfoBox.CooldownKey, error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// 工程里的文本表与技能：这一框要的每一句都在；拿烬此刻的属性拼每一个技能，没有缺文本的占位、没填的花括号，
    /// 也没有像素字体里没有的那个负号（U+2212）。几个技能拼出来的中文照工程数据核一遍，数从数据里取。
    /// </summary>
    [Fact]
    public void 工程里的文本表有这一框的每一句_照工程数据拼出来读得通()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var text = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
        var content = ShippedCombat.Content();
        var jin = content.Characters["jin"].Attributes;
        Assert.Empty(text.MissingKeys(SkillInfoBox.TextKeys));
        Assert.Empty(text.MissingKeys(content.TextKeys));

        var infos = content.Skills.Values.ToDictionary(s => s.Id, s => SkillInfoBox.For(s, jin, content.Config, text));

        Assert.All(
            infos.Values.SelectMany(i => (string[])[i.Name, i.Effect, i.Cost, i.Cooldown, i.Range, i.Area, i.Description]),
            line => Assert.True(
                !line.Contains('{', StringComparison.Ordinal) && !line.Contains('◆', StringComparison.Ordinal) && !line.Contains('\u2212'),
                $"拼出来的这一行不对：{line}"));
        Assert.Equal($"造成 {AmountOf(content, "sword_attack", jin)} 点物理伤害", infos["sword_attack"].Effect);
        Assert.Equal(
            $"无视目标 {Percent(content.Skills["axe_chop"].Damage!.DefenseIgnored)}% 物理防御，造成 {AmountOf(content, "axe_chop", jin)} 点物理伤害",
            infos["axe_chop"].Effect);
        Assert.Equal(
            $"连打 {content.Skills["dagger_stab"].Damage!.Hits} 下，每下造成 {AmountOf(content, "dagger_stab", jin)} 点物理伤害",
            infos["dagger_stab"].Effect);
        var marks = content.MarkTarget.TargetStatus!;
        Assert.Equal(
            $"施加 {marks.Layers} 层「标记」（每层闪避率降低 {Percent(marks.PerLayer)}%），持续 {marks.Turns} 回合", infos["mark_target"].Effect);
        Assert.Equal(
            $"获得「格挡」：到自己下一回合为止，受到的伤害降低 {Percent(content.Config.Damage.BlockReduction)}%", infos["defend"].Effect);
        var mark = content.MarkTarget;
        Assert.Equal(
            ($"消耗：{mark.MpCost} MP", $"冷却：{mark.Cooldown} 回合", $"距离：{mark.Range} 格", "范围：对方一人"),
            (infos["mark_target"].Cost, infos["mark_target"].Cooldown, infos["mark_target"].Range, infos["mark_target"].Area));
        Assert.Equal(("消耗：无", "距离：—", "范围：自己"), (infos["defend"].Cost, infos["defend"].Range, infos["defend"].Area));
        Assert.Equal("范围：面前一排三格，最多命中 3 人", infos["sword_attack"].Area);
        Assert.Equal(text["skill.mark_target.description"], infos["mark_target"].Description);

        // 需求文档里写的那两句：凝聚屏障写能挡几点、按住 Shift 写式子，紧急治疗写回目标 HP 上限与 MP 上限的几成。
        var heal = content.Skills["emergency_treatment"].Heal!;
        Assert.Equal($"恢复目标 HP 上限的 {Percent(heal.HpRatio)}%、MP 上限的 {Percent(heal.MpRatio)}%", infos["emergency_treatment"].Effect);
        var barrier = content.Skills["condense_barrier"].Barrier!;
        var blocks = (int)Math.Floor(barrier.Amount(jin));
        var coefficient = Percent(Assert.Single(barrier.Terms).Coefficient);
        Assert.Equal($"施加「屏障」，能挡 {blocks} 点伤害", infos["condense_barrier"].Effect);
        Assert.Equal($"施加「屏障」，能挡 体质 × {coefficient}% 点伤害，现在 {blocks} 点", infos["condense_barrier"].EffectFormula);
        Assert.All(
            (string[])["emergency_treatment", "condense_barrier"],
            id => Assert.Equal("范围：自己或友方一人", infos[id].Area));
    }

    /// <summary>一间 3 × 3 的屋，烬 (0,0) 先出手、学生 (0,2)、敌人 (2,2)；面板每一项都是 1，只有 HP 与 MP 给定。</summary>
    private static Battle Start(int mp) => TestBattles.Start(
        3,
        3,
        [
            (TestBattles.Character("jin"), CombatSide.Ally, new GridCell(0, 0)),
            (TestBattles.Character("xuesheng"), CombatSide.Ally, new GridCell(0, 2)),
            (TestBattles.Character("diren1"), CombatSide.Enemy, new GridCell(2, 2)),
        ],
        config: TestBattles.Config(panel: TestBattles.FlatPanel(hp: 100, mp: mp)));

    /// <summary>力量给定、别的都是 5 的属性。</summary>
    private static CharacterAttributes Attributes(int strength) =>
        new() { Strength = strength, Agility = 5, Constitution = 5, Intellect = 5 };

    /// <summary>施放者自己的一项属性乘一个系数。</summary>
    private static DamageTerm Caster(AttributeKind attribute, double coefficient) =>
        new() { Attribute = attribute, Of = AttributeOf.Caster, Coefficient = coefficient };

    /// <summary>物理、打一下、不穿透也不无视防御的一份伤害：常数加给的那几项。</summary>
    private static SkillDamage Damage(double amount, params DamageTerm[] terms) => TestBattles.Hits(amount) with { Terms = terms };

    /// <summary>工程里这个技能拿这份属性算出来的伤害，向下取整：那一份的式子只看施放者。</summary>
    private static int AmountOf(CombatContent content, string skillId, CharacterAttributes caster) =>
        (int)Math.Floor(content.Skills[skillId].Damage!.Amount(caster, caster));

    /// <summary>比例写成说明里的百分数：最多两位小数，0.1 写 10。</summary>
    private static string Percent(double ratio) =>
        Math.Round(ratio * 100, 2).ToString("0.##", CultureInfo.InvariantCulture);
}
