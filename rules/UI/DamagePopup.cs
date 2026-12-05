using System.Globalization;
using Tinderhearth.Rules.Combat;

namespace Tinderhearth.Rules.UI;

/// <summary>伤害数字是哪一种：命中、暴击、未命中。三种样子各不一样（工作区根 desc/战斗规则.md 的「画面上一直显示的」）。</summary>
public enum DamagePopupKind
{
    /// <summary>命中，没暴击。</summary>
    Hit,

    /// <summary>命中，暴击了。</summary>
    Critical,

    /// <summary>未命中。</summary>
    Miss,
}

/// <summary>打一下之后从被打的人头顶飘起来的那一个：写什么、哪一种、什么颜色。</summary>
/// <remarks>
/// 三种分得开靠两样：字与颜色。命中写数；暴击写数再跟一个 <see cref="CriticalMark"/>；未命中写文本表里那一句，不写 0 ——
/// 写 0 读起来像命中了却没伤着。颜色只取色板里的几档（<see cref="HudPalette"/>），不另调。
/// </remarks>
/// <param name="Kind">哪一种。</param>
/// <param name="Text">写什么。</param>
public sealed record DamagePopup(DamagePopupKind Kind, string Text)
{
    /// <summary>暴击时跟在数后面的那个记号。</summary>
    public const string CriticalMark = "!";

    /// <summary>这一种用什么颜色：命中是正文色，暴击是强调色，未命中是次要色。</summary>
    public PaletteEntry Color => Kind switch
    {
        DamagePopupKind.Hit => HudPalette.Ink,
        DamagePopupKind.Critical => HudPalette.Hot,
        DamagePopupKind.Miss => HudPalette.Dim,
        _ => throw new ArgumentOutOfRangeException(nameof(Kind), Kind, "没有这一种伤害数字"),
    };

    /// <summary>打成这样时飘什么。</summary>
    /// <param name="strike">那一下打成了什么样。</param>
    /// <param name="missText">未命中时写的那一句，从文本表取。</param>
    public static DamagePopup For(Strike strike, string missText)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(missText);
        var damage = strike.Damage.ToString(CultureInfo.CurrentCulture);
        return strike switch
        {
            { Hit: false } => new DamagePopup(DamagePopupKind.Miss, missText),
            { Critical: true } => new DamagePopup(DamagePopupKind.Critical, damage + CriticalMark),
            _ => new DamagePopup(DamagePopupKind.Hit, damage),
        };
    }
}
