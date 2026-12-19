using System.Globalization;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.Rules.Combat;

/// <summary>准备页写什么：页顶那一行、每一个人那一格、挑兵器那个小窗、最下面几点回来与出不了发的原因。</summary>
/// <remarks>
/// 这一页答「带谁去，付得起吗，几点回来」（设计仓 design/界面系统.md 的「准备页」一节）：每人写还有几点精力、
/// 这一趟要花几点，够的写用的兵器，不够的写差多少；出不了发的原因写在出发按钮上面，不藏进悬停提示。
/// 挑兵器就是挑那种兵器的攻击技能，所以挑法照旧按兵器攻击技能判，界面上写的是兵器的名字（剑、斧、矛这一类），
/// 技能的名字留给讨伐里右键技能看的说明（<see cref="SkillDefinition.WeaponNameKeyOf"/>）。
/// 挑法与出得去那一道判在 <see cref="ExpeditionPrep"/>。字全在文本表里，这里只挑哪一句、填哪几个数。
/// </remarks>
public static class ExpeditionPrepPage
{
    /// <summary>页顶：依次填难度的名字、目标。</summary>
    public const string CommissionKey = "ui.prep.commission";

    /// <summary>页顶右边：带几人，依次填最少、最多与现在几人。</summary>
    public const string PartyKey = "ui.prep.party";

    /// <summary>最少与最多一样时的带几人，依次填那个人数与现在几人。</summary>
    public const string PartyExactKey = "ui.prep.party_exact";

    /// <summary>主角那一格的名字，填主角的名字。</summary>
    public const string ProtagonistKey = "ui.prep.protagonist";

    /// <summary>每一格的精力，依次填还有几点与这一趟要花几点。</summary>
    public const string EnergyKey = "ui.prep.energy";

    /// <summary>学生精力不够那一格，填差几点。</summary>
    public const string StudentShortKey = "ui.prep.student_short";

    /// <summary>主角精力不够那一格，填差几点。</summary>
    public const string ProtagonistShortKey = "ui.prep.protagonist_short";

    /// <summary>精力够的那一格用的兵器，填兵器的名字。</summary>
    public const string BasicAttackKey = "ui.prep.basic_attack";

    /// <summary>挑兵器那个小窗上面那一句，填给谁挑（他的名字）。</summary>
    public const string BasicAttackPickKey = "ui.prep.basic_attack_pick";

    /// <summary>挑兵器那个小窗里不换的那个按钮。</summary>
    public const string BasicAttackKeepKey = "ui.prep.basic_attack_keep";

    /// <summary>最下面那一行，依次填用掉几小时与几点回来。</summary>
    public const string BackAtKey = "ui.prep.back_at";

    /// <summary>出不了发那一行，填几个原因连起来的那一串。</summary>
    public const string RefusedKey = "ui.prep.refused";

    /// <summary>几个原因之间用什么连。</summary>
    public const string RefusalJoinKey = "ui.prep.refusal_join";

    /// <summary>主角精力不够，填差几点。</summary>
    public const string ProtagonistShortRefusalKey = "ui.prep.refusal.protagonist_short";

    /// <summary>一名学生都没带。</summary>
    public const string NoStudentKey = "ui.prep.refusal.no_student";

    /// <summary>人数不对，依次填最少、最多与现在几人。</summary>
    public const string PartySizeKey = "ui.prep.refusal.party_size";

    /// <summary>人数不对、最少与最多一样时，依次填那个人数与现在几人。</summary>
    public const string PartySizeExactKey = "ui.prep.refusal.party_size_exact";

    /// <summary>出发那个按钮。</summary>
    public const string DepartKey = "ui.prep.depart";

    /// <summary>取消那个按钮：回到委托板，就当没接。</summary>
    public const string BackKey = "ui.prep.back";

    /// <summary>这一页要在文本表里有的那几条。启动时核一次，测试也核一次。</summary>
    public static IReadOnlyList<string> TextKeys =>
    [
        CommissionKey, PartyKey, PartyExactKey, ProtagonistKey, EnergyKey, StudentShortKey, ProtagonistShortKey,
        BasicAttackKey, BasicAttackPickKey, BasicAttackKeepKey, BackAtKey,
        RefusedKey, RefusalJoinKey, ProtagonistShortRefusalKey, NoStudentKey, PartySizeKey, PartySizeExactKey, DepartKey, BackKey,
    ];

    /// <summary>页顶左边：接的是哪一条。</summary>
    public static string CommissionLine(ExpeditionPrep prep, CommissionContent content, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(prep);
        ArgumentNullException.ThrowIfNull(content);
        return Format(text, CommissionKey, text[content.DifficultyOf(prep.Template).NameKey], text[prep.Template.ObjectiveKey]);
    }

