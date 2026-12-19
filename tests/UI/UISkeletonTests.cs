using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>界面骨架：层级顺序、导航栈、游戏菜单在不同场合的可用性，以及排版单位。</summary>
/// <remarks>
/// 这几件事的失效都不报错：返回键被吞掉表现为「按了没反应」；关卡内忘了禁用派工要打到
/// 一半才发现；排版栅格被人从一个数改成另一个，只表现为某些界面对不齐。
///
/// 这里不含任何玩法数值。测的是排版单位之间的关系与界面规则，不是某个数应该是几 ——
/// 改分辨率或字号时，该失败的是关系被破坏的那一条。
/// </remarks>
public class UISkeletonTests
{
    private static readonly UISurface Backpack =
        new("backpack", UILayer.Panel, SurfaceKind.Carried);

    private static readonly UISurface Assign =
        new("assign", UILayer.Panel, SurfaceKind.Manage);

    private static readonly UISurface Confirm =
        new("confirm", UILayer.Dialog, SurfaceKind.View);

    [Fact]
    public void 层级自下而上的顺序固定()
    {
        Assert.True(UILayer.World < UILayer.WorldSpace);
        Assert.True(UILayer.WorldSpace < UILayer.Hud);
        Assert.True(UILayer.Hud < UILayer.Panel);
        Assert.True(UILayer.Panel < UILayer.Dialog);
        Assert.True(UILayer.Dialog < UILayer.Notice);
        Assert.True(UILayer.Notice < UILayer.Curtain);
    }

    [Fact]
    public void 世界空间UI单独成层而不是混进HUD()
    {
        // 读条要画在执行者身上、跟着角色移动；混进 HUD 层就会变成固定在屏幕角落。
        Assert.NotEqual(UILayer.Hud, UILayer.WorldSpace);
        Assert.True(UILayer.WorldSpace < UILayer.Hud);
    }

    [Fact]
    public void 返回键逐层退出()
    {
        var nav = new NavigationStack();
        nav.Push(Backpack);
        nav.Push(Confirm);

        Assert.Equal(2, nav.Depth);
        Assert.True(nav.HandleBack());
        Assert.Equal(Backpack, nav.Top);
        Assert.True(nav.HandleBack());
        Assert.Null(nav.Top);
    }

    [Fact]
    public void 栈空时返回键不吞输入()
    {
        // 吞掉的表现是「按了没反应」，玩家会以为游戏卡死 —— 这条是导航栈存在的主要理由之一。
        var nav = new NavigationStack();
        Assert.False(nav.HandleBack());
        Assert.Equal(0, nav.Depth);
    }

    [Fact]
    public void 重复压入同一层只是提到栈顶不重复叠()
    {
        var nav = new NavigationStack();
        nav.Push(Backpack);
        nav.Push(Assign);
        nav.Push(Backpack);

        Assert.Equal(2, nav.Depth);
        Assert.Equal(Backpack, nav.Top);
    }

    [Fact]
    public void 栈里有任何一层就暂停世界_全关才恢复()
    {
        // 口径是：任何弹出界面并接管输入的东西一律暂停世界。进了导航栈的按定义就是这样的东西，
        // 所以不再按面板逐个声明要不要暂停 —— 那个恒为真的开关已经删掉了。
        // 见工作区根 desc/经营规则.md 的「打开界面时世界暂停」一节。
        var nav = new NavigationStack();
        Assert.False(nav.WorldShouldPause);   // 空栈：世界在跑

        nav.Push(Backpack);
        Assert.True(nav.WorldShouldPause);    // 背包也暂停

        nav.Push(Confirm);
        Assert.True(nav.WorldShouldPause);    // 叠一层仍然暂停

        nav.Pop();
        Assert.True(nav.WorldShouldPause);    // 底下还有背包，不许恢复

        nav.Pop();
        Assert.False(nav.WorldShouldPause);   // 全关才恢复
    }

