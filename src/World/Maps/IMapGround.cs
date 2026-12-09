namespace Tinderhearth.World.Maps;

/// <summary>一张图上那一片能锄、播、浇、收的地：对一格地做事那个键（鼠标左键、手柄左面键）按下去，作用在当前操作格那一格上。基地里是那片地。</summary>
/// <remarks>
/// 它自己不听那个键：本场景那一个接交互键的节点一处听，按下去才交给它（<see cref="MapInteraction"/>）。那个节点在本场景里找挂了它的节点，
/// 摆在哪都算，一张图最多一片；城区里没有，那时点地什么都不发生。
/// </remarks>
public interface IMapGround
{
    /// <summary>作用在当前操作格那一格上：照那一格的状态清理、锄、播、浇、收或清枯株。</summary>
    void ActOnCurrentCell();
}
