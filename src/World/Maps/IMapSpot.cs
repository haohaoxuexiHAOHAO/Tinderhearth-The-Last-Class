using Godot;

namespace Tinderhearth.World.Maps;

/// <summary>
/// 能走动的一张图上一样走到跟前就用的东西（委托板、床这一类）：它跟前有一块范围，人站进去按 F（手柄是下面键）就用。
/// </summary>
/// <remarks>
/// 按键它自己不听：一张图上的门与这一类东西由本场景那一个接交互键的节点一处听，照规则层的挑法挑出用哪一样（<see cref="MapInteraction"/>）。
/// 那个节点在本场景里找挂了它的节点，摆在哪都算；换图那一方挂上一张图之前连它们一起核（<see cref="Problems"/>），核不过人留在原来那张图上。
/// 鼠标左键不用它：鼠标左键只对指着的那一格地做事（工作区根 desc/按键操作.md 的「在基地和城区里」）。
/// </remarks>
public interface IMapSpot
{
    /// <summary>它在场景里的那个节点：名字用来挑与报错，位置用来比离人多远。</summary>
    Node2D Spot { get; }

    /// <summary>这个人这一刻在不在它跟前那一块里。要在核过之后才问。</summary>
    bool IsInReach(CollisionObject2D walker);

    /// <summary>按键提示画在哪：它的提示点（场景里那个 <c>Prompt</c>），世界坐标；提示的底边正中落在这一点上。要在核过之后才问。</summary>
    Vector2 PromptPoint { get; }

    /// <summary>按键提示上键后面那一句：按了做什么，文本表里那一条的键（<see cref="Rules.UI.InteractPrompt"/>）。</summary>
    string PromptKey { get; }

    /// <summary>它哪几格没接好，一行一处；全接好了是空的。不在场景树上也核得了。</summary>
    /// <param name="walker">在这张图上走的那个人：跟前那一块的掩码要勾上他所在的层。</param>
    IReadOnlyList<string> Problems(CollisionObject2D? walker);

    /// <summary>人站在跟前按了 F。</summary>
    /// <param name="from">这张图那一组出口：世界、界面根与素材资源从它那里取。还没摆出口的图（基地）是 <c>null</c>。</param>
    void Use(MapExits? from);
}
