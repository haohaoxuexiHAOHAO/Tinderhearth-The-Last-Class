namespace Tinderhearth.Rules.UI;

/// <summary>一段特效画在那个人身后还是身前，作者在那一份特效资源上选。</summary>
public enum EffectLayer
{
    /// <summary>没选：载入时被拒，不悄悄当成哪一边。</summary>
    NotSet,

    /// <summary>身后：比同一行的人先画，同一行站着的人挡着它。</summary>
    Behind,

    /// <summary>身前：盖在这个人与同一行的人身上，下一行的人照旧挡着它。屏障与防御那面盾都画在身前。</summary>
    Front,
}

/// <summary>
/// 讨伐时一段特效摆在哪、画多不透明：横着居中在那个人的脚底上，竖着居中在他身子正中（脚底往上头顶高的一半），
/// 叠上别人时整段变淡，位置不挪。技能特效与状态特效都这样（设计仓 production/像素绘制原则.md 的「战斗表现」）。
/// </summary>
/// <remarks>
/// 屏障画成 48×32，左右两道弧各 16 宽、中间空 16：照这样摆，中间那一段正好是他那一格，两道弧落在左右两格上。
/// 摆在整像素上：宽、高是奇数的，往左、往上取整。
/// 叠上了也不挪：特效摆在哪只照它属于的那个人定。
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

    /// <summary>
    /// 一段特效此刻画多不透明：叠上了别人就是那一份填的 <paramref name="overlapAlpha"/>，没叠上是 1。
    /// 叠上是它画了的像素与谁画了的像素落在同一处（<see cref="PixelMask.Overlaps"/>），叠上一个人就算。
    /// </summary>
    /// <param name="effect">那一段画了哪几个像素：几帧叠成一张（<see cref="PixelMask.Union"/>），播到哪一帧都一个样，不会一闪一闪。</param>
    /// <param name="at">它的左上角，站位那一层里的整像素。</param>
    /// <param name="others">别人画出来的那张图与它的左上角：它属于的那个人不算，藏着的不算。</param>
    /// <param name="overlapAlpha">叠上时的不透明度，那一份特效资源上填的，载入时核过大于 0、不大于 1。</param>
    public static double Opacity(
        PixelMask effect, PixelPoint at, IEnumerable<(PixelMask Picture, PixelPoint At)> others, double overlapAlpha)
    {
        ArgumentNullException.ThrowIfNull(effect);
        ArgumentNullException.ThrowIfNull(others);
        return others.Any(other => effect.Overlaps(at, other.Picture, other.At)) ? overlapAlpha : 1;
    }
}