    /// <summary>页顶右边：这一条带几人、现在带了几人，主角算在内。</summary>
    public static string PartyLine(ExpeditionPrep prep, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(prep);
        var count = prep.Party.Count;
        return prep.Template.MinParty == prep.Template.MaxParty
            ? Format(text, PartyExactKey, prep.Template.MinParty, count)
            : Format(text, PartyKey, prep.Template.MinParty, prep.Template.MaxParty, count);
    }

    /// <summary>一格的名字：主角那一格写明是主角。</summary>
    public static string NameLine(PrepMember member, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(text);
        var name = text[member.Character.DisplayNameKey];
        return member.IsProtagonist ? Format(text, ProtagonistKey, name) : name;
    }

    /// <summary>一格的精力：还有几点，这一趟要花几点。</summary>
    public static string EnergyLine(PrepMember member, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(member);
        return Format(text, EnergyKey, member.EnergyLeft, member.EnergyNeeded);
    }

    /// <summary>精力不够那一格的第三行：差几点；够就是 <c>null</c>，那一行写用的兵器（<see cref="BasicAttackLine"/>）。</summary>
    public static string? ShortLine(PrepMember member, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(member);
        return member.CanAfford
            ? null
            : Format(text, member.IsProtagonist ? ProtagonistShortKey : StudentShortKey, member.Short);
    }

    /// <summary>
    /// 精力够的那一格的第三行：这一趟用的兵器，点它换。不够的是 <c>null</c>：这一趟去不了，那一行写差多少（<see cref="ShortLine"/>）。
    /// </summary>
    public static string? BasicAttackLine(ExpeditionPrep prep, PrepMember member, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(prep);
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(text);
        return member.CanAfford ? Format(text, BasicAttackKey, WeaponName(prep.BasicAttackOf(member), text)) : null;
    }

    /// <summary>挑兵器那个小窗上面那一句：给谁挑。</summary>
    public static string PickTitle(PrepMember member, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(text);
        return Format(text, BasicAttackPickKey, text[member.Character.DisplayNameKey]);
    }

    /// <summary>那个小窗里一种兵器一个按钮，各写什么：兵器的名字，照能挑的先后（<see cref="ExpeditionPrep.BasicAttacks"/>）。</summary>
    public static IReadOnlyList<string> PickOptions(ExpeditionPrep prep, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(prep);
        ArgumentNullException.ThrowIfNull(text);
        return [.. prep.BasicAttacks.Select(s => WeaponName(s, text))];
    }

    /// <summary>一个兵器攻击技能是哪一种兵器，写它的名字。载入时核过兵器攻击都写了兵器种类、文本表里有它的名字。</summary>
    private static string WeaponName(SkillDefinition attack, TextCatalog text) =>
        text[SkillDefinition.WeaponNameKeyOf(attack.WeaponKind ?? throw new InvalidOperationException(
            $"兵器攻击「{attack.Id}」没写兵器种类 —— 载入技能时应当已经拒了"))];

    /// <summary>最下面那一行：这一趟用掉几小时、几点回来。几点回来写到分钟，照钟面写（<see cref="ClockDisplay.Exact"/>）。</summary>
    public static string BackLine(ExpeditionPrep prep, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(prep);
        return Format(text, BackAtKey, prep.Hours, ClockDisplay.Exact(prep.BackAt));
    }

    /// <summary>出不了发那一行；出得去是 <c>null</c>。</summary>
    public static string? RefusalLine(ExpeditionPrep prep, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(prep);
        ArgumentNullException.ThrowIfNull(text);
        var refusals = prep.Refusals;
        return refusals.Count == 0
            ? null
            : Format(text, RefusedKey, string.Join(text[RefusalJoinKey], refusals.Select(r => RefusalText(r, text))));
    }

    /// <summary>出不了发的一个原因写成哪一句。</summary>
    public static string RefusalText(DepartRefusal refusal, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(refusal);
        ArgumentNullException.ThrowIfNull(text);
        return refusal switch
        {
            DepartRefusal.ProtagonistShort low => Format(text, ProtagonistShortRefusalKey, low.Short),
            DepartRefusal.NoStudent => text[NoStudentKey],
            DepartRefusal.PartySize size when size.Min == size.Max => Format(text, PartySizeExactKey, size.Min, size.Count),
            DepartRefusal.PartySize size => Format(text, PartySizeKey, size.Min, size.Max, size.Count),
            _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, "出不了发多了一种原因，这里没有给它一句"),
        };
    }

    /// <summary>按文本表里那一条的写法填值。那一条的占位写错了是内容的错，报出是哪一条。</summary>
    private static string Format(TextCatalog text, string key, params object[] values)
    {
        ArgumentNullException.ThrowIfNull(text);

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
