using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;

namespace Tinderhearth.Rules.Progression;

/// <summary>一个技能的定义，来自数据文件而不是代码。兵器攻击与防御也是技能，一份文件一个技能。</summary>
/// <remarks>
/// 每个技能要写什么在工作区根 desc/战斗规则.md 的「技能」。这里只读讨伐用得上的几格；
/// 准备回合、击退与消耗，等用到它们的需求再加。范围形状加一种要写代码（<see cref="SkillArea"/>）。
///
/// 每一格都用 <c>required</c>，理由同 <see cref="ItemDefinition"/>：伤害、治疗、屏障、性质、系、给自己挂的状态与兵器种类写 <c>null</c>
/// 是合法值（防御不打人，兵器攻击不给自己挂东西），只有 <c>required</c> 分得出「没写」与「写了 null」。
/// 几格之间要对得上的，在 <see cref="Parse"/> 里一次全报。
///
/// 性质与系是标签，取值是内容：加一种只写它的标识与文本表里那一行名字，不改代码。名字的键由标识拼出来，
/// 文本表里缺了那一行启动时报错，所以标识写错了查得出来。
/// </remarks>
public sealed record SkillDefinition
{
    public const string ContentDirectory = "skills";

    /// <summary>稳定标识。角色定义与存档都按它引用；玩家看不到它。</summary>
    public required string Id
    {
        get;
        init => field = NonEmpty(value, nameof(Id));
    }

    /// <summary>名字在文本表里的键。</summary>
    public required string NameKey
    {
        get;
        init => field = TextKey.Require(value, $"技能定义的 {nameof(NameKey)}");
    }

    /// <summary>描述在文本表里的键。</summary>
    public required string DescriptionKey
    {
        get;
        init => field = TextKey.Require(value, $"技能定义的 {nameof(DescriptionKey)}");
    }

    /// <summary>是不是普通攻击：几个兵器攻击都是（工作区根 desc/技能.md 的「基础技能」）。角色定义上恰好有一个。</summary>
    public required bool IsBasicAttack { get; init; }

    /// <summary>
    /// 兵器攻击在准备页上挑的时候排第几，小的在前，从 1 数；一样的照标识排，所以加一个兵器不用知道别的写了几。
    /// 兵器攻击一定写，别的技能写 <c>null</c>。
    /// </summary>
    public required int? BasicAttackOrder
    {
        get;
        init => field = value is null or >= 1
            ? value
            : throw new ArgumentOutOfRangeException(
                nameof(BasicAttackOrder), $"技能定义的 {nameof(BasicAttackOrder)} 从 1 数，实际 {value}");
    }

    /// <summary>性质的标识，例如斩击、穿刺、钝击；没有的写 <c>null</c>。普通攻击一定有。现在只是标签，不改伤害。</summary>
    public required string? NatureId
    {
        get;
        init => field = NullOrNonEmpty(value, nameof(NatureId));
    }

    /// <summary>它在哪一系，例如火系；基础技能不在任何一系，写 <c>null</c>。现在只是标签。</summary>
    public required string? SeriesId
    {
        get;
        init => field = NullOrNonEmpty(value, nameof(SeriesId));
    }

    /// <summary>用它算不算这一回合那一件占回合的事。</summary>
    public required bool TakesTurn { get; init; }

    /// <summary>对谁放。</summary>
    public required SkillTarget Target { get; init; }