    [Fact]
    public void 面板开着时HUD藏起来而只开弹窗时不藏()
    {
        // 面板差不多占满一屏，HUD 露在它四角只会和它叠在一起；弹窗小，压不住四角。
        var nav = new NavigationStack();
        Assert.False(nav.HudShouldHide);      // 什么都没开：HUD 在

        nav.Push(Confirm);
        Assert.False(nav.HudShouldHide);      // 只有弹窗：HUD 照旧在

        nav.Push(Backpack);
        Assert.True(nav.HudShouldHide);       // 面板开了：藏

        nav.Close(Backpack);
        Assert.False(nav.HudShouldHide);      // 面板关了、弹窗还在：回来

        nav.Push(GameMenu.Surface);
        nav.Push(Confirm);
        Assert.True(nav.HudShouldHide);       // 面板上压着弹窗：照旧藏

        nav.Clear();
        Assert.False(nav.HudShouldHide);
    }

    [Fact]
    public void 世界暂停时接过输入的几层照跑而世界里的与常驻显示跟着停()
    {
        // 接过输入的那一层停了，就是面板一打开就点不动、按返回也关不掉 —— 那不报错。
        Assert.True(UILayer.Panel.RunsWhilePaused());
        Assert.True(UILayer.Dialog.RunsWhilePaused());
        Assert.True(UILayer.Curtain.RunsWhilePaused());     // 淡入淡出不该被一次暂停冻在半路
        Assert.True(UILayer.Notice.RunsWhilePaused());      // 面板开着时被拒的那一行要停够了收起，不能一直挂着

        // 世界冻住了读条还在涨、面板开着随身栏还在听按键，都是这一侧停漏了。
        Assert.False(UILayer.World.RunsWhilePaused());
        Assert.False(UILayer.WorldSpace.RunsWhilePaused());
        Assert.False(UILayer.Hud.RunsWhilePaused());
    }

    [Fact]
    public void 每一层都答得出暂停时跑不跑()
    {
        // 新加一层而忘了在表里答，表现是这一条先红，而不是那一层不知道该跟谁走。
        foreach (var layer in Enum.GetValues<UILayer>())
        {
            _ = layer.RunsWhilePaused();
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => ((UILayer)(-1)).RunsWhilePaused());
    }

    [Fact]
    public void 界面摆在跟着世界停的层上当场抛()
    {
        // 打开它就暂停世界，它自己又跟着世界停：一打开就冻住、关不掉。这里在声明那一刻就拒绝。
        Assert.Throws<ArgumentException>(() => new UISurface("frozen", UILayer.Hud, SurfaceKind.View));
        Assert.Throws<ArgumentException>(() => new UISurface("frozen", UILayer.WorldSpace, SurfaceKind.View));
        Assert.Equal(UILayer.Panel, GameMenu.Surface.Layer);
        Assert.True(GameMenu.Surface.Layer.RunsWhilePaused());
    }

    [Fact]
    public void 背包在关卡内可用而管理类面板不可用()
    {
        Assert.True(Backpack.AvailableInLevel);      // 随身物不算管理功能
        Assert.False(Assign.AvailableInLevel);       // 派工属于经营侧操作
    }

    [Fact]
    public void 关卡里操作类的子页灰着而查看类与随身物照常可用()
    {
        static GameMenuPageState InLevel(string pageId) => GameMenu.PageById(pageId).StateIn(UIContext.Level);

        Assert.Equal(GameMenuPageState.Disabled, InLevel("assign"));       // 派工
        Assert.Equal(GameMenuPageState.Disabled, InLevel("board"));        // 委托板
        Assert.Equal(GameMenuPageState.Disabled, InLevel("order"));        // 订货与收购
        Assert.Equal(GameMenuPageState.Disabled, InLevel("debt"));         // 债务：还款动的是主角的钱包
        Assert.Equal(GameMenuPageState.Disabled, InLevel("build"));        // 建造下单
        Assert.Equal(GameMenuPageState.Available, InLevel("codex_enemy")); // 图鉴：只是查看
        Assert.Equal(GameMenuPageState.Available, InLevel("roster"));      // 名册，即队伍状态：同上
        Assert.Equal(GameMenuPageState.Available, InLevel("bag"));         // 背包：随身物
        Assert.Equal(GameMenuPageState.Available, InLevel("treasures"));   // 角色面板那一套也是随身物
    }

    [Fact]
    public void 关卡里没有的那一页不显示而不是灰着()
    {
        // 灰着说的是「它在，回基地就能用」；关卡里根本没有仓库，灰着摆在那就是一个永远点不开的东西。
        Assert.Equal(GameMenuPageState.Hidden, GameMenu.PageById("storage").StateIn(UIContext.Level));
        Assert.Equal(GameMenuPageState.Available, GameMenu.PageById("storage").StateIn(UIContext.Base));
    }

