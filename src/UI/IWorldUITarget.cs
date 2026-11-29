using Godot;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 世界那一层能往它身上挂东西的目标：报画出来的脚底是哪个节点、头顶离脚底多高、哪一档体型。
/// </summary>
/// <remarks>
/// 往身上挂东西的那几个方法只收它，所以没报的目标编译都过不了；报了 0 或没选档的，挂的那一刻当场抛
/// （<see cref="WorldUIAnchor"/>）。现在报它的只有打一场仗那一屏的站位（BattleSpot）：脚底是站位节点自己，
/// 头顶高度与体型档由作者在检查器里填。
/// </remarks>
public interface IWorldUITarget
{
    /// <summary>画出来的脚底：世界那一层的东西跟着这个节点走。</summary>
    /// <remarks>报的是图画在哪的那个脚底，不一定是目标的根节点：图要是挪离了根节点的位置，跟着根节点走的血条会落进身体里。</remarks>
    Node2D WorldUIFeet { get; }

    /// <summary>头顶离脚底多高，世界像素。</summary>
    int HeadHeightWorldPx { get; }

    /// <summary>体型档。</summary>
    BodyTier BodyTier { get; }
}
