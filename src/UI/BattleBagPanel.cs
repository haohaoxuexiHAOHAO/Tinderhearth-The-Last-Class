using Godot;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 讨伐里那一页背包：轮到的那个人的背包，页顶左边一行写是谁的，下面就是游戏菜单里那一页背包（<see cref="BagPageView"/>），
/// 排法与操作都一样：挪格、一键整理、丢弃，右键宝箱打开。
/// </summary>
/// <remarks>
/// 规则在工作区根 desc/战斗规则.md 的「道具」：战斗区域里打开的是当前轮到的那个人的背包，翻包不消耗回合，丢东西也不消耗；
/// 开宝箱消耗一回合，那一下经讨伐那一侧的命令，用掉了那一件「打开」就暗着。离开基地打不开游戏菜单，所以这一页自己带一圈外框，
/// 与家旁边的货物箱那一页同一个做法：由代码拼、登记到界面根上，不由作者摆，开着时世界停着、按返回关上。
/// </remarks>
public sealed partial class BattleBagPanel : Control
{
    /// <summary>它是哪一个界面：挂在面板那一层，随身物，关卡里开得了。</summary>
    public static readonly UISurface Surface = new("battle.bag", UILayer.Panel, SurfaceKind.Carried);

    private readonly BagPageView _page;
    private readonly Label _title;
    private readonly Func<string> _titleText;

    /// <summary>搭一页。</summary>
    /// <param name="art">素材资源。</param>
    /// <param name="text">文本表。</param>
    /// <param name="source">背包从哪读：轮到的那个人的那一个。宝箱怎么开在它的 <see cref="BagPageSource.Chests"/> 里。</param>
    /// <param name="ui">界面根：丢之前那一问与右键的小菜单登记在它上面。</param>
    /// <param name="theme">像素主题：这一页不在游戏菜单下面，由搭它的那一方给。</param>
    /// <param name="router">输入门面。</param>
    /// <param name="title">页顶左边那一行：是谁的背包。每次打开现写。</param>
    public BattleBagPanel(UIArt art, TextCatalog text, BagPageSource source, UIRoot ui, Theme theme, InputRouter router, Func<string> title)
    {
        Theme = theme ?? throw new ArgumentNullException(nameof(theme));
        _titleText = title ?? throw new ArgumentNullException(nameof(title));
        Name = "BattleBag";
        MouseFilter = MouseFilterEnum.Stop;

        var center = new CenterContainer { Name = "Center", MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var frame = new PanelContainer { Name = "Frame", ThemeTypeVariation = PixelTheme.GameMenuFrame };
        center.AddChild(frame);
        var inset = new PanelContainer { Name = "Inset", ThemeTypeVariation = PixelTheme.ContentInset };
        frame.AddChild(inset);

        var column = new VBoxContainer { Name = "Column" };
        column.AddThemeConstantOverride("separation", BagPageLayout.GroupGap);
        inset.AddChild(column);
        _title = new Label { Name = "Title", ThemeTypeVariation = PixelTheme.PaperLabel };
        column.AddChild(_title);
        _page = new BagPageView(art, text, source, ui, theme, router);
        column.AddChild(_page);
    }

    /// <summary>照现在轮到的那个人重写页顶那一行、重画背包。每次打开之前调。</summary>
    public void Refresh()
    {
        _title.Text = _titleText();
        _page.Refresh();
    }
}