    /// <summary>
    /// 施放距离：按走路的数法数格子，横、竖、斜各算 1 格。对自己放的写 0；不限的写 <c>null</c>，desc 里写「不限」的，比如指挥。
    /// </summary>
    public required int? Range
    {
        get;
        init => field = value is null or >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Range), $"技能定义的 {nameof(Range)} 不得为负，实际 {value}");
    }

    /// <summary>范围：点一个人之后打到谁（工作区根 desc/技能.md 那几张表的「范围」一列）。</summary>
    public required SkillArea Area { get; init; }

    /// <summary>冷却：用过之后过几个自己的回合才能再用。至少 1，冷却 1 的每回合都能用。</summary>
    public required int Cooldown
    {
        get;
        init => field = value >= 1
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Cooldown), $"技能定义的 {nameof(Cooldown)} 至少为 1，实际 {value}");
    }

    /// <summary>
    /// 施放时付几点 MP：出手那一下扣掉，不够就放不出来（工作区根 desc/战斗规则.md 的「消耗、兵器与击退」）。不耗的写 0；
    /// 普通攻击一定是 0（工作区根 desc/技能.md 的「基础技能」：普通攻击和防御不耗 MP）。
    /// </summary>
    /// <remarks>desc 里消耗还可以是 HP 或背包里的东西，等用到它们的技能再加那几格。</remarks>
    public required int MpCost
    {
        get;
        init => field = value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(MpCost), $"技能定义的 {nameof(MpCost)} 不得为负，实际 {value}");
    }

    /// <summary>打多疼：伤害的种类与它的式子；不造成伤害的写 <c>null</c>。</summary>
    public required SkillDamage? Damage { get; init; }

    /// <summary>给点的那个人回多少：他 HP 上限与 MP 上限的几成；不治疗的写 <c>null</c>。</summary>
    public required SkillHeal? Heal { get; init; }

    /// <summary>给点的那个人挂多少「屏障」：抵挡量的式子；不挂的写 <c>null</c>。</summary>
    public required SkillBarrier? Barrier { get; init; }

    /// <summary>用了给自己挂哪个状态，写状态的标识（工作区根 desc/状态.md 那一列）；不挂的写 <c>null</c>。</summary>
    /// <remarks>标识认不认得，讨伐那一侧在载入时核（<see cref="Combat.CombatContent"/>），认得哪几个在 <see cref="Combat.CombatStatusIds"/>。</remarks>
    public required string? SelfStatusId
    {
        get;
        init => field = NullOrNonEmpty(value, nameof(SelfStatusId));
    }

    /// <summary>
    /// 给点的那个对方挂的状态：几层、几回合、每层的数；不挂的写 <c>null</c>。必中，不掷命中：现在挂得了的只有「标记」，
    /// 它没有抗性（工作区根 desc/各类公式计算.md 的「施加状态」）。挂得了哪几个由讨伐那一侧在载入时核（<see cref="Combat.CombatContent"/>）。
    /// </summary>
    public required StatusApplication? TargetStatus { get; init; }

    /// <summary>兵器种类，决定放哪段特效、配什么声音（工作区根 desc/战斗规则.md 的「消耗、兵器与击退」）；不用兵器的写 <c>null</c>。</summary>
    /// <remarks>
    /// 兵器攻击一定要写：准备页上挑的是兵器，按钮上写兵器的名字（剑、斧、矛这一类，<see cref="WeaponNameKeyOf"/>），不写技能的名字。
    /// 兵器的名字照工作区根 desc/技能.md 的「基础技能」：兵器写在技能的名字里。
    /// </remarks>
    public required string? WeaponKind
    {
        get;
        init => field = NullOrNonEmpty(value, nameof(WeaponKind));
    }

    /// <summary>
    /// 这个技能要在文本表里有的那几条：名字、描述，带了性质或系的还有它们的名字，兵器攻击还有那种兵器的名字。启动时逐条核，缺了打一条错误。
    /// </summary>
    public IReadOnlyList<string> TextKeys =>
    [
        NameKey,
        DescriptionKey,
        .. NatureId is { } nature ? [NatureNameKeyOf(nature)] : Array.Empty<string>(),
        .. SeriesId is { } series ? [SeriesNameKeyOf(series)] : Array.Empty<string>(),
        .. IsBasicAttack && WeaponKind is { } weapon ? [WeaponNameKeyOf(weapon)] : Array.Empty<string>(),
    ];

    /// <summary>这一种兵器的名字在文本表里的键。</summary>
    public static string WeaponNameKeyOf(string weaponKind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(weaponKind);
        return $"weapon_kind.{weaponKind}.name";
    }

    /// <summary>这一种性质的名字在文本表里的键。</summary>
    public static string NatureNameKeyOf(string natureId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(natureId);
        return $"skill_nature.{natureId}.name";
    }

    /// <summary>这一系的名字在文本表里的键。</summary>
    public static string SeriesNameKeyOf(string seriesId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(seriesId);
        return $"skill_series.{seriesId}.name";
    }

    /// <summary>解析一份技能定义，并核几格之间对不对得上；对不上的一次全报。</summary>
    public static SkillDefinition Parse(string json, string whatForDiagnostics)
    {
        var skill = ContentJson.Parse<SkillDefinition>(json, whatForDiagnostics);
        var mismatches = skill.Mismatches().ToList();
        return mismatches.Count == 0
            ? skill
            : throw new InvalidDataException($"{whatForDiagnostics}（技能 {skill.Id}）几格对不上：{string.Join("；", mismatches)}");
    }

    private IEnumerable<string> Mismatches()
    {
        var damaging = Damage is not null;
        var aiding = Heal is not null || Barrier is not null;
        foreach (var mismatch in (Damage?.Mismatches() ?? []).Concat(Heal?.Mismatches() ?? []).Concat(Barrier?.Mismatches() ?? []))
        {
            yield return mismatch;
        }

        if (IsBasicAttack && !(damaging && Target == SkillTarget.Enemy))
        {
            yield return "普通攻击要打对面的一个人：伤害不得为 null，对谁放写 Enemy";
        }

        if (IsBasicAttack && NatureId is null)
        {
            yield return "普通攻击要写性质（斩击、穿刺、钝击这类）";
        }

        if (IsBasicAttack && BasicAttackOrder is null)
        {
            yield return $"兵器攻击要写 {Json(nameof(BasicAttackOrder))}：准备页上挑的时候排第几";
        }

        if (IsBasicAttack && WeaponKind is null)
        {
            yield return $"兵器攻击要写 {Json(nameof(WeaponKind))}：准备页上挑的是兵器，按钮上写那种兵器的名字";
        }

        if (IsBasicAttack && MpCost != 0)
        {
            yield return $"普通攻击不耗 MP，{Json(nameof(MpCost))} 写 0，实际 {MpCost}";
        }

        if (!IsBasicAttack && BasicAttackOrder is not null)
        {
            yield return $"只有兵器攻击写 {Json(nameof(BasicAttackOrder))}，别的技能写 null";
        }

        if (Area == SkillArea.Arc && !(damaging && Target == SkillTarget.Enemy && Range == 1))
        {
            yield return $"范围 {nameof(SkillArea.Arc)} 打施放者身边那一圈里的三格：要造成伤害、对谁放写 Enemy、施放距离写 1";
        }

        if (NatureId is { } nature && !IsTagId(nature))
        {
            yield return $"性质的标识「{nature}」只许字母、数字与下划线";
        }

        if (SeriesId is { } series && !IsTagId(series))
        {
            yield return $"系的标识「{series}」只许字母、数字与下划线";
        }

        if (WeaponKind is { } weapon && !IsTagId(weapon))
        {
            yield return $"兵器种类的标识「{weapon}」只许字母、数字与下划线";
        }

        if (Target == SkillTarget.Self && Range != 0)
        {
            yield return $"对自己施放的技能，施放距离写 0，实际 {RangeShown}";
        }

        if (Target == SkillTarget.Self && damaging)
        {
            yield return "对自己施放的技能不造成伤害，伤害写 null";
        }

        if (Target == SkillTarget.Enemy && Range < 1)
        {
            yield return "指向对面一个人的技能，施放距离至少 1";
        }

        if (Target == SkillTarget.Enemy && !damaging && TargetStatus is null)
        {
            yield return "指向对面一个人的技能，要么造成伤害，要么给他挂一个状态";
        }

        if (TargetStatus is not null && Target != SkillTarget.Enemy)
        {
            yield return $"给对方挂状态的技能，对谁放写 Enemy，实际 {Target}";
        }

        if (aiding && Target == SkillTarget.Enemy)
        {
            yield return "治疗与挂「屏障」的技能给自己或自己人：对谁放写 Self 或 Ally";
        }

        if (Target == SkillTarget.Ally && Range < 1)
        {
            yield return "对自己或友方一人放的技能，施放距离至少 1：只对自己放的写 Self";
        }

        if (Target == SkillTarget.Ally && damaging)
        {
            yield return "对自己或友方一人放的技能不造成伤害，伤害写 null";
        }

        if (Target == SkillTarget.Ally && !aiding)
        {
            yield return "对自己或友方一人放的技能，要么治疗，要么挂「屏障」";
        }

        if (Target == SkillTarget.Student && Range == 0)
        {
            yield return "对友方学生一人放的技能，施放距离至少 1，不限的写 null";
        }

        // 对友方学生一人放的现在只有指挥：它做的是接管，写在战斗配置里认它（Combat.CombatContent），不在这几格里。
        if (Target == SkillTarget.Student && (damaging || aiding || TargetStatus is not null || SelfStatusId is not null))
        {
            yield return "对友方学生一人放的技能不造成伤害、不治疗、不挂「屏障」，也不给谁挂状态：这几格都写 null";
        }

        // 打没打中与挂不挂得上怎么连，desc 那几个带伤害又挂状态的技能（冰斧劈砍这类）落地时（设计仓台账 GP-31）再定。
        if (TargetStatus is not null && damaging)
        {
            yield return "给对方挂状态的技能现在不许同时造成伤害：打没打中与挂不挂得上怎么连还没定";
        }
    }

    /// <summary>这一格在数据文件里的键：属性名首字母小写。</summary>
    private static string Json(string property) => char.ToLowerInvariant(property[0]) + property[1..];

    /// <summary>报错时施放距离写成什么：不限的写 null，跟数据文件里一样。</summary>
    private string RangeShown => Range?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "null";

    private static string NonEmpty(string value, string field) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException($"技能定义的 {field} 不得为空", field)
            : value;

    /// <summary>标签的标识要能拼进文本表的键里。</summary>
    private static bool IsTagId(string id) => id.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    private static string? NullOrNonEmpty(string? value, string field) =>
        value is not null && string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException($"技能定义的 {field} 要么是 null，要么写一个标识，不许是空串", field)
            : value;
}

