namespace Tinderhearth.Rules.UI;

/// <summary>讨伐时屏上播得多快：一倍、二倍、三倍，默认一倍（工作区根 desc/战斗规则.md 的「自动走与倍速」）。</summary>
/// <remarks>
/// 只改屏上播得多快：跳格子、出手冲一下、挨打闪白、冒数字、两回合之间那一停、镜头滑动与停顿都按倍数快；规则层怎么算不变。
/// 选了哪一档是玩家的习惯，记在玩家级偏好里，存的是倍数（<see cref="Foundation.Save.PlayerPreferences.BattleSpeed"/>）。
/// </remarks>
public enum BattleSpeed
{
    /// <summary>一倍速，默认这一档。</summary>
    Normal = 1,

    /// <summary>二倍速。</summary>
    Double = 2,

    /// <summary>三倍速。</summary>
    Triple = 3,
}

/// <summary>倍速那几档怎么换、怎么算：左下角那个按钮点一下换下一档。</summary>
public static class BattleSpeeds
{
    /// <summary>点一下倍速按钮换到哪一档：一倍、二倍、三倍，再回到一倍。</summary>
    public static BattleSpeed Next(BattleSpeed speed) => speed switch
    {
        BattleSpeed.Normal => BattleSpeed.Double,
        BattleSpeed.Double => BattleSpeed.Triple,
        BattleSpeed.Triple => BattleSpeed.Normal,
        _ => throw new ArgumentOutOfRangeException(nameof(speed), speed, "没有这一档倍速"),
    };

    /// <summary>这一档是几倍。</summary>
    public static int Factor(BattleSpeed speed) => Enum.IsDefined(speed)
        ? (int)speed
        : throw new ArgumentOutOfRangeException(nameof(speed), speed, "没有这一档倍速");

    /// <summary>几倍的那一档：玩家级偏好里存的是倍数。不是 1、2、3 当场抛。</summary>
    public static BattleSpeed FromFactor(int factor) => Enum.IsDefined((BattleSpeed)factor)
        ? (BattleSpeed)factor
        : throw new ArgumentOutOfRangeException(nameof(factor), factor, "倍速只有 1、2、3 倍");

    /// <summary>一倍速时播 <paramref name="seconds"/> 秒的东西，这一档播多久。</summary>
    public static double Scale(BattleSpeed speed, double seconds) => seconds / Factor(speed);

    /// <summary>这一档叫什么在文本表里的键，例如「二倍速」：指着倍速按钮弹的那一句里填它。</summary>
    public static string NameKeyOf(BattleSpeed speed) => $"battle.speed{Factor(speed)}";

    /// <summary>每一档，照倍数从小到大。</summary>
    public static IReadOnlyList<BattleSpeed> All { get; } = [BattleSpeed.Normal, BattleSpeed.Double, BattleSpeed.Triple];
}