    [Fact]
    public void 基地里游戏菜单每一页都可用()
    {
        Assert.All(GameMenu.Pages, p => Assert.Equal(GameMenuPageState.Available, p.StateIn(UIContext.Base)));
    }

    [Fact]
    public void 顶层页签的状态取它下面最好的那一页()
    {
        var view = new GameMenuPage("v", SurfaceKind.View, ExistsInLevel: true);
        var manage = new GameMenuPage("m", SurfaceKind.Manage, ExistsInLevel: true);
        var absent = new GameMenuPage("a", SurfaceKind.Manage, ExistsInLevel: false);

        Assert.Equal(GameMenuPageState.Available, new GameMenuTab("t", [manage, view]).StateIn(UIContext.Level));
        Assert.Equal(GameMenuPageState.Disabled, new GameMenuTab("t", [absent, manage]).StateIn(UIContext.Level));
        Assert.Equal(GameMenuPageState.Hidden, new GameMenuTab("t", [absent]).StateIn(UIContext.Level));
    }

    [Fact]
    public void 打开顶层页签落在第一个可用的子页()
    {
        var view = new GameMenuPage("v", SurfaceKind.View, ExistsInLevel: true);
        var manage = new GameMenuPage("m", SurfaceKind.Manage, ExistsInLevel: true);
        var tab = new GameMenuTab("t", [manage, view]);

        Assert.Same(manage, tab.LandingIn(UIContext.Base));                       // 基地里就是第一个子页
        Assert.Same(view, tab.LandingIn(UIContext.Level));                        // 关卡里第一个灰着，往后找
        Assert.Null(new GameMenuTab("t", [manage]).LandingIn(UIContext.Level));  // 一页都用不了就点不开
    }

    [Fact]
    public void 游戏菜单的页签与子页标识都不重复且每个页签至少一页()
    {
        // 子页标识是文本键的后缀，也是导航范式那张表认页的依据；重了就有两页共用一个名字，而那不报错。
        var tabIds = GameMenu.Tabs.Select(t => t.Id).ToList();
        var pageIds = GameMenu.Pages.Select(p => p.Id).ToList();

        Assert.Equal(tabIds.Count, tabIds.Distinct().Count());
        Assert.Equal(pageIds.Count, pageIds.Distinct().Count());
        Assert.All(GameMenu.Tabs, t => Assert.NotEmpty(t.Pages));
    }

    [Fact]
    public void 顶层页签一排放得进外壳而且页签底与画好的那张一样大()
    {
        var count = GameMenu.Tabs.Count;
        var rowWidth = GameMenuLayout.TabRowInsetX + (count * GameMenuLayout.TabWidth)
            + ((count - 1) * GameMenuLayout.TabGap);

        // 两头对称地留出外框那一角：页签不许伸到外框右上那个角上去。
        Assert.True(rowWidth + GameMenuLayout.TabRowInsetX <= GameMenuLayout.ShellWidth,
            $"{count} 个页签一排要 {rowWidth} 宽，外壳只有 {GameMenuLayout.ShellWidth}");
        var tabs = UIArtManifest.Pieces.Where(p => p.Group == "kit" && p.Name.StartsWith("tab_", StringComparison.Ordinal)).ToList();
        Assert.Equal(4, tabs.Count);
        Assert.All(tabs, p => Assert.Equal(new PixelSize(GameMenuLayout.TabWidth, GameMenuLayout.TabHeight), p.Size));
    }

    [Fact]
    public void 页签上图标那一格与子页签那一行字都落在页签面上()
    {
        // 顶层页签的图标放在 (2,2)；子页签横着拉宽，那一行字从同一个位置起、一个行高。两样都要整块落在页签面上。
        var problems = new List<string>();
        foreach (var state in new[] { "normal", "selected", "disabled", "focus" })
        {
            var image = PngPixels.Read(Path.Combine(RepoFiles.Root(), "assets", "self-drawn", "ui", "kit", $"tab_{state}.png"));
            var inset = GameMenuLayout.TabIconInset;
            if (ButtonLayoutTests.FirstOffFace(image, inset, inset, UIMetrics.IconSmall, UIMetrics.IconSmall) is { } icon)
            {
                problems.Add($"kit/tab_{state}：图标那一格的 {icon} 不是页签面的颜色");
            }

            if (ButtonLayoutTests.FirstOffFace(image, inset, GameMenuLayout.SubTabTextTop, image.Width - (2 * inset),
                    UIMetrics.LineHeight) is { } text)
            {
                problems.Add($"kit/tab_{state}：子页签那一行字的 {text} 不是页签面的颜色");
            }
        }

        Assert.Empty(problems);
    }

