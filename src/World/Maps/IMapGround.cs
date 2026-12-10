namespace Tinderhearth.World.Maps;

/// <summary>
/// 一张图上那一片能开荒、锄、播、浇、收的地：对一格地做事那个键（鼠标左键、手柄左面键）按下、按着与松开，作用在当前操作格那一格上。
/// 基地里是那片地。
/// </summary>
/// <remarks>
/// 它自己不听那个键：本场景那一个接交互键的节点一处听，按下、每一帧按着、松开都交给它（<see cref="MapInteraction"/>）。
/// 按下那一刻定这一次做哪一样：播、浇、收、清枯株按下就做，开荒、锄地按住读条，满了才做（规则层的
/// <see cref="Rules.Economy.FieldWorkHold"/>）。那个节点在本场景里找挂了它的节点，摆在哪都算，一张图最多一片；
/// 城区里没有，那时点地什么都不发生。
/// </remarks>
public interface IMapGround
{
    /// <summary>那个键按下去了：照当前操作格那一格的状态定这一次做哪一样。</summary>
    void PressOnCurrentCell();

    /// <summary>那个键还按着，又过了一帧。</summary>
    /// <param name="deltaSeconds">这一帧多长，秒。</param>
    void HoldOnCurrentCell(double deltaSeconds);

    /// <summary>那个键松开了。</summary>
    void ReleaseOnCurrentCell();

    /// <summary>这一次按住作废，不做、不提示：世界停了（开了一层界面），或者换图、睡下那一段输入关了。没按着时什么都不做。</summary>
    void CancelHold();
}
