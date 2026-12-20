using System.Globalization;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.Rules.Combat;

/// <summary>技能说明框里写的那几样，每一样都是填好的一行。</summary>
/// <param name="Name">名字。</param>
/// <param name="Effect">效果：照技能数据生成，数照施放者此刻的属性算好。</param>
/// <param name="EffectFormula">效果的式子写法：按住 Shift 时换成它，伤害那一段写式子而不是算好的数。没有式子可写时与 <paramref name="Effect"/> 一样。</param>
/// <param name="Cost">消耗那一行。</param>
/// <param name="Cooldown">冷却那一行。</param>
/// <param name="Range">距离那一行。</param>
/// <param name="Area">范围那一行。</param>
/// <param name="Description">描述：主角讲这个技能的那段话，补充说明，放在最后。</param>
/// <param name="FormulaHint">效果下面的小提示：按住 Shift 可以查看具体计算公式。只有效果有式子可看、而且没按着时才写出来。</param>
public sealed record SkillInfo(
    string Name, string Effect, string EffectFormula, string Cost, string Cooldown, string Range, string Area, string Description,
    string FormulaHint)
{
    /// <summary>效果有式子可看：式子写法与算好的数不一样。</summary>
    public bool HasFormula => EffectFormula != Effect;

    /// <summary>
    /// 名字下面那一块能滚的字，一段一组、照这个先后：效果；距离、范围、冷却、消耗各一行；描述。
    /// 先后照工作区根 desc/战斗规则.md 的「技能」（对玩家要紧的在前，描述是补充说明、放在最后）；
    /// 段与段之间空一整行（设计仓 production/界面绘制约定.md 的「排版：间距、行宽、行距与字色」）。
    /// </summary>
    public IReadOnlyList<IReadOnlyList<string>> Paragraphs => ParagraphsFor(showFormula: false);

    /// <summary>同上；按住 Shift 时效果换成式子、小提示不写，没按着时效果下面写一行小提示，没有式子可看的不写提示。</summary>
    /// <param name="showFormula">是不是按着 Shift。</param>
    public IReadOnlyList<IReadOnlyList<string>> ParagraphsFor(bool showFormula)
    {
        IReadOnlyList<string> effect = !HasFormula
            ? [Effect]
            : showFormula ? [EffectFormula] : [Effect, FormulaHint];
        return [effect, [Range, Area, Cooldown, Cost], [Description]];
    }
}

/// <summary>
/// 右键技能栏上的一个技能时，说明框里写什么：名字、效果、消耗、冷却、距离、范围与描述，这一回合放不了的另写一行为什么
/// （工作区根 desc/战斗规则.md 的「技能」：效果照「技能」里效果那一列，数算好了显示，描述放在最后）。
/// </summary>
/// <remarks>
/// 效果那一段照技能数据生成，不抄 desc 那一列：desc 里的字母是还没定的数，数据里填的是起步值，照数据写才与真打时的数对得上。
/// 先写伤害、治疗与屏障，再写给对方挂的、给自己挂的，几段之间用分号连。性质（斩击、穿刺、钝击）不写进说明框：它对玩家没有可读的信息。
/// 伤害写这个技能的式子算出来的数（desc/各类公式计算.md「伤害」里的「这个技能的伤害」），攻击、防御与暴击都不算，
/// 与真打时一样向下取整；屏障的抵挡量同样不乘魔法攻击、不算暴击。式子里有目标的属性时算不完：施放者那几项算进常数，
/// 目标那几项照式子写。治疗写回目标 HP 上限与 MP 上限的几成。
///
/// 描述是文本表里那一句，与 desc 那一列逐字相同由设计仓检查器核（设计仓 tools/check_docs.py）。系（类型那一格）与准备回合，
/// 等用到它们的技能落地时（设计仓台账 GP-31）再加。字全在文本表里，这里只挑哪一句、填哪几个数。
/// </remarks>
public static class SkillInfoBox
{
    /// <summary>效果下面的小提示，填看式子那个键：按住 Shift 可以查看具体计算公式。</summary>
    public const string FormulaHintKey = "ui.skill_info.hint.formula";

