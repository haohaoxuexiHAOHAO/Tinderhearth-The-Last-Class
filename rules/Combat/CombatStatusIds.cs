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
/// 认得的有这几个（<see cref="Known"/>）。「格挡」：防御给自己挂上，挂着时受到的伤害降低，轮到自己行动时解除。
/// 「标记」：标记目标给对方挂上，闪避率按层数降低，挂几回合由施加它的技能定。掉血那四种（<see cref="Draining"/>）到点扣 HP，
/// 现在只从讨伐那一间屋里配的开打时挂着的状态来。技能挂了别的标识，载入时由 <see cref="CombatContent"/> 拒掉，
/// 不等施放那个技能时才发现。「屏障」另走一条路（<see cref="Barrier"/>）。别的状态与通用的那一套等状态落地（设计仓台账 GP-18）。
///
/// 状态的名字与效果那一句走文本表，键由标识拼出来（<see cref="NameKeyOf"/>、<see cref="EffectKeyOf"/>）；
/// 头顶的小图标还没画时写的就是名字的第一个字。
/// </remarks>
public static class CombatStatusIds
{
    /// <summary>格挡。</summary>
    public const string Block = "block";

    /// <summary>灼烧：自己的回合开始时损失 HP（工作区根 desc/状态.md）。每层的数是每层扣几点。</summary>
    public const string Burn = "burn";

    /// <summary>流血：自己的回合开始时损失 HP。每层的数是每层扣几点。</summary>
    public const string Bleed = "bleed";

    /// <summary>中毒：自己的回合结束时损失 HP 和 MP，两样扣一样多。每层的数是每层扣几点。</summary>
    public const string Poison = "poison";

    /// <summary>麻痹：每放完一个技能掷一次，中了损失 HP；普通攻击与防御也是技能。每层的数是每层扣几点，几成在战斗配置里。</summary>
    public const string Paralysis = "paralysis";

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

    /// <summary>讨伐认得、挂得上的全部标识。</summary>
    public static IReadOnlySet<string> Known { get; } =
        new HashSet<string>(StringComparer.Ordinal) { Block, Marked, Burn, Bleed, Poison, Paralysis };

    /// <summary>
    /// 掉血那四种：到点扣 HP，只扣 HP、不算伤害，屏障不挡、格挡不减、不暴击（工作区根 desc/各类公式计算.md 的「暴击」）。
    /// 扣几点是几层叠起来的那么多，向下取整（同一份的「同一个状态再获得一次时怎么叠」）。
    /// </summary>
    public static IReadOnlySet<string> Draining { get; } = new HashSet<string>(StringComparer.Ordinal) { Burn, Bleed, Poison, Paralysis };

    /// <summary>在持有者自己的回合开始时扣的：灼烧、流血。</summary>
    public static IReadOnlySet<string> DrainAtTurnStart { get; } = new HashSet<string>(StringComparer.Ordinal) { Burn, Bleed };

    /// <summary>在持有者自己的回合结束时扣的：中毒，HP 与 MP 一起扣。</summary>
    public static IReadOnlySet<string> DrainAtTurnEnd { get; } = new HashSet<string>(StringComparer.Ordinal) { Poison };

    /// <summary>扣的时候 MP 也扣一样多的：中毒。</summary>
    public static IReadOnlySet<string> DrainsMp { get; } = new HashSet<string>(StringComparer.Ordinal) { Poison };

    /// <summary>
    /// 讨伐那一屏左上角那一块画的那几样：天气与白天黑夜。人人都挂，只画在那一块里，图标与别的状态配在一处（站位那一侧的状态图标表）。
    /// 现在只是画出来，效果等它们各自落地（设计仓台账 GP-93、GP-209）。
    /// </summary>
    public static IReadOnlySet<string> Ambient { get; } = new HashSet<string>(StringComparer.Ordinal) { Clear, Daytime, Nighttime };

