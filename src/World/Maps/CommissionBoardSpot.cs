using Godot;
using Tinderhearth.Platform;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;

namespace Tinderhearth.World.Maps;

/// <summary>
/// 锈月酒馆里那块委托板：站到它跟前按交互键、或鼠标左键点它，打开委托板那一页，点一条接得了的进准备页，点出发就出征。打开时世界停着。
/// </summary>
/// <remarks>
/// 交互键本节点自己不听：一张图上的门、这一类东西与当前操作格由 <see cref="MapInteraction"/> 一处听、照规则层的挑法挑，理由同床（<see cref="Base.Bed"/>）。
/// 板上那几条在世界状态里，不在这张图上：世界由基地里的换图那一方交到这张图那一组出口上（<see cref="MapTravel"/>），所以出酒馆再进来，
/// 板上一条不少。单独跑这张图时后面没有基地，也就没有那一份世界，按交互键只打一行日志。
///
/// 两页都由代码搭（<see cref="CommissionBoardPanel"/>、<see cref="ExpeditionPrepPanel"/>），头一回打开时搭好、登记到本场景的界面根上，
/// 之后每次打开照世界的当前值重画。准备页压在委托板上面，关掉它回到委托板，就当没接。点出发交给换图那一方（<see cref="MapTravel.Depart"/>）：
/// 它先核那一条的战斗区域，核过了那一条才离开委托板、记下今天出过征，两页一起关上，过加载页进去；核不过两页都开着，板上一条不少。
/// </remarks>
public partial class CommissionBoardSpot : Node2D, IMapSpot
{
    /// <summary>跟前那一块：人站进来按交互键就打开。一个 Area2D，下面挂作者画的碰撞形状。</summary>
    /// <remarks>与床的范围同一套要求：要有能用的形状、开着 Monitoring、掩码勾上人所在的层。画多大由作者实机定。</remarks>
    [Export]
    public Area2D? Reach { get; set; }

    /// <summary>点哪里算点到委托板：一个 Area2D，下面挂作者画的碰撞形状，盖住板的图。鼠标左键要指着这一块。只拿它的形状比，Monitoring 关着也行。</summary>
    [Export]
    public Area2D? Hit { get; set; }

    /// <summary>按键提示画在哪：一个 Marker2D，提示的底边正中落在它上面。摆在板的图上方，摆多高由作者实机定。</summary>
    [Export]
    public Marker2D? Prompt { get; set; }

    // 拿去与板的形状比的那一点：半像素大的小圆，随板一起释放。
    private readonly CircleShape2D _point = new() { Radius = 0.5f };
    private CommissionBoardPanel? _board;
    private ExpeditionPrepPanel? _prep;
    private UIRoot? _ui;
    private MapExits? _from;
    private CurrentWorld? _world;
    private CommissionContent _content = null!;
    private CombatContent _combat = null!;
    private CharacterDefinition _protagonist = null!;
    private IReadOnlyList<CharacterDefinition> _students = [];
    private EnergyConfig _energy = null!;

    /// <inheritdoc />
    public Node2D Spot => this;

    /// <inheritdoc />
    /// <remarks>读的是上一帧的重叠，理由同床。</remarks>
    public bool IsInReach(CollisionObject2D walker) => Reach!.OverlapsBody(walker);

    /// <inheritdoc />
    public bool IsUnderPointer(Vector2 globalPoint) => AreaChecks.Covers(Hit!, globalPoint, _point);

    /// <inheritdoc />
    public Vector2 PromptPoint => Prompt!.GlobalPosition;

    /// <inheritdoc />
    public string PromptKey => InteractPrompt.BoardKey;