    /// <summary>式子写法，能算完的伤害打一下的：依次填式子、伤害的种类与现在是几点。</summary>
    public const string DamageExprKey = "ui.skill_info.damage_expr";

    /// <summary>式子写法，能算完的伤害打几下的：依次填几下、式子、伤害的种类与每下现在是几点。</summary>
    public const string DamageExprHitsKey = "ui.skill_info.damage_expr_hits";

    /// <summary>式子里一项施放者自己的属性，依次填属性的名字与百分数。</summary>
    public const string CasterTermKey = "ui.skill_info.term.caster";

    /// <summary>式子里一项施放者减目标的属性，不代入数的写法，依次填属性的名字与百分数。</summary>
    public const string DifferenceFormulaKey = "ui.skill_info.term.difference_formula";

    /// <summary>打一下的伤害，依次填几点与伤害的种类。</summary>
    public const string DamageKey = "ui.skill_info.damage";

    /// <summary>打几下的伤害，依次填几下、每下几点与伤害的种类。</summary>
    public const string DamageHitsKey = "ui.skill_info.damage_hits";

    /// <summary>式子里有目标的属性、算不完的伤害，打一下的：依次填式子与伤害的种类。</summary>
    public const string DamageFormulaKey = "ui.skill_info.damage_formula";

    /// <summary>式子里有目标的属性、算不完的伤害，打几下的：依次填几下、式子与伤害的种类。</summary>
    public const string DamageHitsFormulaKey = "ui.skill_info.damage_hits_formula";

    /// <summary>式子里一项目标的属性，依次填属性的名字与百分数。</summary>
    public const string TargetTermKey = "ui.skill_info.term.target";

    /// <summary>式子里一项施放者减目标的属性，依次填施放者那一项此刻的数、属性的名字与百分数。</summary>
    public const string DifferenceTermKey = "ui.skill_info.term.difference";

    /// <summary>式子里几项之间用什么连。</summary>
    public const string TermJoinKey = "ui.skill_info.term.join";

    /// <summary>HP 与 MP 都回的治疗，依次填 HP 上限的百分数与 MP 上限的百分数。</summary>
    public const string HealKey = "ui.skill_info.heal";

    /// <summary>只回 HP 的治疗，填 HP 上限的百分数。</summary>
    public const string HealHpKey = "ui.skill_info.heal_hp";

    /// <summary>只回 MP 的治疗，填 MP 上限的百分数。</summary>
    public const string HealMpKey = "ui.skill_info.heal_mp";

    /// <summary>挂「屏障」，依次填屏障的名字与能挡几点。</summary>
    public const string BarrierKey = "ui.skill_info.barrier";

    /// <summary>挂「屏障」的式子写法，依次填屏障的名字、式子与现在能挡几点。</summary>
    public const string BarrierExprKey = "ui.skill_info.barrier_expr";

    /// <summary>给对方挂的状态，依次填几层、状态的名字、它做什么、持续几回合。</summary>
    public const string TargetStatusKey = "ui.skill_info.target_status";

    /// <summary>给自己挂的状态，依次填状态的名字与它做什么。</summary>
    public const string SelfStatusKey = "ui.skill_info.self_status";

    /// <summary>效果里几段之间用什么连。</summary>
    public const string EffectJoinKey = "ui.skill_info.effect_join";

    /// <summary>什么都不耗时的消耗那一行。</summary>
    public const string CostNoneKey = "ui.skill_info.cost_none";

    /// <summary>花 MP 时的消耗那一行，填几点。</summary>
    public const string CostMpKey = "ui.skill_info.cost_mp";

    /// <summary>冷却那一行，填几回合。</summary>
    public const string CooldownKey = "ui.skill_info.cooldown";

    /// <summary>距离那一行，填几格。</summary>
    public const string RangeKey = "ui.skill_info.range";

    /// <summary>不用选目标的技能的距离那一行。</summary>
    public const string RangeNoneKey = "ui.skill_info.range_none";

    /// <summary>只打点的那一个对面的人的范围那一行。</summary>
    public const string AreaEnemyKey = "ui.skill_info.area.enemy";

    /// <summary>对自己放的技能的范围那一行。</summary>
    public const string AreaSelfKey = "ui.skill_info.area.self";

