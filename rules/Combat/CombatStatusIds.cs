namespace Tinderhearth.Rules.Combat;

/// <summary>一场讨伐认得的状态，按标识记（工作区根 desc/状态.md 的「标识」那一列）。</summary>
/// <remarks>
/// 现在只有两个。「格挡」：防御给自己挂上，挂着时受到的伤害降低，轮到自己行动时解除。「标记」：标记目标给对方挂上，
/// 闪避率按层数降低，挂几回合由施加它的技能定。技能挂了别的标识，载入时由 <see cref="CombatContent"/> 拒掉，不等施放那个技能时才发现。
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

    /// <summary>认得的全部标识。</summary>
    public static IReadOnlySet<string> Known { get; } = new HashSet<string>(StringComparer.Ordinal) { Block, Marked };

    /// <summary>
    /// 按层数与剩几回合记的那几个（<see cref="StatusStack"/>）：技能给对方挂的只能是它们，每个都要在战斗配置里写最多叠几层。
    /// </summary>
    public static IReadOnlySet<string> Stacking { get; } = new HashSet<string>(StringComparer.Ordinal) { Marked };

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
