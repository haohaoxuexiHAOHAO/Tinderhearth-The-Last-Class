using Godot;
using Tinderhearth.Platform;
using Tinderhearth.Rules.Combat;
using Tinderhearth.UI;

namespace Tinderhearth.World.Maps;

/// <summary>锈月酒馆里那块委托板：站到它跟前按交互键，打开委托板那一页，打开时世界停着。</summary>
/// <remarks>
/// 交互键本节点自己不听：一张图上的门与这一类东西由 <see cref="MapExits"/> 一处听、照规则层的挑法挑，理由同床（<see cref="Base.Bed"/>）。
/// 板上那几条在世界状态里，不在这张图上：世界由基地里的换图那一方交到这张图那一组出口上（<see cref="MapTravel"/>），所以出酒馆再进来，
/// 板上一条不少。单独跑这张图时后面没有基地，也就没有那一份世界，按交互键只打一行日志。
///
/// 那一页由代码搭（<see cref="CommissionBoardPanel"/>），头一回打开时搭好、登记到本场景的界面根上，之后每次打开照世界的当前值重画。
/// 点一条接得了的要进准备页，准备页还没有，归设计仓台账 UI-74；现在只打一行日志，板上那一条不动。
/// </remarks>
public partial class CommissionBoardSpot : Node2D, IMapSpot
{
    /// <summary>跟前那一块：人站进来按交互键就打开。一个 Area2D，下面挂作者画的碰撞形状。</summary>
    /// <remarks>与床的范围同一套要求：要有能用的形状、开着 Monitoring、掩码勾上人所在的层。画多大由作者实机定。</remarks>
    [Export]
    public Area2D? Reach { get; set; }

    private CommissionBoardPanel? _panel;

    /// <inheritdoc />
    public Node2D Spot => this;

    /// <inheritdoc />
    /// <remarks>读的是上一帧的重叠，理由同床。</remarks>
    public bool IsInReach(CollisionObject2D walker) => Reach!.OverlapsBody(walker);

    /// <inheritdoc />
    public IReadOnlyList<string> Problems(CollisionObject2D? walker) =>
        [.. AreaChecks.ReachProblems(Reach, $"委托板「{Name}」的 {nameof(Reach)}（跟前那一块）", walker)];

    /// <inheritdoc />
    public void Use(MapExits from)
    {
        ArgumentNullException.ThrowIfNull(from);
        if (from.World is not { } world)
        {
            GD.Print("[委托板] 这张图是单独跑的，后面没有基地，也就没有板上那几条 —— 从基地走过来才打得开");
            return;
        }

        // 那一组出口在挂上这张图之前核过界面根与素材资源都接上了。
        var ui = from.UI!;
        _panel ??= Build(from, ui);
        _panel.Refresh(world.State);
        ui.Open(CommissionBoardPanel.Surface);
        GD.Print("[委托板] 打开委托板，板上 ", world.State.Commissions.Posted.Count, " 条");
    }

    private static CommissionBoardPanel Build(MapExits from, UIRoot ui)
    {
        var catalog = ContentBootstrap.BuildCatalog();
        var art = UIArtGuard.Require(from.Art, $"{nameof(MapExits)}（节点 {from.Name}）");
        var panel = new CommissionBoardPanel(
            art, ContentBootstrap.LoadText(catalog), CommissionContent.Load(catalog), PixelTheme.Install(art, out _), OnAccepted);
        ui.Register(CommissionBoardPanel.Surface, panel);
        return panel;
    }

    private static void OnAccepted(CommissionBoardRow row) =>
        GD.Print("[委托板] 接下「", row.Objective, "」：准备页还没有，这一下只打这一行，板上那一条不动");
}