    /// <summary>对自己或友方一人放的技能的范围那一行。</summary>
    public const string AreaAllyKey = "ui.skill_info.area.ally";

    /// <summary>剑攻击那一种范围那一行（<see cref="SkillArea.Arc"/>）。</summary>
    public const string AreaArcKey = "ui.skill_info.area.arc";

    /// <summary>这一回合放不了时另写的那一行，填为什么。</summary>
    public const string UnusableKey = "ui.skill_info.unusable";

    /// <summary>看式子那个键写成什么，小提示里填它：照绑定表里键鼠上绑的那一个键。</summary>
    private static string FormulaKeyLabel =>
        InputHints.LabelOf(InputHints.KeyboardKeyOf(InputActions.SkillInfoFormula));

    private const double PercentScale = 100;

    private const int Decimals = 2;

    /// <summary>无视目标几成防御：算防御的那两种伤害各一句，依次填百分数与后面的伤害。</summary>
    public static IReadOnlyDictionary<DamageKind, string> DefenseIgnoredKeys { get; } = new Dictionary<DamageKind, string>
    {
        [DamageKind.Physical] = "ui.skill_info.defense_ignored.physical",
        [DamageKind.Magic] = "ui.skill_info.defense_ignored.magic",
    };

    /// <summary>伤害的每一种叫什么。</summary>
    public static IReadOnlyDictionary<DamageKind, string> KindKeys { get; } = new Dictionary<DamageKind, string>
    {
        [DamageKind.Physical] = "ui.skill_info.kind.physical",
        [DamageKind.Magic] = "ui.skill_info.kind.magic",
        [DamageKind.PhysicalPenetrating] = "ui.skill_info.kind.physical_penetrating",
        [DamageKind.MagicPenetrating] = "ui.skill_info.kind.magic_penetrating",
        [DamageKind.True] = "ui.skill_info.kind.true",
    };

    /// <summary>
    /// 放不了的每一种原因写成哪一句。只有不看对谁放的那几种（<see cref="Battle.RefusalFor(SkillDefinition)"/>）：
    /// 冷却中的填还要几回合，MP 不够的依次填要几点与还剩几点。
    /// </summary>
    public static IReadOnlyDictionary<SkillRefusal, string> UnusableKeys { get; } = new Dictionary<SkillRefusal, string>
    {
        [SkillRefusal.BattleOver] = "ui.skill_info.unusable.battle_over",
        [SkillRefusal.TurnActionUsed] = "ui.skill_info.unusable.turn_action_used",
        [SkillRefusal.OnCooldown] = "ui.skill_info.unusable.on_cooldown",
        [SkillRefusal.NotEnoughMp] = "ui.skill_info.unusable.not_enough_mp",
    };

    /// <summary>
    /// 这一框要在文本表里有的那几条，连同式子里四项属性的名字。技能的名字与描述、状态的名字与它做什么的那一句
    /// 跟着讨伐的内容核（<see cref="CombatContent.TextKeys"/>）。
    /// </summary>
    public static IReadOnlyList<string> TextKeys =>
    [
        DamageKey, DamageHitsKey, DamageFormulaKey, DamageHitsFormulaKey, TargetTermKey, DifferenceTermKey, TermJoinKey,
        FormulaHintKey, DamageExprKey, DamageExprHitsKey, CasterTermKey, DifferenceFormulaKey,
        HealKey, HealHpKey, HealMpKey, BarrierKey, BarrierExprKey,
        TargetStatusKey, SelfStatusKey, EffectJoinKey, CostNoneKey, CostMpKey, CooldownKey, RangeKey, RangeNoneKey,
        AreaEnemyKey, AreaSelfKey, AreaAllyKey, AreaArcKey, UnusableKey,
        .. DefenseIgnoredKeys.Values, .. KindKeys.Values, .. UnusableKeys.Values,
        .. Enum.GetValues<AttributeKind>().Select(CharacterAttributes.NameKeyOf),
    ];