    [Fact]
    public void 第一个顶层页签在外框那个角之后再空一像素()
    {
        // 页签那一排压在外框顶边上，离左边比外框那个角近，第一个页签就压在角上。作者重画外框、角变了，这条先红。
        var frame = UIArtManifest.Find("kit", "frame_thick_dark");

        Assert.Equal(GameMenuLayout.TabRowInsetX, frame.Nine!.Value.Left + 1);
    }

    [Fact]
    public void 游戏菜单每个页签与每一页在文本表里都有名字()
    {
        // 缺了在画面上显成缺文本的占位，看得见；这条让「加了一页、忘了给它起名」在测试里就红。
        var text = File.ReadAllText(Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json"));
        var keys = GameMenu.Tabs.Select(t => $"\"ui.game_menu.tab.{t.Id}\"")
            .Concat(GameMenu.Pages.Select(p => $"\"ui.game_menu.page.{p.Id}\""));

        var missing = keys.Where(k => !text.Contains(k, StringComparison.Ordinal)).ToList();

        Assert.Empty(missing);
    }

    [Fact]
    public void 游戏菜单子页拼错时抛而不是静默判成不可用()
    {
        // 静默判成不可用会让「拼错 id」和「这里确实不可用」长得一模一样。
        Assert.Throws<KeyNotFoundException>(() => GameMenu.PageById("assgin"));
    }

    [Fact]
    public void 排版栅格与基础单位和逻辑分辨率都对得上()
    {
        Assert.Equal(0, UIMetrics.BaseUnit % UIMetrics.Grid);      // 栅格整除基础单位
        Assert.Equal(0, UIMetrics.BaseWidth % UIMetrics.Grid);     // 横向不出现半格
        Assert.Equal(0, UIMetrics.BaseHeight % UIMetrics.Grid);    // 纵向同上
        Assert.Equal(0, UIMetrics.SafeMargin % UIMetrics.Grid);    // 安全边距是整数格
    }

    [Fact]
    public void 格子是小图标两侧各加一个格内边距()
    {
        // 格内边距是一像素描边加两像素留白，图标放在 (格内边距, 格内边距)。作者画的格子照这个数，
        // 有人把格子改成一个写死的数、或改了小图标而格子不跟，这条就红。
        Assert.Equal(UIMetrics.CellOutline + UIMetrics.CellPadding, UIMetrics.CellInset);
        Assert.Equal(UIMetrics.IconSmall + (UIMetrics.CellInset * 2), UIMetrics.Cell);
    }

    [Fact]
    public void 迷你档就是一个排版栅格()
    {
        // 迷你记号落在栅格上，摆进任何界面都不出半格。改栅格而迷你不跟，这条就红。
        Assert.Equal(UIMetrics.Grid, UIMetrics.Mini);
    }

    [Fact]
    public void 行高与字号的关系保持整数且面板装得下一行文字()
    {
        Assert.Equal(0, UIMetrics.LineHeight % 2);
        Assert.True(UIMetrics.LineHeight > UIMetrics.FontSize);

        // 1px 边框 + 内边距 + 一行文字 + 内边距 + 1px 边框，必须塞进 24px 高的面板。
        var needed = 1 + UIMetrics.PanelPadding + UIMetrics.FontSize
                     + UIMetrics.PanelPadding + 1;
        Assert.True(needed <= 24, $"一行文字连边框共占 {needed}px，超过 24px 的面板高度");
    }

    [Fact]
    public void 满宽汉字数是下限而不是定值()
    {
        // aspect="expand" 下逻辑宽度会随窗口宽高比撑开，所以这个数只能当地板用。
        Assert.Equal((640 - 8 * 2) / 12, UIMetrics.MaxFullWidthChars);
        Assert.True(UIMetrics.MaxFullWidthChars >= 50);
    }
}