    /// <summary>
    /// 按层数与剩几回合记的那几个（<see cref="StatusStack"/>）：技能给对方挂的与开打时挂着的只能是它们，
    /// 每个都要在战斗配置里写最多叠几层。
    /// </summary>
    public static IReadOnlySet<string> Stacking { get; } =
        new HashSet<string>(StringComparer.Ordinal) { Marked, Burn, Bleed, Poison, Paralysis };

    /// <summary>
    /// 这个状态是哪一类，照工作区根 desc/状态.md 那几张表：格挡与屏障在「正面 · 第一组」，标记与掉血那四种在「负面 · 第一组」。
    /// 认得的只有这几个，写在这里；状态落地（设计仓台账 GP-18）时跟着状态进数据。
    /// </summary>
    public static StatusKind KindOf(string statusId) => statusId switch
    {
        Block or Barrier => StatusKind.Positive,
        Marked or Burn or Bleed or Poison or Paralysis => StatusKind.Negative,
        _ => throw new ArgumentOutOfRangeException(nameof(statusId), statusId, "讨伐时认不得这个状态，分不出是哪一类"),
    };

    /// <summary>
    /// 每层的数写成几，技能说明与角色信息面板那一句填它：「标记」写成百分数（0.1 写 10），掉血那四种是几点 HP，照写。
    /// </summary>
    public static double PerLayerShown(string statusId, double perLayer) => statusId switch
    {
        Marked => perLayer * PercentScale,
        _ when Draining.Contains(statusId) => perLayer,
        _ => throw new ArgumentOutOfRangeException(nameof(statusId), statusId, "这个状态不按层数记，没有每层的数"),
    };

    /// <summary>
    /// 身上这几层一共写成几，角色信息面板那一句填它：「标记」是一共降了几成闪避率（百分数），掉血那四种是一次扣几点 HP，向下取整。
    /// </summary>
    /// <param name="statusId">按层数记的那一个。</param>
    /// <param name="stack">他身上的那几层。</param>
    /// <param name="ratio">叠加的折算比例，战斗配置里那一格。</param>
    public static double TotalShown(string statusId, StatusStack stack, double ratio)
    {
        ArgumentNullException.ThrowIfNull(stack);
        return statusId switch
        {
            Marked => stack.Effect(ratio) * PercentScale,
            _ when Draining.Contains(statusId) => DrainOf(stack, ratio),
            _ => throw new ArgumentOutOfRangeException(nameof(statusId), statusId, "这个状态不按层数记，没有一共的数"),
        };
    }

    /// <summary>掉血那一种这几层一次扣几点：几层叠起来的那么多，向下取整（工作区根 desc/各类公式计算.md 的「同一个状态再获得一次时怎么叠」）。</summary>
    /// <param name="stack">他身上的那几层。</param>
    /// <param name="ratio">叠加的折算比例，战斗配置里那一格。</param>
    public static int DrainOf(StatusStack stack, double ratio)
    {
        ArgumentNullException.ThrowIfNull(stack);
        return CombatRounding.Floor(stack.Effect(ratio));
    }

    // 「标记」的每层的数是小数：0.1 就是 10%。
    private const double PercentScale = 100;

    /// <summary>
    /// 这个状态画哪一个技能的图标：技能给的状态不另画，用给它的那个技能的图标（工作区根 desc/状态.md 的「图标」），
    /// 格挡画防御的、标记画标记目标的。哪一个是防御、哪一个是标记目标照战斗配置里我方必备的那几个（<see cref="AllySkillsConfig"/>）。
    /// 屏障、天气、白天黑夜与掉血那四种不借技能的图标，是 <c>null</c>：掉血那四种在「负面 · 第一组」，各有自己的图标。
    /// 认得的只有这几个，写在这里；状态落地（设计仓台账 GP-18）时跟着状态进数据。
    /// </summary>
    public static string? IconSkillOf(string statusId, AllySkillsConfig allySkills)
    {
        ArgumentNullException.ThrowIfNull(allySkills);
        return statusId switch
        {
            Block => allySkills.Defend,
            Marked => allySkills.MarkTarget,
            Barrier or Clear or Daytime or Nighttime or Burn or Bleed or Poison or Paralysis => null,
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