    /// <summary>这个技能的说明框里写什么。</summary>
    /// <param name="skill">哪个技能。</param>
    /// <param name="caster">施放者此刻的属性：效果里的数照它算。</param>
    /// <param name="config">战斗配置：给自己挂「格挡」的，受到的伤害降低几成写在它里面。</param>
    /// <param name="text">文本表。</param>
    public static SkillInfo For(SkillDefinition skill, CharacterAttributes caster, CombatConfig config, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(skill);
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(text);

        return new SkillInfo(
            Name: text[skill.NameKey],
            Effect: EffectOf(skill, caster, config, text, formula: false),
            EffectFormula: EffectOf(skill, caster, config, text, formula: true),
            Cost: skill.MpCost == 0 ? text[CostNoneKey] : Format(text, CostMpKey, skill.MpCost),
            Cooldown: Format(text, CooldownKey, skill.Cooldown),
            Range: skill.Target == SkillTarget.Self ? text[RangeNoneKey] : Format(text, RangeKey, skill.Range),
            Area: text[AreaKeyOf(skill)],
            Description: text[skill.DescriptionKey],
            FormulaHint: Format(text, FormulaHintKey, FormulaKeyLabel));
    }

    /// <summary>
    /// 轮到的那个人这时候放不了这个技能时，说明框里另写的那一行：为什么。放得了是 <c>null</c>。
    /// 判的是技能栏上那一格可不可用的那一道（<see cref="Battle.RefusalFor(SkillDefinition)"/>），所以放不了的才有这一行。
    /// </summary>
    /// <param name="battle">那一场。</param>
    /// <param name="skill">轮到的那个人会的一个技能。</param>
    /// <param name="text">文本表。</param>
    public static string? UnusableLine(Battle battle, SkillDefinition skill, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(battle);
        ArgumentNullException.ThrowIfNull(skill);
        ArgumentNullException.ThrowIfNull(text);
        if (battle.RefusalFor(skill) is not { } refusal)
        {
            return null;
        }

        var key = UnusableKeys.TryGetValue(refusal, out var found)
            ? found
            : throw new InvalidOperationException($"不看对谁放时放不了的原因多了一种「{refusal}」，这里没有给它一句");
        var user = battle.Current;
        var reason = refusal switch
        {
            SkillRefusal.OnCooldown => Format(text, key, user.CooldownLeft(skill)),
            SkillRefusal.NotEnoughMp => Format(text, key, skill.MpCost, user.Mp),
            _ => text[key],
        };
        return Format(text, UnusableKey, reason);
    }

    /// <summary>效果那一段：伤害、治疗、屏障、给对方挂的、给自己挂的，几段用分号连。</summary>
    private static string EffectOf(
        SkillDefinition skill, CharacterAttributes caster, CombatConfig config, TextCatalog text, bool formula)
    {
        List<string> parts = [];
        if (skill.Damage is { } damage)
        {
            parts.Add(formula ? DamageFormulaOf(damage, caster, text) : DamageOf(damage, caster, text));
        }

        if (skill.Heal is { } heal)
        {
            parts.Add(HealOf(heal, text));
        }

        if (skill.Barrier is { } barrier)
        {
            parts.Add(BarrierOf(barrier, caster, text, formula));
        }

        if (skill.TargetStatus is { } applied)
        {
            parts.Add(Format(
                text,
                TargetStatusKey,
                applied.Layers,
                text[CombatStatusIds.NameKeyOf(applied.StatusId)],
                Format(text, CombatStatusIds.EffectKeyOf(applied.StatusId), Percent(applied.PerLayer)),
                applied.Turns));
        }

        if (skill.SelfStatusId is { } status)
        {
            parts.Add(Format(
                text,
                SelfStatusKey,
                text[CombatStatusIds.NameKeyOf(status)],
                Format(text, CombatStatusIds.EffectKeyOf(status), Percent(SelfStatusValue(status, config)))));
        }

        return string.Join(text[EffectJoinKey], parts);
    }

