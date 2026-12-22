namespace Tinderhearth.Rules.Combat;

/// <summary>
/// 状态是哪一类：工作区根 desc/状态.md 的「战斗里」分正面、负面、特殊几张表。技能栏上方那一行与角色信息面板照这里的先后排，负面的最要紧、在最前。
/// </summary>
public enum StatusKind
{
    /// <summary>负面。</summary>
    Negative,

    /// <summary>正面。</summary>
    Positive,

    /// <summary>特殊。</summary>
    Special,
}

/// <summary>一场讨伐认得的状态，按标识记（工作区根 desc/状态.md 的「标识」那一列）。</summary>
/// <remarks>
/// 技能挂得上的现在只有两个（<see cref="Known"/>）。「格挡」：防御给自己挂上，挂着时受到的伤害降低，轮到自己行动时解除。
/// 「标记」：标记目标给对方挂上，闪避率按层数降低，挂几回合由施加它的技能定。技能挂了别的标识，载入时由 <see cref="CombatContent"/>
/// 拒掉，不等施放那个技能时才发现。「屏障」另走一条路（<see cref="Barrier"/>）。
/// 别的状态与通用的那一套等状态落地（设计仓台账 GP-18）。
///
/// 状态的名字与效果那一句走文本表，键由标识拼出来（<see cref="NameKeyOf"/>、<see cref="EffectKeyOf"/>）；
/// 头顶的小图标还没画时写的就是名字的第一个字。
/// </remarks>
public static class CombatStatusIds
{
    /// <summary>格挡。</summary>
    public const string Block = "block";

    /// <summary>
    /// 标记：闪避率降低。每层降多少由施加它的技能写（<see cref="Progression.StatusApplication.PerLayer"/>，0.1 就是降 10%），
    /// 几层一起算多少照叠加的那条式子（<see cref="StatusStack"/>），从算出来的闪避率里减掉（工作区根 desc/各类公式计算.md 的
    /// 「属性换算成面板」：状态给的加在算出来的数上）。
    /// </summary>
    public const string Marked = "marked";

    /// <summary>
    /// 屏障：受到伤害时先由它挡，挡完为止（工作区根 desc/状态.md）。挂它的是技能上写的抵挡量（<see cref="Progression.SkillBarrier"/>），
    /// 不是按标识挂的状态，所以不在 <see cref="Known"/> 里：它不按层数算，身上也不画图标，还能挡多少记在
    /// <see cref="Combatant.Barrier"/>，不挂在 <see cref="Combatant.Statuses"/> 上。这里只给它名字的键与日志里的那一条解除。
    /// </summary>
    public const string Barrier = "barrier";

    /// <summary>天气「晴」：没有效果（工作区根 desc/状态.md 的「特殊」）。天气那一套（设计仓台账 GP-93）落地之前，讨伐时一直是晴。</summary>
    public const string Clear = "clear";

    /// <summary>白天：白天出发的委托，区域里人人挂着（工作区根 desc/战斗规则.md 的「天气与昼夜」）。</summary>
    public const string Daytime = "daytime";

    /// <summary>黑夜：晚上出发的委托，区域里人人挂着。</summary>
    public const string Nighttime = "nighttime";

    /// <summary>技能挂得上的全部标识。</summary>
    public static IReadOnlySet<string> Known { get; } = new HashSet<string>(StringComparer.Ordinal) { Block, Marked };

    /// <summary>
    /// 讨伐那一屏左上角那一块画的那几样：天气与白天黑夜。人人都挂，只画在那一块里，图标与别的状态配在一处（站位那一侧的状态图标表）。
    /// 现在只是画出来，效果等它们各自落地（设计仓台账 GP-93、GP-209）。
    /// </summary>
    public static IReadOnlySet<string> Ambient { get; } = new HashSet<string>(StringComparer.Ordinal) { Clear, Daytime, Nighttime };

    /// <summary>
    /// 按层数与剩几回合记的那几个（<see cref="StatusStack"/>）：技能给对方挂的只能是它们，每个都要在战斗配置里写最多叠几层。
    /// </summary>
    public static IReadOnlySet<string> Stacking { get; } = new HashSet<string>(StringComparer.Ordinal) { Marked };

