using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>头顶的血条怎么动，作者在检查器里调：回血时填充追多快。扣血当场扣到新的长度，没有要调的。</summary>
/// <remarks>
/// 没有能用的默认值：没填就是 0，启动时当场报错（<see cref="Require"/>），不悄悄按某个数动。怎么追在 <see cref="GaugeChase"/>，
/// 这里只把检查器里的数交过去。填多少实机试。
/// </remarks>
[GlobalClass]
public partial class GaugeMotion : Resource
{
    /// <summary>回血时填充朝数值追多快，界面像素每秒。要大于零。</summary>
    [Export]
    public float ChasePixelsPerSecond { get; set; }

    /// <summary>核一份：没接、或那一格没填，说清是哪一格。</summary>
    /// <param name="motion">检查器里接的那一份。</param>
    /// <param name="owner">谁接的，报错时说清是哪个节点。</param>
    public static GaugeChaseSettings Require(GaugeMotion? motion, string owner)
    {
        if (motion is null)
        {
            throw new InvalidOperationException(
                $"{owner}没接血条怎么动那一份（{nameof(GaugeMotion)}）—— 在检查器里新建一份，填回血时追多快");
        }

        return motion.ChasePixelsPerSecond > 0
            ? new GaugeChaseSettings(motion.ChasePixelsPerSecond)
            : throw new InvalidOperationException(
                $"{owner}的 {nameof(GaugeMotion)} 里 {nameof(ChasePixelsPerSecond)} 是 {motion.ChasePixelsPerSecond}（追多快，界面像素每秒）"
                    + " —— 这个量没有默认值，要在检查器里填一个大于零的数（填多少实机试）");
    }
}
