using System.Globalization;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Combat;

/// <summary>角色信息面板上的一个技能：认得的写它的名字、画它的图标；没见过的写「未知」、画未知那一张。</summary>
/// <param name="SkillId">认得的那个技能的标识；没见过是 <c>null</c>。</param>
/// <param name="Name">名字；没见过的是「未知」那一句。</param>
public sealed record InfoSkill(string? SkillId, string Name);

/// <summary>角色信息面板上写的那几样，每一样都是填好的字。</summary>
/// <param name="Title">小头像右边那一行：名字与几级。</param>
/// <param name="Vitals">HP 与 MP 那一行：还剩多少、上限多少。</param>
/// <param name="Skills">他会的技能，照技能栏的先后。</param>
/// <param name="Statuses">身上挂着的状态，一样一行；一样都没挂是写着没有状态的那一行。</param>
/// <param name="Attributes">四项属性那一行。</param>
/// <param name="Panel">面板上的数，一行一两项。</param>
public sealed record CharacterInfo(
    string Title,
    string Vitals,
    IReadOnlyList<InfoSkill> Skills,
    IReadOnlyList<string> Statuses,
    string Attributes,
    IReadOnlyList<string> Panel)
{
    /// <summary>下面那一块能滚的字，一段一组、照这个先后：状态；四项属性；面板上的数。段与段之间空一整行。</summary>
    /// <remarks>状态放在最前面：右键别人多半是来看他身上挂着什么的，技能栏上方那一行只放轮到的人自己的。</remarks>
    public IReadOnlyList<IReadOnlyList<string>> Paragraphs => [Statuses, [Attributes], Panel];
}

/// <summary>
/// 讨伐时右键一个人，他的角色信息面板上写什么：名字与几级、HP 与 MP、会的技能、身上的状态、四项属性与面板上的数
/// （工作区根 desc/战斗规则.md 的「右键看说明」，面板上有哪几项照 desc/角色面板.md 的「面板上的每一项」）。
/// </summary>
/// <remarks>
/// 自己人的技能全写。敌人的主动技能要见他放过才写出来，没见过的写「未知」（<see cref="SkillSightings"/>）；被动技能直接写，
/// 等被动技能落地时加。面板上的数是此刻的最终数值，状态给的已经算进去（<see cref="Combatant.PanelNow"/>）。
/// 只写代码里已经有的那几项：暴击避免、抗性、视野、借机攻击几率等等，跟着各自那一样落地时加。
///
/// 状态一样一行：按层数记的写几层、还剩几回合与这几层一共做什么；到自己下一回合为止的那一种写它做什么；
/// 「屏障」写还能挡几点（工作区根 desc/状态.md：还能挡多少看角色信息面板）。
/// 字全在文本表里，这里只挑哪一句、填哪几个数。
/// </remarks>
public static class CharacterInfoBox
{
    /// <summary>小头像右边那一行，依次填名字与几级。</summary>
    public const string TitleKey = "ui.character_info.title";

    /// <summary>HP 与 MP 那一行，依次填 HP 还剩多少、上限，MP 还剩多少、上限。</summary>
    public const string VitalsKey = "ui.character_info.vitals";

    /// <summary>一项数：依次填它叫什么、它的数。</summary>
    public const string StatKey = "ui.character_info.stat";

    /// <summary>同一行里两项数之间用什么隔开。</summary>
    public const string StatJoinKey = "ui.character_info.stat_join";

    /// <summary>百分数，填数。</summary>
    public const string PercentKey = "ui.character_info.percent";

    /// <summary>防御那一项的数：依次填防御与换算出的减免百分数。</summary>
    public const string DefenseKey = "ui.character_info.defense";

    /// <summary>按层数记的状态那一行：依次填名字、几层、还剩几回合与这几层一共做什么。</summary>
    public const string StackedKey = "ui.character_info.status_stacked";