    /// <summary>
    /// 这个状态是哪一类，照工作区根 desc/状态.md 那几张表：格挡与屏障在「正面 · 第一组」，标记在「负面 · 第一组」。
    /// 认得的只有这几个，写在这里；状态落地（设计仓台账 GP-18）时跟着状态进数据。
    /// </summary>
    public static StatusKind KindOf(string statusId) => statusId switch
    {
        Block or Barrier => StatusKind.Positive,
        Marked => StatusKind.Negative,
        _ => throw new ArgumentOutOfRangeException(nameof(statusId), statusId, "讨伐时认不得这个状态，分不出是哪一类"),
    };

    /// <summary>
    /// 这个状态画哪一个技能的图标：技能给的状态不另画，用给它的那个技能的图标（工作区根 desc/状态.md 的「图标」），
    /// 格挡画防御的、标记画标记目标的。哪一个是防御、哪一个是标记目标照战斗配置里我方必备的那几个（<see cref="AllySkillsConfig"/>）。
    /// 屏障与天气、白天黑夜不借技能的图标，是 <c>null</c>。认得的只有这几个，写在这里；状态落地（设计仓台账 GP-18）时跟着状态进数据。
    /// </summary>
    public static string? IconSkillOf(string statusId, AllySkillsConfig allySkills)
    {
        ArgumentNullException.ThrowIfNull(allySkills);
        return statusId switch
        {
            Block => allySkills.Defend,
            Marked => allySkills.MarkTarget,
            Barrier or Clear or Daytime or Nighttime => null,
            _ => throw new ArgumentOutOfRangeException(nameof(statusId), statusId, "讨伐时认不得这个状态，不知道它画哪一个技能的图标"),
        };
    }

    /// <summary>
    /// 状态照什么先后摆：负面的在前，再是正面、特殊；同一类里先挂上的在前（工作区根 desc/战斗规则.md 的「画面上一直显示的」）。
    /// 角色信息面板照它一样一行。
    /// </summary>
    /// <param name="appliedInOrder">照挂上的先后（<see cref="Combatant.AppliedInOrder"/>）。</param>
    public static IReadOnlyList<string> InDisplayOrder(IEnumerable<string> appliedInOrder)
    {
        ArgumentNullException.ThrowIfNull(appliedInOrder);

        // OrderBy 是稳定排序：同一类里照给的先后。
        return [.. appliedInOrder.OrderBy(KindOf)];
    }

    /// <summary>技能栏上方那一行画哪几个、照什么先后：<see cref="InDisplayOrder"/> 去掉「屏障」，它不画图标，挂着的人身上播屏障的特效。</summary>
    /// <param name="appliedInOrder">照挂上的先后（<see cref="Combatant.AppliedInOrder"/>）。</param>
    public static IReadOnlyList<string> OnStatusLine(IEnumerable<string> appliedInOrder) =>
        [.. InDisplayOrder(appliedInOrder).Where(id => id != Barrier)];

    /// <summary>这个状态的名字在文本表里的键。</summary>
    public static string NameKeyOf(string statusId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(statusId);
        return $"status.{statusId}.name";
    }

    /// <summary>
    /// 这个状态做什么的那一句在文本表里的键，技能说明里用（<see cref="SkillInfoBox"/>）。那一句填一个百分数：
    /// 「格挡」填受到的伤害降低几成，「标记」填每层闪避率降多少。
    /// </summary>
    public static string EffectKeyOf(string statusId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(statusId);
        return $"status.{statusId}.effect";
    }

    /// <summary>
    /// 按层数记的那几个（<see cref="Stacking"/>）身上这几层一共做什么的那一句在文本表里的键，角色信息面板上用
    /// （<see cref="CharacterInfoBox"/>）。那一句填一个百分数：「标记」填一共降了多少闪避率。
    /// </summary>
    public static string TotalKeyOf(string statusId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(statusId);
        return $"status.{statusId}.total";
    }
}
