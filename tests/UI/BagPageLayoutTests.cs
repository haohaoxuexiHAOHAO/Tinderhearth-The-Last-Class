using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Config;
using Tinderhearth.Rules.Tests.Progression;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>游戏菜单里背包那一页怎么排：格子框挨着格子框、随身栏那一排占整行、大东西那一块多大、图放在哪、整页放不放得进内容区。</summary>
/// <remarks>
/// 放不下不报错：格子那一片会顶出内容区、压到外框上，或者最后一行被截掉，而那只在背包升到那一级之后才看得到。
/// 所以按配置里每一级的网格各判一次，不等玩家升级。
/// </remarks>
public class BagPageLayoutTests
{
    private static GameConfig ShippedConfig()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "config", "game.json");
        return GameConfig.Parse(File.ReadAllText(path));
    }

    [Fact]
    public void 格子框挨着格子框_那一片多大只由几格算出来()
    {
        Assert.Equal(6 * UIMetrics.Cell, BagPageLayout.GridWidth(6));
        Assert.Equal(UIMetrics.Cell, BagPageLayout.GridHeight(1));
        Assert.Equal(BagPageLayout.GridWidth(6) + (2 * BagPageLayout.FramePadding), BagPageLayout.FrameWidth(6));
        Assert.Equal(new PixelPoint(2 * UIMetrics.Cell, 3 * UIMetrics.Cell), BagPageLayout.CellOrigin(2, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => BagPageLayout.GridWidth(0));
    }

    [Fact]
    public void 随身栏那几格不够一行也占一整行_网格从下一行开始()
    {
        Assert.Equal(1, BagPageLayout.CarryRows(6, 6));
        Assert.Equal(1, BagPageLayout.CarryRows(4, 6));
        Assert.Equal(2, BagPageLayout.CarryRows(7, 6));
        Assert.Equal(0, BagPageLayout.CarryRows(0, 6));
        Assert.Equal(1 + 3, BagPageLayout.PageRows(3, 6, 6));
    }

    [Fact]
    public void 大东西那一块是几张格子框那么大_图照占地的大小放在正中()
    {
        Assert.Equal(new PixelSize(2 * UIMetrics.Cell, 2 * UIMetrics.Cell), BagPageLayout.BlockSize(2, 2));
        Assert.Equal(new PixelSize(2 * UIMetrics.BaseUnit, 2 * UIMetrics.BaseUnit), BagPageLayout.PictureSize(2, 2));
        Assert.Equal(new PixelPoint(UIMetrics.CellInset, UIMetrics.CellInset), BagPageLayout.PictureOffset(1, 1));

        var block = BagPageLayout.BlockSize(1, 3);
        var picture = BagPageLayout.PictureSize(1, 3);
        var at = BagPageLayout.PictureOffset(1, 3);
        Assert.Equal(block.Width - picture.Width, 2 * at.X);
        Assert.Equal(block.Height - picture.Height, 2 * at.Y);
    }

    [Fact]
    public void 一格那一块上的预览正好是当前操作格那张件的原尺寸()
    {
        // 那张件比一格地大一圈；1 格那一块上不拉，大的那几块按九宫格拉开。
        var previewSide = UIMetrics.Cell - (2 * BagPageLayout.PreviewInset);
        Assert.Equal(WorldUILayout.CellCursorSide(UIMetrics.BaseUnit), previewSide);
    }

    /// <summary>页照各级里最宽、最高的那个画：格子那一片放进厚框，厚框与右边那一列并排放进游戏菜单的内容区。</summary>
    [Fact]
    public void 背包页照各级里最大的那个画_放得进游戏菜单的内容区()
    {
        var bounds = ShippedConfig().BackpackGridBounds;
        var rows = BagPageLayout.PageRows(bounds.Height, CarrySlotBar.SlotCount, bounds.Width);

        Assert.True(BagPageLayout.FrameHeightNeeded(rows) <= BagPageLayout.BodyHeight,
            $"背包 {bounds} 的格子那一片连厚框要 {BagPageLayout.FrameHeightNeeded(rows)} 高，按钮那一行下面只有 {BagPageLayout.BodyHeight}");
        Assert.Equal(
            GameMenuLayout.ContentWidth,
            BagPageLayout.FrameWidth(bounds.Width) + BagPageLayout.GroupGap + BagPageLayout.DetailWidth(bounds.Width));
        Assert.True(BagPageLayout.DetailBodyWidth(bounds.Width) >= UIMetrics.FontSize,
            $"背包 {bounds} 那一圈厚框宽到右边那一列一个字都放不下");
        Assert.True(BagPageLayout.DetailBodyLines >= 1);
    }

    /// <summary>筛选的下拉框按下去，列表排在顶上那一行下面：工程里那几档全列出来，也不压出游戏菜单的内容区。</summary>
    [Fact]
    public void 筛选下拉框列出工程里的每一档也放得进内容区()
    {
        var items = ShippedItems.Load();
        var rows = Math.Max(BagControls.CategoryChoices(items).Count, BagControls.QualityChoices(items).Count);
        var bottom = BagPageLayout.ToolbarHeight + DropdownLayout.ListGap + DropdownLayout.ListHeight(rows);

        Assert.True(bottom <= GameMenuLayout.ContentHeight,
            $"最长的那个下拉框列 {rows} 行，底边落在内容区往下 {bottom}，内容区只有 {GameMenuLayout.ContentHeight} 高");
    }

    /// <summary>随身栏那一排画在网格上面：哪一级比它窄，它在那一级就要多占一行，画出来的锁与格子就对不上。</summary>
    [Fact]
    public void 每一级都不比随身栏那一排窄()
    {
        var config = ShippedConfig();
        var pageRows = BagPageLayout.CarryRows(CarrySlotBar.SlotCount, config.BackpackGridBounds.Width);

        Assert.All(config.BackpackGridByLevel, grid =>
            Assert.Equal(pageRows, BagPageLayout.CarryRows(CarrySlotBar.SlotCount, grid.Width)));
    }

    /// <summary>右边那一列：一行字不超过 40 个汉字，放字那一块的高是一行的整数倍，头上放得下两格高的东西那一格。</summary>
    [Fact]
    public void 右边那一列的字照排版的硬数()
    {
        var bounds = ShippedConfig().BackpackGridBounds;

        Assert.True(BagPageLayout.DetailBodyWidth(bounds.Width) <= 40 * UIMetrics.FontSize);
        Assert.True(BagPageLayout.DetailHeaderHeight + BagPageLayout.GroupGap
            + (BagPageLayout.DetailBodyLines * LineScroll.LineStep) <= BagPageLayout.BodyHeight);
        Assert.True(BagPageLayout.DetailIconSize(2, 2).Height <= BagPageLayout.DetailHeaderHeight);
    }

    [Fact]
    public void 头上那一格一格大的就是作者画的那张_大东西两边照旧各加一圈()
    {
        var piece = UIArtManifest.Find("kit", "icon_frame").Size;
        Assert.Equal(piece, BagPageLayout.DetailIconSize(1, 1));

        var big = BagPageLayout.DetailIconSize(2, 2);
        var picture = BagPageLayout.PictureSize(2, 2);
        Assert.Equal(picture.Width + (piece.Width - UIMetrics.IconSmall), big.Width);
        Assert.Equal(picture.Height + (piece.Height - UIMetrics.IconSmall), big.Height);
    }

    /// <summary>锁着的：这一级还没开的格，与随身栏那一排右边空出来的那几格；随身栏那几格与这一级的格子都不锁。</summary>
    [Fact]
    public void 锁着的是页上除了随身栏与这一级网格的那些格()
    {
        // 页 4 列：随身栏 3 格占第一行左边三格，这一级 3×1，页照 4×2 画，所以页上 1 + 2 行。
        var locked = BagPageLayout.LockedCells(4, 3, 3, new GridSize(3, 1));

        Assert.Equal(
            [(3, 0), (3, 1), (0, 2), (1, 2), (2, 2), (3, 2)],
            locked);
        Assert.Equal((4 * 3) - 3 - (3 * 1), locked.Count);
    }

    [Fact]
    public void 这一级比随身栏那一排窄或比页大_画不出来_当场报()
    {
        Assert.Throws<ArgumentException>(() => BagPageLayout.LockedCells(6, 3, 6, new GridSize(4, 2)));
        Assert.Throws<ArgumentException>(() => BagPageLayout.LockedCells(6, 3, 6, new GridSize(6, 3)));
    }
}