    /// <summary>到自己下一回合为止的那一种状态那一行：依次填名字与它做什么。</summary>
    public const string HeldKey = "ui.character_info.status_held";

    /// <summary>一样状态都没挂时写的那一行。</summary>
    public const string NoStatusKey = "ui.character_info.no_status";

    /// <summary>挂着「屏障」时那一行：依次填它的名字与还能挡几点。</summary>
    public const string BarrierKey = "ui.character_info.status_barrier";

    /// <summary>没见过的技能写的名字。</summary>
    public const string UnknownSkillKey = "ui.character_info.unknown_skill";

    private const double PercentScale = 100;

    private const int Decimals = 2;

    /// <summary>面板上每一项叫什么，照 desc/角色面板.md「面板上的每一项」那一列的名字。</summary>
    public static IReadOnlyDictionary<PanelItem, string> ItemKeys { get; } = new Dictionary<PanelItem, string>
    {
        [PanelItem.HpRegen] = "ui.character_info.hp_regen",
        [PanelItem.MpRegen] = "ui.character_info.mp_regen",
        [PanelItem.PhysicalAttack] = "ui.character_info.physical_attack",
        [PanelItem.MagicAttack] = "ui.character_info.magic_attack",
        [PanelItem.PhysicalDefense] = "ui.character_info.physical_defense",
        [PanelItem.MagicDefense] = "ui.character_info.magic_defense",
        [PanelItem.HitRate] = "ui.character_info.hit_rate",
        [PanelItem.DodgeRate] = "ui.character_info.dodge_rate",
        [PanelItem.PhysicalCritChance] = "ui.character_info.physical_crit_chance",
        [PanelItem.MagicCritChance] = "ui.character_info.magic_crit_chance",
        [PanelItem.PhysicalCritMultiplier] = "ui.character_info.physical_crit_multiplier",
        [PanelItem.MagicCritMultiplier] = "ui.character_info.magic_crit_multiplier",
        [PanelItem.ToughnessMax] = "ui.character_info.toughness_max",
        [PanelItem.ActionPoints] = "ui.character_info.action_points",
        [PanelItem.CombatWisdom] = "ui.character_info.combat_wisdom",
    };

    /// <summary>
    /// 这一框要在文本表里有的那几条，连同四项属性、战斗智慧每一档的名字，与按层数记的状态一共做什么那一句。
    /// 角色、技能与状态的名字跟着讨伐的内容核（<see cref="CombatContent.TextKeys"/>）。
    /// </summary>
    public static IReadOnlyList<string> TextKeys =>
    [
        TitleKey, VitalsKey, StatKey, StatJoinKey, PercentKey, DefenseKey, StackedKey, HeldKey, NoStatusKey, BarrierKey, UnknownSkillKey,
        .. ItemKeys.Values,
        .. Enum.GetValues<AttributeKind>().Select(CharacterAttributes.NameKeyOf),
        .. Enum.GetValues<CombatWisdom>().Select(WisdomKeyOf),
        .. CombatStatusIds.Stacking.Order(StringComparer.Ordinal).Select(CombatStatusIds.TotalKeyOf),
    ];

    /// <summary>战斗智慧这一档的名字在文本表里的键。</summary>
    public static string WisdomKeyOf(CombatWisdom wisdom) => Enum.IsDefined(wisdom)
        ? $"combat_wisdom.{wisdom.ToString().ToLowerInvariant()}.name"
        : throw new ArgumentOutOfRangeException(nameof(wisdom), wisdom, "没有这一档战斗智慧");

