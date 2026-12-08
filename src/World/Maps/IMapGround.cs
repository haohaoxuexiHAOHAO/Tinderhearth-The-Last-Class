namespace Tinderhearth.World.Maps;

/// <summary>一张图上那一片能锄、播、浇、收的地：交互键哪一样能用的东西都没挑中时，作用在当前操作格那一格上。基地里是那片地。</summary>
/// <remarks>
/// 它自己不听交互键：本场景那一组出口一处听，照规则层的挑法挑，挑到地才交给它（<see cref="MapExits"/>）。两处各听各的话，
/// 站在床边按一下会同时睡又锄地，而先被谁接住看引擎的调用先后。那一组出口在本场景里找挂了它的节点，摆在哪都算，一张图最多一片；
/// 城区里没有，那时挑到地什么都不发生。
/// </remarks>
public interface IMapGround
{
    /// <summary>作用在当前操作格那一格上：照那一格的状态清理、锄、播、浇、收或清枯株。</summary>
    void ActOnCurrentCell();

    /// <summary>
    /// 当前操作格那个框画不画：指着门、床这类东西，或者手柄上有按键提示时不画 —— 按下去用的是那一样，不是这一格。
    /// 判法在规则层（<see cref="Rules.UI.InteractPrompt.CellFrameShown"/>），接交互键的那个节点每帧照它告诉这里。
    /// </summary>
    void ShowCellFrame(bool shown);
}
