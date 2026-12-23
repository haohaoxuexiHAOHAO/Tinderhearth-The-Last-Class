using System.Globalization;
using Tinderhearth.Rules.Combat;

namespace Tinderhearth.Rules.UI;

/// <summary>
/// 伤害数字是哪一种：命中、暴击、未命中、治疗。几种样子各不一样（工作区根 desc/战斗规则.md 的「画面上一直显示的」：
/// 伤害数字按种类长得不一样，例如暴击、魔法、治疗）。
/// </summary>
public enum DamagePopupKind
{
    /// <summary>命中，没暴击。</summary>
    Hit,

    /// <summary>命中，暴击了。</summary>
    Critical,

    /// <summary>未命中。</summary>
    Miss,

    /// <summary>回了 HP：轮到他时的自然恢复，与治疗技能回的。</summary>
    Heal,

    /// <summary>「屏障」挡下了一截：写「挡 N」。</summary>
    Blocked,
}

/// <summary>打一下、回一次血之后从那个人头顶飘起来的那一个：写什么、哪一种、什么颜色。</summary>
/// <remarks>
/// 几种分得开靠两样：字与颜色。命中写扣掉的 HP；暴击写数再跟一个 <see cref="CriticalMark"/>；未命中写文本表里那一句，不写 0 ——
/// 写 0 读起来像命中了却没伤着；治疗写数，前面一个 <see cref="HealMark"/>；「屏障」挡下的那一截另飘一个「挡 N」，整下都挡住的
/// 只飘它。颜色只取色板里的几档（<see cref="HudPalette"/>），不另调。
/// </remarks>
/// <param name="Kind">哪一种。</param>
/// <param name="Text">写什么。</param>
public sealed record DamagePopup(DamagePopupKind Kind, string Text)
{
    /// <summary>暴击时跟在数后面的那个记号。</summary>
    public const string CriticalMark = "!";

    /// <summary>治疗时写在数前面的那个记号。</summary>
    public const string HealMark = "+";

    /// <summary>这一种用什么颜色：命中是正文色，暴击是强调色，未命中是次要色，治疗是绿的那一档，屏障挡下的是灵能的蓝。</summary>
    public PaletteEntry Color => Kind switch
    {
        DamagePopupKind.Hit => HudPalette.Ink,
        DamagePopupKind.Critical => HudPalette.Hot,
        DamagePopupKind.Miss => HudPalette.Dim,
        DamagePopupKind.Heal => HudPalette.Heal,
        DamagePopupKind.Blocked => HudPalette.Barrier,
        _ => throw new ArgumentOutOfRangeException(nameof(Kind), Kind, "没有这一种伤害数字"),
    };

    /// <summary>
    /// 轮到一个人、他自然恢复的那一刻飘什么：回了 HP 写「+4」这样的数；HP 一点没回不飘，只回了 MP 也不飘 ——
    /// 飘的数只给 HP，MP 回了多少看头顶的蓝条。
    /// </summary>
    /// <param name="regen">记下的那一次自然恢复。</param>
    /// <returns>不飘是 <c>null</c>。</returns>
    public static DamagePopup? ForRegen(BattleEvent.Regenerated regen)
    {
        ArgumentNullException.ThrowIfNull(regen);
        return regen.Hp > 0
            ? new DamagePopup(DamagePopupKind.Heal, HealMark + regen.Hp.ToString(CultureInfo.CurrentCulture))
            : null;
    }

    /// <summary>
    /// 掉血的那一种生效一下飘什么：写扣掉的 HP，与命中的一个样子。中毒扣的 MP 不飘，看头顶的蓝条，理由同 <see cref="ForRegen"/>。
    /// </summary>
    /// <param name="drained">记下的那一下。</param>
    public static DamagePopup ForDrain(BattleEvent.StatusDrained drained)
    {
        ArgumentNullException.ThrowIfNull(drained);
        return new DamagePopup(DamagePopupKind.Hit, drained.Hp.ToString(CultureInfo.CurrentCulture));
    }

    /// <summary>打成这样时飘什么：命中的写扣掉的 HP，「屏障」挡下的那一截不算在里面（<see cref="ForBlocked"/>）。</summary>
    /// <param name="strike">那一下打成了什么样。</param>
    /// <param name="missText">未命中时写的那一句，从文本表取。</param>
    /// <returns>整下都被屏障挡住、一点 HP 没扣的是 <c>null</c>：那时只飘「挡 N」。</returns>
    public static DamagePopup? For(Strike strike, string missText)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(missText);
        var lost = strike.Damage - strike.Absorbed;
        var damage = lost.ToString(CultureInfo.CurrentCulture);
        return strike switch
        {
            { Hit: false } => new DamagePopup(DamagePopupKind.Miss, missText),
            { Absorbed: > 0 } when lost == 0 => null,
            { Critical: true } => new DamagePopup(DamagePopupKind.Critical, damage + CriticalMark),
            _ => new DamagePopup(DamagePopupKind.Hit, damage),
        };
    }

    /// <summary>那一下「屏障」挡下了一截时另飘的那一个：「挡 N」。</summary>
    /// <param name="strike">那一下打成了什么样。</param>
    /// <param name="blocksText">文本表里那一句，花括号填挡下几点。</param>
    /// <returns>屏障一点没挡的是 <c>null</c>。</returns>
    public static DamagePopup? ForBlocked(Strike strike, string blocksText)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(blocksText);
        return strike.Absorbed > 0
            ? new DamagePopup(DamagePopupKind.Blocked, string.Format(CultureInfo.CurrentCulture, blocksText, strike.Absorbed))
            : null;
    }

    /// <summary>
    /// 治疗的那一下飘什么：回了 HP 写「+45」这样的数，暴击了后面跟 <see cref="CriticalMark"/>；HP 一点没回不飘，
    /// 理由同 <see cref="ForRegen"/>。
    /// </summary>
    /// <param name="aid">治疗与挂屏障的那一下。</param>
    /// <returns>不飘是 <c>null</c>。</returns>
    public static DamagePopup? ForAid(AidOn aid) => aid.Hp > 0
        ? new DamagePopup(
            DamagePopupKind.Heal, HealMark + aid.Hp.ToString(CultureInfo.CurrentCulture) + (aid.Critical ? CriticalMark : ""))
        : null;
}
