using Godot;

namespace Tinderhearth.World.Maps;

/// <summary>能走动的一张图上一样站到跟前按交互键就用的东西（委托板这一类）：它跟前有一块范围，人站进去按下就用。</summary>
/// <remarks>
/// 交互键它自己不听：一张图上的门与这一类东西由本场景的 <see cref="MapExits"/> 一处听，照规则层的挑法挑出落到谁身上，理由同床
/// （<see cref="Base.Bed"/>）。<see cref="MapExits"/> 在本场景里找挂了它的节点，摆在哪都算；换图那一方挂上一张图之前连它们一起核
/// （<see cref="Problems"/>），核不过人留在原来那张图上。
/// </remarks>
public interface IMapSpot
{
    /// <summary>它在场景里的那个节点：名字用来挑与报错，位置用来比离人多远。</summary>
    Node2D Spot { get; }

    /// <summary>这个人这一刻在不在它跟前那一块里。要在核过之后才问。</summary>
    bool IsInReach(CollisionObject2D walker);

    /// <summary>它哪几格没接好，一行一处；全接好了是空的。不在场景树上也核得了。</summary>
    /// <param name="walker">在这张图上走的那个人：跟前那一块的掩码要勾上他所在的层。</param>
    IReadOnlyList<string> Problems(CollisionObject2D? walker);

    /// <summary>人站在跟前按下了交互键。</summary>
    /// <param name="from">这张图那一组出口：世界、界面根与素材资源从它那里取。</param>
    void Use(MapExits from);
}
