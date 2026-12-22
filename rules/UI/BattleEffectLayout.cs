namespace Tinderhearth.Rules.UI;

/// <summary>一段特效画在那个人身后还是身前，作者在那一份特效资源上选。</summary>
public enum EffectLayer
{
    /// <summary>没选：载入时被拒，不悄悄当成哪一边。</summary>
    NotSet,

    /// <summary>身后：比同一行的人先画，站在旁边一格的人挡着它。绕在人两边、不盖住人的那种（屏障）。</summary>
    Behind,

    /// <summary>身前：盖在这个人身上，下一行的人照旧挡着它。盖住人的那种（防御那面盾）。</summary>
    Front,
}

/// <summary>
/// 讨伐时一段特效摆在哪：横着居中在那个人的脚底上，竖着居中在他身子正中（脚底往上头顶高的一半），
/// 技能特效与状态特效都这样摆（设计仓 production/像素绘制原则.md 的「战斗表现」）。
/// </summary>
/// <remarks>
/// 屏障画成 48×32，左右两道弧各 16 宽、中间空 16：照这样摆，中间那一段正好是他那一格，两道弧落在左右两格上。
/// 摆在整像素上：宽、高是奇数的，往左、往上取整。
/// </remarks>
public static class BattleEffectLayout
{
    /// <summary>一段特效的左上角相对那个人脚底的偏移，向上为负。</summary>
    /// <param name="frame">那一段一帧多大。</param>
    /// <param name="headHeight">那个人头顶离脚底多高，世界像素。</param>
    public static (int X, int Y) TopLeft(PixelSize frame, int headHeight)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(frame.Width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(frame.Height, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(headHeight);
        return (-(frame.Width / 2), -(headHeight / 2) - (frame.Height / 2));
    }

    /// <summary>
    /// 排前后时它算在那个人脚底往上还是往下几像素：身后的往上 1（比同一行的人先画），身前的往下 1（画在这个人之后、下一行的人之前）。
    /// 前后照脚底排（设计仓 production/场景绘制约定.md 的「前后遮挡按脚底位置排序」），一行差 16 像素，挪 1 像素不会挪到别的行去。
    /// </summary>
    public static int SortBias(EffectLayer layer) => layer switch
    {
        EffectLayer.Behind => -1,
        EffectLayer.Front => 1,
        _ => throw new ArgumentOutOfRangeException(nameof(layer), layer, "特效画在身前还是身后没选"),
    };
}