    /// <summary>伤害那一段：无视几成防御、打几下、每下多少，与伤害的种类。</summary>
    private static string DamageOf(SkillDamage damage, CharacterAttributes caster, TextCatalog text)
    {
        var kind = text[KindKeys[damage.Kind]];
        // 施放者自己的那几项此刻就算得出来，与常数算成一个数。取施放者的那一项不看目标，所以目标那一格也给施放者。
        var known = damage.Base + damage.Terms.Where(t => t.Of == AttributeOf.Caster).Sum(t => t.ValueFor(caster, caster));
        List<string> open = [.. damage.Terms.Where(t => t.Of != AttributeOf.Caster).Select(t => TermOf(t, caster, text))];

        string clause;
        if (open.Count == 0)
        {
            var amount = CombatRounding.Floor(known);
            clause = damage.Hits == 1
                ? Format(text, DamageKey, amount, kind)
                : Format(text, DamageHitsKey, damage.Hits, amount, kind);
        }
        else
        {
            // 常数要等目标那几项加上才取整，所以这里照写小数；常数是 0 的不写。
            var formula = string.Join(text[TermJoinKey], known == 0 ? open : [Number(known), .. open]);
            clause = damage.Hits == 1
                ? Format(text, DamageFormulaKey, formula, kind)
                : Format(text, DamageHitsFormulaKey, damage.Hits, formula, kind);
        }

        // 只有算防御的那两种伤害写得了无视防御，载入时核过（SkillDamage）。
        return damage.DefenseIgnored > 0
            ? Format(text, DefenseIgnoredKeys[damage.Kind], Percent(damage.DefenseIgnored), clause)
            : clause;
    }

    /// <summary>
    /// 伤害那一段的式子写法（按住 Shift 看的）：常数加上每一项属性乘百分之几，属性写名字、不代入数；
    /// 算得完的再写一句现在是几点，与不按 Shift 时写的数同一个。
    /// </summary>
    private static string DamageFormulaOf(SkillDamage damage, CharacterAttributes caster, TextCatalog text)
    {
        if (damage.Terms.Count == 0)
        {
            // 只有常数，没有式子可看。
            return DamageOf(damage, caster, text);
        }

        var kind = text[KindKeys[damage.Kind]];
        List<string> items = [];
        if (damage.Base != 0)
        {
            items.Add(Number(damage.Base));
        }

        items.AddRange(damage.Terms.Select(term => SymbolicTermOf(term, text)));
        var expression = string.Join(text[TermJoinKey], items);

        var known = damage.Base + damage.Terms.Where(t => t.Of == AttributeOf.Caster).Sum(t => t.ValueFor(caster, caster));
        var closed = damage.Terms.All(t => t.Of == AttributeOf.Caster);
        string clause;
        if (closed)
        {
            var amount = CombatRounding.Floor(known);
            clause = damage.Hits == 1
                ? Format(text, DamageExprKey, expression, kind, amount)
                : Format(text, DamageExprHitsKey, damage.Hits, expression, kind, amount);
        }
        else
        {
            clause = damage.Hits == 1
                ? Format(text, DamageFormulaKey, expression, kind)
                : Format(text, DamageHitsFormulaKey, damage.Hits, expression, kind);
        }

        return damage.DefenseIgnored > 0
            ? Format(text, DefenseIgnoredKeys[damage.Kind], Percent(damage.DefenseIgnored), clause)
            : clause;
    }

    /// <summary>治疗那一段：回目标 HP 上限与 MP 上限的几成，是 0 的那一样不写。没有式子可看，按不按 Shift 都是这一句。</summary>
    private static string HealOf(SkillHeal heal, TextCatalog text) => (heal.HpRatio, heal.MpRatio) switch
    {
        ( > 0, > 0) => Format(text, HealKey, Percent(heal.HpRatio), Percent(heal.MpRatio)),
        ( > 0, _) => Format(text, HealHpKey, Percent(heal.HpRatio)),
        _ => Format(text, HealMpKey, Percent(heal.MpRatio)),
    };

    /// <summary>
    /// 屏障那一段：能挡几点，照施放者此刻的属性算、不乘魔法攻击，与伤害那一段一样向下取整。按住 Shift 写式子，
    /// 属性写名字、再写一句现在是几点；只有常数的没有式子可看。
    /// </summary>
    private static string BarrierOf(SkillBarrier barrier, CharacterAttributes caster, TextCatalog text, bool formula)
    {
        var name = text[CombatStatusIds.NameKeyOf(CombatStatusIds.Barrier)];
        var amount = CombatRounding.Floor(barrier.Amount(caster));
        if (!formula || barrier.Terms.Count == 0)
        {
            return Format(text, BarrierKey, name, amount);
        }

        List<string> items = barrier.Base != 0 ? [Number(barrier.Base)] : [];
        items.AddRange(barrier.Terms.Select(term => SymbolicTermOf(term, text)));
        return Format(text, BarrierExprKey, name, string.Join(text[TermJoinKey], items), amount);
    }

