using Godot;
using Tinderhearth.Platform;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;
using Tinderhearth.World.Maps;

namespace Tinderhearth.World.Base;

/// <summary>
/// 星空补给队的那个人：作者摆在基地里的一样交互点。人站到他跟前按 F（手柄是下面键），打开收购那一页，把背包里的东西卖给他。
/// 打开时世界停着。
/// </summary>
/// <remarks>
/// 规则在工作区根 desc/特殊建筑.md 的「商店与星空补给队收购」：NPC 出现，打开交易界面，不讨价还价。他现在一整天都站在基地里；
/// 每天固定时段来、到点走、错过的留到第二天、不在基地时自动收走指定区域里的货，都要日内时钟，归设计仓台账 GP-156。
///
/// 按键本节点自己不听：门、委托板、床、货物箱与他由本场景那一个接交互键的节点一处听、照规则层的挑法挑（<see cref="MapInteraction"/>）。
/// 卖的东西与进的钱都在世界状态里：世界、物品、图标与即时提示从检查器里接的那一片地取（<see cref="BaseField.GoodsSource"/>）。
///
/// 那一页由代码搭（<see cref="SellPanel"/>），头一回打开时搭好、登记到检查器里接的界面根上，之后每次打开照世界的当前值重画。
/// 他是灰盒：摆在哪、长什么样由作者定，节点名照旧（设计仓 reference/godot/钱转起来.md 的「第四步：卖给补给队」）。
/// 范围与按键提示那一点接得对不对，载入时连别的问题一起核（<see cref="Problems"/>）。
/// </remarks>
public partial class SupplyTeamSpot : Node2D, IMapSpot
{
    /// <summary>跟前那一块：人站进来按 F 就打开。一个 Area2D，下面挂作者画的碰撞形状。</summary>
    /// <remarks>与床的范围同一套要求：要有能用的形状、开着 Monitoring、掩码勾上人所在的层。画多大由作者实机定。</remarks>
    [Export]
    public Area2D? Reach { get; set; }

    /// <summary>按键提示画在哪：一个 Marker2D，提示的底边正中落在它上面。摆在他头顶上方，摆多高由作者实机定。</summary>
    [Export]
    public Marker2D? Prompt { get; set; }

    /// <summary>卖的东西与进的钱在哪一片地的世界里：挂了 <see cref="BaseField"/> 的那个节点。</summary>
    [Export]
    public BaseField? Field { get; set; }

    /// <summary>本场景的界面根：收购那一页登记在它的面板那一层上，卖之前那一问登记在弹窗那一层上，都经它的导航栈开关。</summary>
    [Export]
    public UIRoot? UI { get; set; }

    /// <summary>素材资源：那一页的格子、框与钱的图从这里取，字要的像素字体也从这里装（<see cref="PixelTheme"/>）。</summary>
    [Export]
    public UIArt? Art { get; set; }

    private SellPanel? _panel;

    /// <inheritdoc />
    public Node2D Spot => this;

    /// <inheritdoc />
    /// <remarks>读的是上一帧的重叠，理由同床。</remarks>
    public bool IsInReach(CollisionObject2D walker) => Reach!.OverlapsBody(walker);

    /// <inheritdoc />
    public Vector2 PromptPoint => Prompt!.GlobalPosition;

    /// <inheritdoc />
    public string PromptKey => InteractPrompt.SupplyTeamKey;

    /// <inheritdoc />
    public IReadOnlyList<string> Problems(CollisionObject2D? walker)
    {
        var where = $"星空补给队「{Name}」";
        var problems = new List<string>();
        problems.AddRange(AreaChecks.ReachProblems(Reach, $"{where}的 {nameof(Reach)}（跟前那一块）", walker));
        problems.AddRange(AreaChecks.PromptProblems(Prompt, $"{where}的 {nameof(Prompt)}（按键提示画在哪）"));
        if (Field is null)
        {
            problems.Add($"{where}的 {nameof(Field)} 没接上 —— 要背包与钱包所在的那一片地（挂了 {nameof(BaseField)} 的节点）");
        }

        if (UI is null)
        {
            problems.Add($"{where}的 {nameof(UI)} 没接上 —— 要本场景的界面根（挂了 {nameof(UIRoot)} 的节点），收购那一页挂在它上面");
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
    /// 世界就没有，那时只打一行日志、不打开。收购用不着那一组出口。
    /// </remarks>
    public void Use(MapExits? from)
    {
        if (Field!.GoodsSource is not { } source)
        {
            GD.PrintErr("[收购] 那一片地（", Field.Name, "）没就绪，世界还没有 —— 看输出面板里更早的那一条报错");
            return;
        }

        _panel ??= Build(source);
        _panel.Refresh();
        UI!.Open(SellPanel.Surface);
        GD.Print("[收购] 打开收购那一页，背包里 ", source.World().Bag.Carry.Concat(source.World().Bag.Slots).Count(s => s is not null), " 堆");
    }

    /// <summary>头一回打开时把那一页搭好、登记到界面根上，顺带读进文本表、装上像素主题。</summary>
    private SellPanel Build(GoodsPageSource source)
    {
        var art = UIArtGuard.Require(Art, $"{nameof(SupplyTeamSpot)}（节点 {Name}）");
        TextCatalog text = ContentBootstrap.LoadText(ContentBootstrap.BuildCatalog());
        var theme = PixelTheme.Install(art, out _);
        var panel = new SellPanel(art, text, source, UI!, theme);
        UI!.Register(SellPanel.Surface, panel);
        return panel;
    }
}
