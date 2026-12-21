namespace Tinderhearth.Rules.UI;

/// <summary>
/// 战斗里代码做的那几样动作有多快、动多远：站着起伏、走一格跳一下、出手冲一下、挨打闪白、护罩挨打与碎掉、打几下时数字隔多久冒，
/// AI 一回合打完停多久，以及镜头滑多快、挪到了停多久。
/// </summary>
/// <remarks>
/// 小人怎么动，敌我同一套，都由代码做（设计仓 production/像素绘制原则.md 的「战斗表现」）：战斗区域里谁都不播走路帧，
/// 站着时微微一起一伏，走一格跳一下，出手朝目标冲一下，挨打闪白整张图。这里是表现量、不是玩法数值，理由同
/// <see cref="CameraFeel"/>：不外置，mod 不该改表现。
///
/// 全是起步值，顺不顺手只能实机看，看过再调。时长的单位是秒，距离的单位是世界像素。挪动一律按整像素：工程的拉伸模式下
/// 精灵能落在半个像素上，落了就把像素格画歪。
///
/// 时长都是一倍速时的，别的倍速按倍数缩短（<see cref="BattleSpeeds.Scale"/>）；站着起伏不跟倍速，它不是在播哪一下。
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
    /// 护罩挨了一下，那一闪从最亮退回去多久：退的时候一圈波纹从中间往外扩（代码仓 <c>src/World/Combat/barrier_shield.gdshader</c>）。
    /// </summary>
    public const double BarrierHitSeconds = 0.35;

    /// <summary>护罩挡完碎掉多久：两个像素一块，一块块消失，碎完收起来。</summary>
    public const double BarrierBreakSeconds = 0.45;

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

    /// <summary>
    /// 镜头的中间那一块，在扣掉上下两排界面之后四边再各让几格（<see cref="BattleCamera"/>）：要看的人站在那一块里就不挪。
    /// 三格让得下他画出来的身子与头顶的两根条，挨着他上面一格站的人头顶的条也露在界面外面（灰盒那块战斗区域里实测，两格时被左上角那一块盖住）。
    /// </summary>
    public const int CameraMarginCells = 3;

    /// <summary>镜头滑过去有多快：剩下那一截每过这么久少掉六成多（指数趋近），越近越慢。</summary>
    public const double CameraGlideTimeConstantSeconds = 0.1;

    /// <summary>镜头滑得最慢也有多快，世界像素每秒：快到了也照这个速度滑完，不会磨蹭着停不下来。</summary>
    public const double CameraGlideMinPixelsPerSecond = 240;

    /// <summary>轮到电脑控制的人、镜头要挪过去时，挪到了停多久他再动手：看清是他、他在哪。</summary>
    public const double CameraSettleSeconds = 0.3;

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