/// <summary>一个技能对谁放。</summary>
public enum SkillTarget
{
    /// <summary>对自己，比如防御。</summary>
    Self,

    /// <summary>对面的一个人，比如普通攻击。</summary>
    Enemy,

    /// <summary>自己，或自己这一边站着的一个人：desc 里写「自己或友方一人」的，比如紧急治疗。</summary>
    Ally,

    /// <summary>
    /// 自己这一边站着的一名学生，不含主角，也不含施放者自己：desc 里写「友方学生一人」的，比如指挥。
    /// 特殊援助也站在我方，可是接管不了（工作区根 desc/战斗规则.md 的「特殊援助」），它们上场时要在这里分开。
    /// </summary>
    Student,
}

/// <summary>
/// 一个技能的范围：点了一个人之后打到谁。形状是规则，加一种要写代码（设计仓 decisions/ADR-0025-取值集的家由加一个的代价决定.md 的结构型）；
/// 打到的格子怎么算在 <see cref="Combat.SkillAreas"/>。
/// </summary>
public enum SkillArea
{
    /// <summary>只打点的那一个人：desc 里写「对方一人」「自己」的。</summary>
    Single,

    /// <summary>
    /// 施放者身边那一圈八格里、以点的那一格为中间连着的三格里的每个对方：直着点是横着一排，斜着点是拐角那三格
    /// （剑攻击的「面前一排三格，最多命中 3 人」）。点的人要挨着施放者，所以施放距离只能是 1。
    /// </summary>
    Arc,
}