    /// <summary>式子里的一项，属性写名字、不代入数：「力量 × 800%」「目标的力量 × 50%」「(敏捷 - 目标的敏捷) × 300%」。</summary>
    private static string SymbolicTermOf(DamageTerm term, TextCatalog text)
    {
        var attribute = text[CharacterAttributes.NameKeyOf(term.Attribute)];
        return term.Of switch
        {
            AttributeOf.Caster => Format(text, CasterTermKey, attribute, Percent(term.Coefficient)),
            AttributeOf.Target => Format(text, TargetTermKey, attribute, Percent(term.Coefficient)),
            AttributeOf.CasterMinusTarget => Format(text, DifferenceFormulaKey, attribute, Percent(term.Coefficient)),
            _ => throw new ArgumentOutOfRangeException(nameof(term), term.Of, "式子里没有这一种属性来源"),
        };
    }

    /// <summary>式子里看目标的那一项照写：目标的属性写名字，施放者减目标的，施放者那一项填此刻的数。</summary>
    private static string TermOf(DamageTerm term, CharacterAttributes caster, TextCatalog text)
    {
        var attribute = text[CharacterAttributes.NameKeyOf(term.Attribute)];
        return term.Of switch
        {
            AttributeOf.Target => Format(text, TargetTermKey, attribute, Percent(term.Coefficient)),
            AttributeOf.CasterMinusTarget => Format(
                text, DifferenceTermKey, caster.Of(term.Attribute), attribute, Percent(term.Coefficient)),
            _ => throw new ArgumentOutOfRangeException(nameof(term), term.Of, "施放者自己的那一项已经算进常数里了"),
        };
    }

    /// <summary>给自己挂的状态在说明里填的那个数：「格挡」是受到的伤害降低几成，写在战斗配置里。</summary>
    private static double SelfStatusValue(string statusId, CombatConfig config) => statusId switch
    {
        CombatStatusIds.Block => config.Damage.BlockReduction,
        _ => throw new ArgumentOutOfRangeException(
            nameof(statusId), statusId, "给自己挂的状态讨伐只认得「格挡」，载入时核过；多认一个要在这里写它填哪个数"),
    };

    /// <summary>范围那一行用哪一句：看形状与对谁放。</summary>
    private static string AreaKeyOf(SkillDefinition skill) => (skill.Area, skill.Target) switch
    {
        (SkillArea.Single, SkillTarget.Enemy) => AreaEnemyKey,
        (SkillArea.Single, SkillTarget.Self) => AreaSelfKey,
        (SkillArea.Single, SkillTarget.Ally) => AreaAllyKey,
        (SkillArea.Arc, SkillTarget.Enemy) => AreaArcKey,
        _ => throw new ArgumentOutOfRangeException(
            nameof(skill), $"技能 {skill.Id} 的范围是 {skill.Area}、对 {skill.Target} 放，说明里没有给它一句"),
    };

    /// <summary>比例写成百分数，最多两位小数：0.5 写 50，0.075 写 7.5。</summary>
    private static string Percent(double ratio) => Number(ratio * PercentScale);

    /// <summary>一个数最多写两位小数，末尾的 0 不写。</summary>
    private static string Number(double value) =>
        Math.Round(value, Decimals, MidpointRounding.AwayFromZero).ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>按文本表里那一条的写法填值。那一条的占位写错了是内容的错，报出是哪一条。</summary>
    private static string Format(TextCatalog text, string key, params object[] values)
    {
        var template = text[key];
        try
        {
            return string.Format(CultureInfo.InvariantCulture, template, values);
        }
        catch (FormatException e)
        {
            throw new InvalidDataException(
                $"文本表里「{key}」那一条的占位写错了（「{template}」，要填 {values.Length} 个）：{e.Message}", e);
        }
    }
}
