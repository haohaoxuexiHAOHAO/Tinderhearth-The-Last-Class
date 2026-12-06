using Tinderhearth.Rules.Foundation.Config;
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
        Assert.Equal(new PixelPoint(2 * UIMetrics.Cell, 3 * UIMetrics.Cell), BagPageLayout.CellOrigin(2, 3, carryRows: 0));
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

    /// <summary>随身栏那一排单独一行：比网格窄时居中，与网格之间隔一段，那一段不算一行。</summary>
    [Fact]
    public void 随身栏那一排居中_与网格隔开()
    {
        Assert.Equal(0, BagPageLayout.CarryOffset(6, 6));
        Assert.Equal(3, BagPageLayout.CarryOffset(6, 12));
        Assert.Equal(1, BagPageLayout.CarryOffset(6, 8));
        Assert.Equal(0, BagPageLayout.CarryOffset(7, 6));

        // 随身栏那一行贴着格子那一片的上边，网格那几行往下多隔一段。
        Assert.Equal(new PixelPoint(UIMetrics.Cell, 0), BagPageLayout.CellOrigin(1, 0, carryRows: 1));
        Assert.Equal(
            new PixelPoint(UIMetrics.Cell, UIMetrics.Cell + BagPageLayout.CarryGap), BagPageLayout.CellOrigin(1, 1, carryRows: 1));
        Assert.Equal(BagPageLayout.GridHeight(4) + BagPageLayout.CarryGap, BagPageLayout.PageHeight(4, carryRows: 1));
        Assert.Equal(BagPageLayout.GridHeight(4), BagPageLayout.PageHeight(4, carryRows: 0));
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
        var carryRows = BagPageLayout.CarryRows(CarrySlotBar.SlotCount, bounds.Width);
        var needed = BagPageLayout.FrameHeightNeeded(rows, carryRows);

        Assert.True(needed <= BagPageLayout.BodyHeight,
            $"背包 {bounds} 的格子那一片连随身栏、空当与厚框要 {needed} 高，按钮那一行下面只有 {BagPageLayout.BodyHeight}");
        Assert.Equal(
            GameMenuLayout.ContentWidth,
            BagPageLayout.FrameWidth(bounds.Width) + BagPageLayout.GroupGap + BagPageLayout.DetailWidth(bounds.Width));
        Assert.True(BagPageLayout.DetailBodyWidth(bounds.Width) >= UIMetrics.FontSize,
            $"背包 {bounds} 那一圈厚框宽到右边那一列一个字都放不下");
        Assert.True(BagPageLayout.DetailBodyLines >= 1);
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

    /// <summary>锁着的只在网格那几行：这一级还没开的格。随身栏那一行只画随身栏那几格，它旁边空着、不画锁。</summary>
    [Fact]
    public void 锁着的是网格那几行里这一级还没开的格()
    {
        // 页 4 列：随身栏 3 格占第一行，这一级 3×1，网格照 4×2 画，所以页上 1 + 2 行。
        var locked = BagPageLayout.LockedCells(4, 3, 3, new GridSize(3, 1));

        Assert.Equal(
            [(3, 1), (0, 2), (1, 2), (2, 2), (3, 2)],
            locked);
        Assert.Equal((4 * 2) - (3 * 1), locked.Count);
    }

    [Fact]
    public void 这一级比随身栏那一排窄或比页大_画不出来_当场报()
    {
        Assert.Throws<ArgumentException>(() => BagPageLayout.LockedCells(6, 3, 6, new GridSize(4, 2)));
        Assert.Throws<ArgumentException>(() => BagPageLayout.LockedCells(6, 3, 6, new GridSize(6, 3)));
    }
}
