using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 界面的端到端验证：走整条链路，确认各条规则合起来仍然成立，不是各自单测通过但组合失效。
/// </summary>
/// <remarks>
/// 只测到规则层。节点摆放、实际渲染、窗口缩放这些引擎层的事由作者实机看，这里测的是规则层的
/// 合约能不能撑起那条链路。
///
/// 风格照 <see cref="HudTests"/> 和 <see cref="UISkeletonTests"/>：钉住关系、拿坏值反证、
/// 检查边界钳制，不含任何玩法数值。
/// </remarks>
public class E2ETests
{
    // ── 测试固件 ────────────────────────────────────────────────────
    private static readonly UISurface Backpack =
        new("backpack", UILayer.Panel, SurfaceKind.Carried);

    private static readonly UISurface GameMenu_ = GameMenu.Surface;

    private static readonly UISurface Confirm =
        new("confirm", UILayer.Dialog, SurfaceKind.View);

    // ── 主路径：完整链路 ────────────────────────────────────────────
    [Fact]
    public void 主路径_背包打开后游戏菜单可叠加导航栈并逐层返回()
    {
        // 打开背包（世界暂停），再开游戏菜单
        var nav = new NavigationStack();

        nav.Push(Backpack);
        Assert.True(nav.WorldShouldPause);     // 弹界面接管输入就暂停世界，这是设计定的

        nav.Push(GameMenu_);
        Assert.Equal(2, nav.Depth);
        Assert.True(nav.WorldShouldPause);     // 叠一层仍然暂停

        // 逐层返回
        Assert.True(nav.HandleBack());         // 关游戏菜单
        Assert.Equal(Backpack, nav.Top);

        Assert.True(nav.HandleBack());         // 关背包
        Assert.Null(nav.Top);                  // 回到 HUD 态
        Assert.Equal(0, nav.Depth);
    }

    [Fact]
    public void 主路径_弹窗叠在背包上关闭弹窗后回到背包()
    {
        var nav = new NavigationStack();
        nav.Push(Backpack);
        nav.Push(Confirm);

        Assert.True(nav.WorldShouldPause);
        Assert.Equal(2, nav.Depth);

        nav.Pop();                             // 关弹窗
        Assert.True(nav.WorldShouldPause);     // 底下还有背包，不许恢复
        Assert.Equal(Backpack, nav.Top);

        nav.Pop();
        Assert.Null(nav.Top);
        Assert.False(nav.WorldShouldPause);     // 全关才恢复
    }

    [Fact]
    public void 主路径_关卡里游戏菜单灰着的只有操作类而不显示的只有关卡里没有的页()
    {
        // 关卡里打开游戏菜单：每一页按用途分类各判各的，三种显示各对一条判据，互不串
        var pages = GameMenu.Pages.ToList();
        List<GameMenuPage> In(GameMenuPageState state) =>
            [.. pages.Where(p => p.StateIn(UIContext.Level) == state)];

        Assert.NotEmpty(In(GameMenuPageState.Disabled));
        Assert.All(In(GameMenuPageState.Disabled), p => Assert.Equal(SurfaceKind.Manage, p.Kind));
        Assert.All(In(GameMenuPageState.Available), p => Assert.NotEqual(SurfaceKind.Manage, p.Kind));
        Assert.All(In(GameMenuPageState.Hidden), p => Assert.False(p.ExistsInLevel));
        Assert.Contains(In(GameMenuPageState.Hidden), p => p.Id == "storage");

        // 能打开的顶层页签落得到一页，而且那一页就在它自己下面
        foreach (var tab in GameMenu.Tabs.Where(t => t.StateIn(UIContext.Level) == GameMenuPageState.Available))
        {
            var landing = tab.LandingIn(UIContext.Level);
            Assert.NotNull(landing);
            Assert.Contains(landing, tab.Pages);
            Assert.Equal(GameMenuPageState.Available, landing.StateIn(UIContext.Level));
        }
    }

    [Fact]
    public void 主路径_HUD不压角色可读区且留着一条贯通两端的横带()
    {
        // 两条判据合起来验一次：相机跟着人走，人可能出现的那块不许压；横着那一整条也不许被切断
        Assert.Empty(HudLayout.BlocksOverActorBand(UIMetrics.BaseWidth, UIMetrics.BaseHeight));

        var band = HudLayout.ClearBand(UIMetrics.BaseWidth, UIMetrics.BaseHeight);
        Assert.Equal(UIMetrics.BaseWidth, band.Width);    // 贯通两端
        Assert.True(band.Height > 0, "可读横带被切断了");
    }

    [Fact]
    public void 主路径_HUD与世界空间层都落在正确的UILayer层级()
    {
        // 层级约束是全部 UI 条目的基础；合起来验一次
        Assert.True(UILayer.World < UILayer.WorldSpace);
        Assert.True(UILayer.WorldSpace < UILayer.Hud);
        Assert.True(UILayer.Hud < UILayer.Panel);
        Assert.True(UILayer.Panel < UILayer.Dialog);
        Assert.True(UILayer.Dialog < UILayer.Curtain);

        // 背包在 Panel 层，弹窗在 Dialog 层，确认弹窗永远在背包之上
        Assert.True(Backpack.Layer < Confirm.Layer);
    }

