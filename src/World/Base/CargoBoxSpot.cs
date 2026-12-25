using Godot;
using Tinderhearth.Platform;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;
using Tinderhearth.World.Maps;

namespace Tinderhearth.World.Base;

/// <summary>
/// 家旁边的货物箱：作者摆在基地里的一样交互点。订的货落在这里，人站到它跟前按 F（手柄是下面键），打开货物箱那一页，
/// 把东西拿进背包。打开时世界停着。
/// </summary>
/// <remarks>
/// 按键本节点自己不听：门、委托板、床与它由本场景那一个接交互键的节点一处听、照规则层的挑法挑（<see cref="MapInteraction"/>）。
/// 箱里的东西在世界状态里，不在这个节点上（<see cref="Rules.Economy.WorldState.Cargo"/>）：世界、物品、图标与即时提示从检查器里接的那一片地取
/// （<see cref="BaseField.GoodsSource"/>），所以睡一觉、出门再回来，箱里一件不少。
///
/// 那一页由代码搭（<see cref="CargoBoxPanel"/>），头一回打开时搭好、登记到检查器里接的界面根上，之后每次打开照世界的当前值重画。
/// 它是灰盒：摆在哪、长什么样由作者定，节点名照旧（设计仓 reference/godot/钱转起来.md 的「第三步：从货物箱拿种子」）。
/// 范围与按键提示那一点接得对不对，载入时连别的问题一起核（<see cref="Problems"/>）。
/// </remarks>
public partial class CargoBoxSpot : Node2D, IMapSpot
{
    /// <summary>跟前那一块：人站进来按 F 就打开。一个 Area2D，下面挂作者画的碰撞形状。</summary>
    /// <remarks>与床的范围同一套要求：要有能用的形状、开着 Monitoring、掩码勾上人所在的层。画多大由作者实机定。</remarks>
    [Export]
    public Area2D? Reach { get; set; }

    /// <summary>按键提示画在哪：一个 Marker2D，提示的底边正中落在它上面。摆在箱子的图上方，摆多高由作者实机定。</summary>
    [Export]
    public Marker2D? Prompt { get; set; }

    /// <summary>箱里的东西与背包在哪一片地的世界里：挂了 <see cref="BaseField"/> 的那个节点。</summary>
    [Export]
    public BaseField? Field { get; set; }

    /// <summary>本场景的界面根：货物箱那一页登记在它的面板那一层上、经它的导航栈开关。</summary>
    [Export]
    public UIRoot? UI { get; set; }

    /// <summary>素材资源：那一页的格子、框与细滚动条从这里取，字要的像素字体也从这里装（<see cref="PixelTheme"/>）。</summary>
    [Export]
    public UIArt? Art { get; set; }

    private CargoBoxPanel? _panel;

    /// <inheritdoc />
    public Node2D Spot => this;

    /// <inheritdoc />
    /// <remarks>读的是上一帧的重叠，理由同床。</remarks>
    public bool IsInReach(CollisionObject2D walker) => Reach!.OverlapsBody(walker);

    /// <inheritdoc />
    public Vector2 PromptPoint => Prompt!.GlobalPosition;

    /// <inheritdoc />
    public string PromptKey => InteractPrompt.CargoBoxKey;

    /// <inheritdoc />
    public IReadOnlyList<string> Problems(CollisionObject2D? walker)
    {
        var where = $"货物箱「{Name}」";
        var problems = new List<string>();
        problems.AddRange(AreaChecks.ReachProblems(Reach, $"{where}的 {nameof(Reach)}（跟前那一块）", walker));
        problems.AddRange(AreaChecks.PromptProblems(Prompt, $"{where}的 {nameof(Prompt)}（按键提示画在哪）"));
        if (Field is null)
        {
            problems.Add($"{where}的 {nameof(Field)} 没接上 —— 要箱里的东西所在的那一片地（挂了 {nameof(BaseField)} 的节点）");
        }

        if (UI is null)
        {
            problems.Add($"{where}的 {nameof(UI)} 没接上 —— 要本场景的界面根（挂了 {nameof(UIRoot)} 的节点），货物箱那一页挂在它上面");
        }

        if (Art is null)
        {
            problems.Add($"{where}的 {nameof(Art)} 没接上 —— 把代码仓 assets/self-drawn/ui/ui_art.tres 拖进那一格，"
                + "那一页的格子与框从它取");
        }

        return problems;
    }

    /// <inheritdoc />
    /// <remarks>
    /// 接交互键的那个节点核过了才开始听，核过就说明那一片地、界面根与素材资源都接上了。那一片地就绪时报了错（存档读不出来这一类），
    /// 世界就没有，那时只打一行日志、不打开。打开货物箱用不着那一组出口。
    /// </remarks>
    public void Use(MapExits? from)
    {
        if (Field!.GoodsSource is not { } source)
        {
            GD.PrintErr("[货物箱] 那一片地（", Field.Name, "）没就绪，世界还没有 —— 看输出面板里更早的那一条报错");
            return;
        }

        _panel ??= Build(source);
        _panel.Refresh();
        UI!.Open(CargoBoxPanel.Surface);
        GD.Print("[货物箱] 打开货物箱，箱里 ", source.World().Cargo.Stacks.Count, " 堆");
    }

    /// <summary>
    /// 头一回打开时把那一页搭好、登记到界面根上，顺带读进文本表、装上像素主题。拿的是世界里那个货物箱，拿进主角的背包，
    /// 每一下都现读世界：睡一觉之后世界状态换了一份。
    /// </summary>
    private CargoBoxPanel Build(GoodsPageSource source)
    {
        var art = UIArtGuard.Require(Art, $"{nameof(CargoBoxSpot)}（节点 {Name}）");
        TextCatalog text = ContentBootstrap.LoadText(ContentBootstrap.BuildCatalog());
        var theme = PixelTheme.Install(art, out _);
        string? Take(int stack, BagPlace place)
        {
            var world = source.World();
            var moving = world.Cargo.Stacks[stack];
            return CargoBoxPage.RefusalLine(CargoTaking.Take(world, stack, place), world.Bag, moving, text);
        }

        var page = new TakePageSource(
            text[CargoBoxPage.TitleKey],
            text[CargoBoxPage.BoxKey],
            () => text[CargoBoxPage.BagKey],
            () => text[source.World().Cargo.IsEmpty ? CargoBoxPage.EmptyKey : CargoBoxPage.HintKey],
            () => source.World().Cargo.Stacks,
            () => source.World().Bag,
            Take,
            source.Items,
            source.Icons,
            source.Palette,
            source.Notify,
            source.Changed);
        var panel = new CargoBoxPanel(art, text, page, theme);
        UI!.Register(CargoBoxPanel.Surface, panel);
        return panel;
    }
}
