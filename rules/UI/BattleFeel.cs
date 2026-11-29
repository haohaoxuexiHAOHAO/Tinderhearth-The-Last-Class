namespace Tinderhearth.Rules.UI;

/// <summary>战斗里代码做的那几样动作有多快、动多远：走格子、出手冲一下、挨打闪白，以及 AI 一回合打完停多久。</summary>
/// <remarks>
/// 小人怎么动，敌我同一套，都由代码做（设计仓 production/像素绘制原则.md 的「战斗表现」）：走一格晃两下，出手朝目标冲一下，
/// 挨打闪白整张图。这里是表现量、不是玩法数值，理由同 <see cref="CameraFeel"/>：不外置，mod 不该改表现。
///
/// 全是起步值，顺不顺手只能实机看，看过再调。时长的单位是秒，距离的单位是世界像素。
/// </remarks>
public static class BattleFeel
{
    /// <summary>走一格多久。</summary>
    public const double StepSeconds = 0.15;

    /// <summary>走一格晃几下。</summary>
    public const int BobsPerStep = 2;

    /// <summary>晃一下往上抬多高。</summary>
    public const int BobPixels = 1;

    /// <summary>出手朝目标冲多远。</summary>
    public const int LungePixels = 4;

    /// <summary>冲过去多久；回来也是这么久。</summary>
    public const double LungeSeconds = 0.08;

    /// <summary>闪白多久。整张图一下变白、到点一下变回来，中间不渐变：渐变出来的颜色不在色板里。</summary>
    public const double FlashSeconds = 0.1;

    /// <summary>没人操作的那个人打完一回合，停多久才轮到下一个：不停的话几个人连着动，看不出谁做了什么。</summary>
    public const double TurnPauseSeconds = 0.3;
}