    // ── 失败路径：导航栈空时按返回 ─────────────────────────────────
    [Fact]
    public void 失败路径_导航栈空时按返回键不吞输入且栈仍为空()
    {
        var nav = new NavigationStack();
        Assert.False(nav.HandleBack());    // 不吞，返回 false 交给上层（通常是暂停菜单）
        Assert.Equal(0, nav.Depth);
        Assert.Null(nav.Top);
    }

    [Fact]
    public void 失败路径_关闭不在栈中的层不崩溃且返回false()
    {
        var nav = new NavigationStack();
        nav.Push(Backpack);
        Assert.False(nav.Close(Confirm));  // Confirm 没压进去，Close 返回 false 而不抛
        Assert.Equal(1, nav.Depth);
    }

    // ── 失败路径：窗口尺寸小于逻辑分辨率 ──────────────────────────
    [Fact]
    public void 失败路径_窗口小于逻辑分辨率时布局不抛()
    {
        // 小窗口下块可能跑出屏幕，但不该崩溃 ——
        // 如果这里抛了，小窗口下的 HUD 排版就会整块失效
        const int tiny = 320;
        const int tinyH = 180;

        // 每一块都算出来了，即使坐标可能超界
        Assert.Equal(HudLayout.Blocks.Count, HudLayout.RectsOf(tiny, tinyH).Count);
    }

    [Fact]
    public void 失败路径_宽屏拉伸时左锚点块不动右锚点块跟着走()
    {
        // aspect="expand" 的实际效果：左锚 X 不变、右锚 X 随宽度增加
        const int wide = 649;
        var delta = wide - UIMetrics.BaseWidth;

        foreach (var block in HudLayout.Blocks)
        {
            var narrow    = HudLayout.RectOf(block, UIMetrics.BaseWidth, UIMetrics.BaseHeight);
            var stretched = HudLayout.RectOf(block, wide, UIMetrics.BaseHeight);

            var xDelta = HudLayout.PlacementOf(block).Anchor switch
            {
                HudAnchor.TopLeft or HudAnchor.BottomLeft   => 0,
                HudAnchor.TopRight or HudAnchor.BottomRight => delta,
                HudAnchor.BottomCenter =>
                    HudLayout.CenteredX(wide, narrow.Width) - HudLayout.CenteredX(UIMetrics.BaseWidth, narrow.Width),
                _ => throw new InvalidOperationException(),
            };
            Assert.Equal(xDelta, stretched.X - narrow.X);
        }
    }

    [Fact]
    public void 失败路径_宽屏下占屏仍不超过上限()
    {
        const int wide = 649;
        var share = HudLayout.CoverageRatio(wide, UIMetrics.BaseHeight);
        Assert.True(share < HudTests.MaxCoverage, $"宽屏下 HUD 占屏 {share:P1}");
    }

    // ── 测试独立可重复：每个测试自己准备数据 ────────────────────────
    [Fact]
    public void 独立性_各测试之间不共享导航栈状态()
    {
        // 两个互相独立的栈 —— 证明这个类是值语义
        var navA = new NavigationStack();
        var navB = new NavigationStack();
        navA.Push(Backpack);

        Assert.Equal(1, navA.Depth);
        Assert.Equal(0, navB.Depth);    // A 的操作不影响 B
    }

    [Fact]
    public void 独立性_GameMenu标签页列表是只读的()
    {
        // 确保不同测试读到的是同一份定义：两级清单都改不动，没有哪条测试能把它改了留给下一条
        Assert.False(GameMenu.Tabs is IList<GameMenuTab> { IsReadOnly: false });
        Assert.All(GameMenu.Tabs, t => Assert.False(t.Pages is IList<GameMenuPage> { IsReadOnly: false }));
    }

    // ── 综合约束 ─────────────────────────────────────────────────────
    [Fact]
    public void 综合_世界空间UI几何与HUD几何都从UIMetrics推导无字面量()
    {
        // 两套量用同一套基础单位。这条把「引擎层不写数字字面量」的前提钉住
        Assert.Equal(UIMetrics.IconSmall, WorldUILayout.RingHeight);
        Assert.Equal(UIMetrics.IconLarge, WorldUILayout.HealthBarWidthOf(BodyTier.Medium));
        Assert.Equal(HudLayout.GaugeBarHeight, WorldUILayout.HealthBarHeight);
        Assert.Equal(UIMetrics.BaseUnit, WorldUILayout.DamageFloatDistancePx);
    }

    [Fact]
    public void 综合_整条链路在基准分辨率下占屏不超过上限()
    {
        var share = HudLayout.CoverageRatio(UIMetrics.BaseWidth, UIMetrics.BaseHeight);
        Assert.True(share < HudTests.MaxCoverage, $"HUD 占屏 {share:P1}");
    }
}