    /// <inheritdoc />
    public IReadOnlyList<string> Problems(CollisionObject2D? walker) =>
    [
        .. AreaChecks.ReachProblems(Reach, $"委托板「{Name}」的 {nameof(Reach)}（跟前那一块）", walker),
        .. AreaChecks.ShapeProblems(Hit, $"委托板「{Name}」的 {nameof(Hit)}（点哪里算点到它）"),
        .. AreaChecks.PromptProblems(Prompt, $"委托板「{Name}」的 {nameof(Prompt)}（按键提示画在哪）"),
    ];

    /// <inheritdoc />
    public void Use(MapExits? from)
    {
        if (from is null || from.World is not { } world)
        {
            GD.Print("[委托板] 这张图是单独跑的，后面没有基地，也就没有板上那几条 —— 从基地走过来才打得开");
            return;
        }

        // 那一组出口在挂上这张图之前核过界面根与素材资源都接上了。
        _world = world;
        _from = from;
        _ui = from.UI!;
        _board ??= Build(from);
        _board.Refresh(world.State);
        _ui.Open(CommissionBoardPanel.Surface);
        GD.Print("[委托板] 打开委托板，板上 ", world.State.Commissions.Posted.Count, " 条");
    }

    /// <summary>头一回打开时把两页搭好、登记到界面根上，顺带读进委托、讨伐（角色与能挑的兵器攻击）、开局名册与精力那几份。</summary>
    private CommissionBoardPanel Build(MapExits from)
    {
        var catalog = ContentBootstrap.BuildCatalog();
        var art = UIArtGuard.Require(from.Art, $"{nameof(MapExits)}（节点 {from.Name}）");
        TextCatalog text = ContentBootstrap.LoadText(catalog);
        var theme = PixelTheme.Install(art, out _);
        _combat = CombatContent.Load(catalog);
        var characters = _combat.Characters;
        _content = CommissionContent.Load(catalog);
        _energy = EnergyConfig.Load(catalog);
        _protagonist = characters[CharacterDefinition.ProtagonistId];
        _students = [.. RosterConfig.Load(catalog).StartingStudentIds.Select(id => characters[id])];

        var board = new CommissionBoardPanel(art, text, _content, theme, OnAccepted);
        _ui!.Register(CommissionBoardPanel.Surface, board);
        _prep = new ExpeditionPrepPanel(art, text, _content, _ui, theme, OnDepart, OnPrepClosed);
        _ui.Register(ExpeditionPrepPanel.Surface, _prep);
        return board;
    }

    /// <summary>点了一条接得了的：打开准备页，压在委托板上面。接下只是打开准备页，板上那一条不动。</summary>
    private void OnAccepted(CommissionBoardRow row)
    {
        var prep = new ExpeditionPrep(row.Posted, _world!.State, _content, _combat, _protagonist, _students, _energy);
        _prep!.Fill(prep);
        _board!.Covered = true;
        _ui!.Open(ExpeditionPrepPanel.Surface);
        GD.Print("[委托板] 接下「", row.Objective, "」，进准备页");
    }

    /// <summary>准备页关上了：委托板接着能点。点了出发的话两页都已经关上，这一下不碍事。</summary>
    private void OnPrepClosed() => _board?.Covered = false;

    /// <summary>点了出发：交给换图那一方，核过了战斗区域就出发，两页一起关上。核不过它抛出来，两页照旧开着。</summary>
    private void OnDepart(ExpeditionPrep prep)
    {
        // 世界与换图那一方由换图那一方一起交到那一组出口上，打得开委托板就有它。
        var travel = _from!.Travel ?? throw new InvalidOperationException(
            $"委托板「{Name}」这张图那一组出口没接到换图那一方 —— 从基地走过来才出得了征");
        var trip = travel.Depart(_from, prep);
        _ui!.Close(ExpeditionPrepPanel.Surface);
        _ui.Close(CommissionBoardPanel.Surface);
        GD.Print("[出征] 出发：「", trip.Commission.TemplateId, "」，带 ", string.Join("、", trip.Party), "，", trip.SetOffAt, " 出发、",
                 trip.BackAt, " 回来");
    }
}