    /// <summary>这个人的角色信息面板上写什么。</summary>
    /// <param name="who">右键的那个人。</param>
    /// <param name="config">战斗配置：叠层的折算比例、防御减免里的 K 与「格挡」降低几成在它里面。</param>
    /// <param name="text">文本表。</param>
    /// <param name="seen">见过哪一种敌人放过哪个技能：敌人的主动技能照它写不写出来。</param>
    public static CharacterInfo For(Combatant who, CombatConfig config, TextCatalog text, SkillSightings seen)
    {
        ArgumentNullException.ThrowIfNull(who);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(seen);

        var panel = who.PanelNow(config.Statuses.StackRatio);
        return new CharacterInfo(
            Title: Format(text, TitleKey, text[who.Character.DisplayNameKey], who.Level),
            Vitals: Format(text, VitalsKey, who.Hp, panel.HpMax, who.Mp, panel.MpMax),
            Skills: [.. who.Skills.Select(skill => Knows(who, skill, seen)
                ? new InfoSkill(skill.Id, text[skill.NameKey])
                : new InfoSkill(null, text[UnknownSkillKey]))],
            Statuses: StatusLines(who, config, text),
            Attributes: AttributesLine(who.Attributes, text),
            Panel: PanelLines(panel, who.FullActionPoints, who.Character.CombatWisdom, config, text));
    }

    /// <summary>四项属性那一行：每一项写名字与点数。</summary>
    public static string AttributesLine(CharacterAttributes attributes, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        ArgumentNullException.ThrowIfNull(text);
        return string.Join(
            text[StatJoinKey],
            Enum.GetValues<AttributeKind>().Select(kind => Format(text, StatKey, text[CharacterAttributes.NameKeyOf(kind)], attributes.Of(kind))));
    }

    /// <summary>
    /// 面板上的数那几行，一行一两项，最后一行战斗智慧（工作区根 desc/角色面板.md 的「面板上的每一项」）。讨伐时的角色信息面板与
    /// 游戏菜单的属性子页写的是同一份：防御后面写换算出的减免，百分数最多两位小数。
    /// </summary>
    /// <param name="panel">这一份面板：讨伐时是此刻的（状态改过的算进去），属性子页是照现在的属性算的。</param>
    /// <param name="actionPoints">每回合回满到多少行动力。</param>
    /// <param name="wisdom">战斗智慧那一档。</param>
    /// <param name="config">战斗配置：防御减免里的 K 在它里面。</param>
    /// <param name="text">文本表。</param>
    public static IReadOnlyList<string> PanelLines(
        CombatPanel panel, int actionPoints, CombatWisdom wisdom, CombatConfig config, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(panel);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(text);
        string Stat(PanelItem item, string value) => Format(text, StatKey, text[ItemKeys[item]], value);
        string Pair(string left, string right) => left + text[StatJoinKey] + right;
        string Whole(int value) => value.ToString(CultureInfo.InvariantCulture);
        string Percent(double ratio) => Format(text, PercentKey, Number(ratio * PercentScale));
        string Defense(int value) =>
            Format(text, DefenseKey, value, Number(StrikeOdds.ReductionAt(value, config.Damage) * PercentScale));

        return
        [
            Pair(Stat(PanelItem.HpRegen, Whole(panel.HpRegen)), Stat(PanelItem.MpRegen, Whole(panel.MpRegen))),
            Pair(Stat(PanelItem.PhysicalAttack, Percent(panel.PhysicalAttack)), Stat(PanelItem.MagicAttack, Percent(panel.MagicAttack))),
            Stat(PanelItem.PhysicalDefense, Defense(panel.PhysicalDefense)),
            Stat(PanelItem.MagicDefense, Defense(panel.MagicDefense)),
            Pair(Stat(PanelItem.HitRate, Percent(panel.HitRate)), Stat(PanelItem.DodgeRate, Percent(panel.DodgeRate))),
            Pair(
                Stat(PanelItem.PhysicalCritChance, Percent(panel.PhysicalCritChance)),
                Stat(PanelItem.MagicCritChance, Percent(panel.MagicCritChance))),
            Pair(
                Stat(PanelItem.PhysicalCritMultiplier, Percent(panel.PhysicalCritMultiplier)),
                Stat(PanelItem.MagicCritMultiplier, Percent(panel.MagicCritMultiplier))),
            Pair(Stat(PanelItem.ToughnessMax, Whole(panel.ToughnessMax)), Stat(PanelItem.ActionPoints, Whole(actionPoints))),
            Stat(PanelItem.CombatWisdom, text[WisdomKeyOf(wisdom)]),
        ];
    }

