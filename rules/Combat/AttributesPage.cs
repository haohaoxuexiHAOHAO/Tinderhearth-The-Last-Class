using System.Globalization;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.Rules.Combat;

/// <summary>
/// 游戏菜单角色面板的属性子页写什么：这个人几级，经验条露出几成与鼠标指着它弹的那一句，还没分的属性点与战斗天赋点，
/// 四项属性（加了还没确认的写在后面），面板上的数；加点那一问与加完那一句。
/// </summary>
/// <remarks>
/// 要显示哪几样在设计仓 design/界面系统.md 的「角色面板」那一节的「属性」：面板上写最终数值，防御后面写换算出的减免，暴击物理魔法各一格，
/// 另加战斗智慧。那几行与讨伐时右键看的角色信息面板是同一份（<see cref="CharacterInfoBox.PanelLines"/>），这一页多一行 HP 与 MP 上限。
/// 加了还没确认的点，面板上那几项已经照加了之后的数写，加之前看得到这一点换来什么。
///
/// 加点只在基地里做，关卡里这一页只看（同一节的最后一条与工作区根 desc/经营规则.md 的「关卡里能做什么」）：<see cref="CanAllocateIn"/>。
/// 分进去的点只能拿洗属性的物品退（设计仓 decisions/ADR-0029-加点之后只能靠稀有物品重置.md），所以确认之前问一句，那一句写明这一条。
/// 字全在文本表里，这里只挑哪一句、填哪几个数。
/// </remarks>
public static class AttributesPage
{
    /// <summary>头一行：依次填名字与几级。</summary>
    public const string TitleKey = "ui.attributes.title";

    /// <summary>经验条上弹的那一句：依次填这一级攒了多少与升到下一级要多少。</summary>
    public const string ExperienceKey = "ui.attributes.experience";

    /// <summary>经验条上弹的那一句，已经是最高一级。</summary>
    public const string ExperienceTopKey = "ui.attributes.experience_top";

    /// <summary>点数那一行：依次填还没分的属性点与战斗天赋点。</summary>
    public const string PointsKey = "ui.attributes.points";

    /// <summary>一项属性：依次填名字与点数。</summary>
    public const string AttributeKey = "ui.attributes.attribute";

    /// <summary>一项属性，加了还没确认：依次填名字、点数与加了几点。</summary>
    public const string PendingKey = "ui.attributes.pending";

    /// <summary>面板上的数头一行：依次填 HP 上限与 MP 上限。</summary>
    public const string VitalsMaxKey = "ui.attributes.vitals_max";

    /// <summary>每一项属性后面那个加一点的按钮。</summary>
    public const string AddKey = "ui.attributes.add";

    /// <summary>加的都不要了那个按钮。</summary>
    public const string ResetKey = "ui.attributes.reset";

    /// <summary>确认加点那个按钮。</summary>
    public const string ConfirmKey = "ui.attributes.confirm";

    /// <summary>换到上一个人。</summary>
    public const string PreviousKey = "ui.attributes.previous";

    /// <summary>换到下一个人。</summary>
    public const string NextKey = "ui.attributes.next";

    /// <summary>确认之前那一问：依次填名字与加了哪几项各几点（<see cref="PartsOf"/>）。</summary>
    public const string AskKey = "ui.attributes.ask";

    /// <summary>那一问上加的那个按钮。</summary>
    public const string AskYesKey = "ui.attributes.ask_yes";

    /// <summary>那一问上不加的那个按钮。</summary>
    public const string AskNoKey = "ui.attributes.ask_no";

    /// <summary>加了哪几项里的一项：依次填名字与几点。</summary>
    public const string PartKey = "ui.attributes.part";

    /// <summary>几项之间用什么连。</summary>
    public const string PartJoinKey = "ui.attributes.part_join";

    /// <summary>加完那一下屏上那一句：依次填名字与加了哪几项各几点。</summary>
    public const string AllocatedKey = "ui.attributes.allocated";

    /// <summary>这一页要在文本表里有的那几条，连同四项属性的名字与面板上那几行要的（<see cref="CharacterInfoBox.TextKeys"/>）。</summary>
    public static IReadOnlyList<string> TextKeys =>
    [
        TitleKey, ExperienceKey, ExperienceTopKey, PointsKey, AttributeKey, PendingKey, VitalsMaxKey, AddKey, ResetKey, ConfirmKey,
        PreviousKey, NextKey, AskKey, AskYesKey, AskNoKey, PartKey, PartJoinKey, AllocatedKey,
        .. CharacterInfoBox.TextKeys,
    ];

    /// <summary>在这个场合加不加得了点：只在基地里加，关卡里只看。</summary>
    public static bool CanAllocateIn(UIContext context) => context == UIContext.Base;

