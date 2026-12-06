namespace Tinderhearth.Rules.UI;

/// <summary>
/// 战斗里代码做的那几样动作有多快、动多远：站着起伏、走一格跳一下、出手冲一下、挨打闪白、打几下时数字隔多久冒，
/// 以及 AI 一回合打完停多久。
/// </summary>
/// <remarks>
/// 小人怎么动，敌我同一套，都由代码做（设计仓 production/像素绘制原则.md 的「战斗表现」）：战斗区域里谁都不播走路帧，
/// 站着时微微一起一伏，走一格跳一下，出手朝目标冲一下，挨打闪白整张图。这里是表现量、不是玩法数值，理由同
/// <see cref="CameraFeel"/>：不外置，mod 不该改表现。
///
/// 全是起步值，顺不顺手只能实机看，看过再调。时长的单位是秒，距离的单位是世界像素。挪动一律按整像素：工程的拉伸模式下
/// 精灵能落在半个像素上，落了就把像素格画歪。
/// </remarks>
public static class BattleFeel
{
    /// <summary>走一格多久。</summary>
    public const double StepSeconds = 0.15;

    /// <summary>走一格跳到最高时抬多高。</summary>
    public const int HopPixels = 2;

    /// <summary>站着时抬起来那一下抬多高。</summary>
    public const int StandRisePixels = 1;

    /// <summary>站着时起伏一回多久：前一半贴着站的地方，后一半抬起来。</summary>
    public const double StandCycleSeconds = 1.2;

    /// <summary>出手朝目标冲多远。</summary>
    public const int LungePixels = 4;

    /// <summary>冲过去多久；回来也是这么久。</summary>
    public const double LungeSeconds = 0.08;

    /// <summary>闪白多久。整张图一下变白、到点一下变回来，中间不渐变：渐变出来的颜色不在色板里。</summary>
    public const double FlashSeconds = 0.1;

    /// <summary>
    /// 打几下的技能，同一个人头顶的伤害数字一个接一个冒，隔多久。冲一下只冲一次，第一下冲到头时冒。
    /// </summary>
    /// <remarks>
    /// 伤害数字 <see cref="WorldUILayout.DamageLifetimeSeconds"/> 秒飘 <see cref="WorldUILayout.DamageFloatDistancePx"/> 像素。
    /// 隔它一半那么久，后一个冒出来时前一个已经飘了一半高，同一时刻最多两个，错开着读得出。
    /// </remarks>
    public const double StrikeGapSeconds = WorldUILayout.DamageLifetimeSeconds / 2;

    /// <summary>没人操作的那个人打完一回合，停多久才轮到下一个：不停的话几个人连着动，看不出谁做了什么。</summary>
    public const double TurnPauseSeconds = 0.3;

    /// <summary>走一格走到这里时抬多高，整像素：两头贴地，正中最高。</summary>
    /// <param name="stepProgress">这一格走了几成：0 是刚起步，1 是落地；超出的按两头算。</param>
    /// <remarks>落地那一下必须回到 0：不然走完一格人浮在半空，站着的起伏也从那里起。</remarks>
    public static int HopRise(double stepProgress)
    {
        var t = Math.Clamp(stepProgress, 0.0, 1.0);
        return (int)Math.Round(HopPixels * 4 * t * (1 - t), MidpointRounding.AwayFromZero);
    }

    /// <summary>站了这么久时抬多高，整像素：每一回前一半是 0，后一半是 <see cref="StandRisePixels"/>。</summary>
    /// <param name="seconds">从进场那一刻起过了多久，不许是负数。</param>
    /// <remarks>
    /// 只有两档，因为抬 1 像素就只有抬与不抬两样。调用方从进场那一刻起一直数、走着冲着也数，
    /// 所以站着的人同一个节拍起伏。
    /// </remarks>
    public static int StandRise(double seconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(seconds);
        return seconds % StandCycleSeconds < StandCycleSeconds / 2 ? 0 : StandRisePixels;
    }
}