    /// <summary>认不认得他这个技能：自己人的都认得，敌人的要见他放过。</summary>
    public static bool Knows(Combatant who, SkillDefinition skill, SkillSightings seen)
    {
        ArgumentNullException.ThrowIfNull(who);
        ArgumentNullException.ThrowIfNull(skill);
        ArgumentNullException.ThrowIfNull(seen);
        return who.Side == CombatSide.Ally || seen.HasSeen(who.Character.Id, skill.Id);
    }

    /// <summary>
    /// 身上挂着的全部状态一样一行，照 <see cref="CombatStatusIds.InDisplayOrder"/> 排，与技能栏上方那一行同一个先后，那一行只画得下前几个，
    /// 这里一个不省。挂着「屏障」的那一行写还能挡几点，它是正面的，照挂上的先后排进去。
    /// </summary>
    private static IReadOnlyList<string> StatusLines(Combatant who, CombatConfig config, TextCatalog text)
    {
        List<string> lines = [.. CombatStatusIds.InDisplayOrder(who.AppliedInOrder).Select(id => StatusLine(who, id, config, text))];
        return lines.Count > 0 ? lines : [text[NoStatusKey]];
    }

    /// <summary>一样状态那一行：按层数记的写几层、剩几回合与一共做什么，屏障写还能挡几点，受到指挥照写它做什么，别的写它做什么、填上它的数。</summary>
    private static string StatusLine(Combatant who, string id, CombatConfig config, TextCatalog text)
    {
        var name = text[CombatStatusIds.NameKeyOf(id)];
        if (id == CombatStatusIds.Barrier)
        {
            return Format(text, BarrierKey, name, who.Barrier);
        }

        // 它那一句不填数（文本表里「受到指挥」那一句）。
        if (id == CombatStatusIds.Commanded)
        {
            return Format(text, HeldKey, name, text[CombatStatusIds.EffectKeyOf(id)]);
        }

        // 那一句第二格是麻痹被电到的几成，别的状态那一句只用第一格。
        return who.StackOf(id) is { } stack
            ? Format(
                text, StackedKey, name, stack.Layers, stack.TurnsLeft,
                Format(
                    text,
                    CombatStatusIds.TotalKeyOf(id),
                    Number(CombatStatusIds.TotalShown(id, stack, config.Statuses.StackRatio)),
                    Number(config.Statuses.ParalysisChance * PercentScale)))
            : Format(text, HeldKey, name, Format(text, CombatStatusIds.EffectKeyOf(id), Number(HeldValue(id, config) * PercentScale)));
    }

    /// <summary>不按层数记的状态做什么那一句填的数：「格挡」是受到的伤害降低几成，写在战斗配置里。</summary>
    private static double HeldValue(string statusId, CombatConfig config) => statusId switch
    {
        CombatStatusIds.Block => config.Damage.BlockReduction,
        _ => throw new ArgumentOutOfRangeException(
            nameof(statusId), statusId, "不按层数记的状态讨伐只认得「格挡」；多认一个要在这里写它填哪个数"),
    };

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

/// <summary>角色信息面板上写的那几项面板上的数，照 desc/角色面板.md「面板上的每一项」的先后。</summary>
public enum PanelItem
{
    HpRegen,
    MpRegen,
    PhysicalAttack,
    MagicAttack,
    PhysicalDefense,
    MagicDefense,
    ToughnessMax,
    HitRate,
    DodgeRate,
    PhysicalCritChance,
    MagicCritChance,
    PhysicalCritMultiplier,
    MagicCritMultiplier,
    ActionPoints,
    CombatWisdom,
}