    /// <summary>头一行：名字与几级。</summary>
    public static string TitleLine(CharacterDefinition who, CharacterGrowth growth, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(who);
        ArgumentNullException.ThrowIfNull(growth);
        ArgumentNullException.ThrowIfNull(text);
        return Format(text, TitleKey, text[who.DisplayNameKey], growth.Level);
    }

    /// <summary>经验条露出几成：这一级攒了多少占升到下一级要多少的几成；已经是最高一级的是满的。</summary>
    /// <remarks>升一级要的经验载入时核过大于 0（<see cref="GrowthConfig"/>），攒够了当场升级，所以没到最高一级时不满一整条。</remarks>
    public static double ExperienceRatio(CharacterGrowth growth, GrowthConfig config)
    {
        ArgumentNullException.ThrowIfNull(growth);
        ArgumentNullException.ThrowIfNull(config);
        return config.ExperienceToNextFrom(growth.Level) is { } needed ? (double)growth.Experience / needed : 1.0;
    }

    /// <summary>鼠标指着经验条停一会儿弹的那一句：这一级攒了多少、升到下一级要多少；已经是最高一级的写到顶了。</summary>
    public static string ExperienceTip(CharacterGrowth growth, GrowthConfig config, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(growth);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(text);
        return config.ExperienceToNextFrom(growth.Level) is { } needed
            ? Format(text, ExperienceKey, growth.Experience, needed)
            : text[ExperienceTopKey];
    }

    /// <summary>点数那一行：还没分的属性点与战斗天赋点。</summary>
    public static string PointsLine(CharacterGrowth growth, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(growth);
        ArgumentNullException.ThrowIfNull(text);
        return Format(text, PointsKey, growth.UnspentAttributePoints, growth.UnspentCombatTalentPoints);
    }

    /// <summary>一项属性：名字与现在的点数；这一项加了还没确认的，后面写加了几点。</summary>
    /// <param name="kind">哪一项。</param>
    /// <param name="now">现在的四项属性，不含还没确认的（<see cref="CharacterGrowth.AttributesOn"/>）。</param>
    /// <param name="draft">还没确认的那几点。</param>
    /// <param name="text">文本表。</param>
    public static string AttributeLine(AttributeKind kind, CharacterAttributes now, AllocationDraft draft, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(now);
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(text);
        var name = text[CharacterAttributes.NameKeyOf(kind)];
        return draft.Of(kind) > 0
            ? Format(text, PendingKey, name, now.Of(kind), draft.Of(kind))
            : Format(text, AttributeKey, name, now.Of(kind));
    }

    /// <summary>照加了还没确认的那几点算出来的四项属性：面板上那几项照它写。</summary>
    public static CharacterAttributes Preview(CharacterAttributes now, AllocationDraft draft)
    {
        ArgumentNullException.ThrowIfNull(now);
        ArgumentNullException.ThrowIfNull(draft);
        return draft.Parts.Aggregate(now, (sum, part) => sum.With(part.Kind, sum.Of(part.Kind) + part.Points));
    }

    /// <summary>面板上的数：头一行 HP 与 MP 上限，下面与角色信息面板同一份，照 <paramref name="attributes"/> 算。</summary>
    /// <param name="who">这个人：行动力与战斗智慧照他的角色定义。</param>
    /// <param name="attributes">照哪一份属性算：现在的，或者加了还没确认的（<see cref="Preview"/>）。</param>
    /// <param name="combat">讨伐要读的配置：属性怎么换算成面板。</param>
    /// <param name="text">文本表。</param>
    public static IReadOnlyList<string> PanelLines(CharacterDefinition who, CharacterAttributes attributes, CombatContent combat, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(who);
        ArgumentNullException.ThrowIfNull(combat);
        ArgumentNullException.ThrowIfNull(text);
        var panel = combat.PanelOf(attributes);
        return
        [
            Format(text, VitalsMaxKey, panel.HpMax, panel.MpMax),
            .. CharacterInfoBox.PanelLines(panel, who.ActionPoints, who.CombatWisdom, combat.Config, text),
        ];
    }

    /// <summary>加了哪几项各几点，照四项属性的先后连成一串。</summary>
    public static string PartsOf(AllocationDraft draft, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(text);
        return string.Join(
            text[PartJoinKey],
            draft.Parts.Select(part => Format(text, PartKey, text[CharacterAttributes.NameKeyOf(part.Kind)], part.Points)));
    }

    /// <summary>确认之前那一问：给谁加哪几项各几点，加了之后只能用洗属性的物品退。</summary>
    public static string AskLine(CharacterDefinition who, AllocationDraft draft, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(who);
        return Format(text, AskKey, text[who.DisplayNameKey], PartsOf(draft, text));
    }

    /// <summary>加完那一句：谁加了哪几项各几点。</summary>
    public static string AllocatedLine(CharacterDefinition who, AllocationDraft draft, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(who);
        return Format(text, AllocatedKey, text[who.DisplayNameKey], PartsOf(draft, text));
    }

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
