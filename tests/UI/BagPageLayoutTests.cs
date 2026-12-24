using System.Globalization;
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
        Assert.Equal(new PixelPoint(2 * UIMetrics.Cell, 3 * UIMetrics.Cell), BagPageLayout.CellOrigin(2, 3, carryRows: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => BagPageLayout.GridWidth(0));
    }

    [Fact]
    public void 随身栏那一排占一整行_比网格宽也不折行_网格从下一行开始()
    {
        Assert.Equal(1, BagPageLayout.CarryRows(4));
        Assert.Equal(1, BagPageLayout.CarryRows(8));
        Assert.Equal(0, BagPageLayout.CarryRows(0));
        Assert.Equal(1 + 3, BagPageLayout.PageRows(3, 8));

        // 页照宽的那个排：网格比随身栏那一排宽时照网格，窄时照随身栏那一排。
        Assert.Equal(12, BagPageLayout.PageColumns(12, 8));
        Assert.Equal(8, BagPageLayout.PageColumns(6, 8));
        Assert.Equal(6, BagPageLayout.PageColumns(6, 0));
    }

    /// <summary>随身栏那一排单独一行：与网格之间隔一段，那一段不算一行。</summary>
    [Fact]
    public void 随身栏那一排单独一行_与网格隔开()
    {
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

    /// <summary>页照各级里最宽、最高的那个画：格子那一片放进底板，底板与右边那一列并排放进游戏菜单的内容区。</summary>
    [Fact]
    public void 背包页照各级里最大的那个画_放得进游戏菜单的内容区()
    {
        var bounds = ShippedConfig().BackpackGridBounds;
        var columns = BagPageLayout.PageColumns(bounds.Width, CarrySlotBar.SlotCount);
        var rows = BagPageLayout.PageRows(bounds.Height, CarrySlotBar.SlotCount);
        var needed = BagPageLayout.FrameHeightNeeded(rows, BagPageLayout.CarryRows(CarrySlotBar.SlotCount));

        Assert.True(needed <= BagPageLayout.BodyHeight,
            $"背包 {bounds} 的格子那一片连随身栏、空当与底板边距要 {needed} 高，按钮那一行下面只有 {BagPageLayout.BodyHeight}");
        Assert.Equal(
            GameMenuLayout.ContentWidth,
            BagPageLayout.FrameWidth(columns) + BagPageLayout.GroupGap + BagPageLayout.DetailWidth(columns));
        Assert.True(BagPageLayout.DetailBodyWidth(columns) >= UIMetrics.FontSize,
            $"背包 {bounds} 那一块底板宽到右边那一列一个字都放不下");
        Assert.True(BagPageLayout.DetailBodyLines >= 1);
    }

    /// <summary>随身栏那一排在每一级都是一行：比这一级的网格宽也不折行，页上画的锁与格子对得上。</summary>
    [Fact]
    public void 每一级都画得出_随身栏那一排比网格宽也是一行()
    {
        var config = ShippedConfig();
        var bounds = config.BackpackGridBounds;
        var columns = BagPageLayout.PageColumns(bounds.Width, CarrySlotBar.SlotCount);
        var rows = BagPageLayout.PageRows(bounds.Height, CarrySlotBar.SlotCount);

        Assert.All(config.BackpackGridByLevel, grid => Assert.Equal(
            (columns * bounds.Height) - (grid.Width * grid.Height),
            BagPageLayout.LockedCells(columns, rows, CarrySlotBar.SlotCount, grid).Count));
    }

    /// <summary>格子各态（作者画的 grid1、悬停、拿起来、暂时用不了）里放图的那一块都落在格子面上，图不压到描边。</summary>
    [Fact]
    public void 格子各态里放图的那一块都落在格子面上()
    {
        var problems = new List<string>();
        foreach (var name in new[] { "slot_normal", "slot_focus", "slot_held", "slot_disabled" })
        {
            var image = PngPixels.Read(Path.Combine(RepoFiles.Root(), "assets", "self-drawn", "ui", "kit", $"{name}.png"));
            if (ButtonLayoutTests.FirstOffFace(image, UIMetrics.CellInset, UIMetrics.CellInset, UIMetrics.IconSmall,
                    UIMetrics.IconSmall) is { } at)
            {
                problems.Add($"kit/{name}：放图那一块的 {at} 不是格子面的颜色");
            }
        }

        Assert.Empty(problems);
    }

    /// <summary>右边那一列：一行字不超过 40 个汉字，头上三行与下面那一块放得进，放字那一块的高是一行的整数倍。</summary>
    [Fact]
    public void 右边那一列的字照排版的硬数()
    {
        var bounds = ShippedConfig().BackpackGridBounds;

        Assert.True(BagPageLayout.DetailBodyWidth(bounds.Width) <= 40 * UIMetrics.FontSize);
        Assert.True(BagPageLayout.DetailHeaderHeight + BagPageLayout.GroupGap
            + (BagPageLayout.DetailBodyLines * LineScroll.LineStep) <= BagPageLayout.BodyHeight);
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
    public void 这一级比随身栏那一排窄_照样画得出来()
    {
        // 页 8 列：随身栏 8 格占第一行，这一级 6×1，网格照 8×2 画。
        var locked = BagPageLayout.LockedCells(8, 3, 8, new GridSize(6, 1));

        Assert.Equal((8 * 2) - (6 * 1), locked.Count);
        Assert.DoesNotContain(locked, cell => cell.Row == 0);
    }

    [Fact]
    public void 随身栏那一排比页宽或这一级比页大_画不出来_当场报()
    {
        Assert.Throws<ArgumentException>(() => BagPageLayout.LockedCells(6, 3, 7, new GridSize(6, 2)));
        Assert.Throws<ArgumentException>(() => BagPageLayout.LockedCells(6, 3, 6, new GridSize(6, 3)));
    }

    // ── 几颗星 ──────────────────────────────────────────────────────

    /// <summary>小星的填充与线稿是一样大的两张，叠在同一处画：作者重画一张，另一张也得一样大。</summary>
    [Fact]
    public void 小星的填充与线稿一样大()
    {
        Assert.Equal(UIArtManifest.Find("kit", "star_line").Size, BagPageLayout.StarSize);
    }

    /// <summary>
    /// 一格右上角那个星记：星数贴右上角、字形对齐图标那一格的角，小星挨在星数左边、叠掉一列描边。
    /// 工程里最少到最多那几颗星都不出那一格，也碰不到最下面那一行件数。
    /// </summary>
    [Fact]
    public void 星记贴在一格的右上角_几颗星都不出格子_不碰件数()
    {
        var stars = ShippedItems.Load().Stars;
        var block = BagPageLayout.BlockSize(1, 1).Width;
        var countTop = UIMetrics.Cell - HudLayout.CellCornerInset - MiniFont.CellHeight;

        foreach (var count in Enumerable.Range(stars.MinStars, stars.MaxStars - stars.MinStars + 1))
        {
            var digits = BagPageLayout.CellStarDigitsAt(block, count);
            var star = BagPageLayout.CellStarAt(block, count);

            Assert.Equal(block - HudLayout.CellCornerInset, digits.X + MiniFont.WidthOf(BagPageLayout.StarDigits(count)));
            Assert.Equal(HudLayout.CellCornerInset, digits.Y);
            Assert.Equal((digits.X - BagPageLayout.StarSize.Width + MiniFont.Outline, digits.Y), (star.X, star.Y));
            Assert.True(star.X >= HudLayout.CellCornerInset, $"{count} 星：小星出了格子左边");
            Assert.True(
                star.Y + BagPageLayout.StarSize.Height <= countTop && digits.Y + MiniFont.CellHeight <= countTop,
                $"{count} 星：星记压到了最下面那一行件数上");
        }
    }

    /// <summary>随身栏那一格左上角写着格号：一位数的星数挨不着最长的那个格号。</summary>
    [Fact]
    public void 一位数的星数挨不着随身栏的格号()
    {
        var numberRight = HudLayout.CellCornerInset
            + MiniFont.WidthOf(CarrySlotBar.SlotCount.ToString(CultureInfo.InvariantCulture));

        foreach (var count in Enumerable.Range(1, 9))
        {
            Assert.True(BagPageLayout.CellStarAt(UIMetrics.Cell, count).X >= numberRight, $"{count} 星：小星压着格号");
        }
    }

    /// <summary>
    /// 右边那一列画星那一行：工程里最多那几颗星排成一行，放得进背包页、订货页与收购页那一列；星竖着在那一行正中，
    /// 两颗之间空着，尖不连成一串。
    /// </summary>
    [Fact]
    public void 最多那几颗星排成一行_放得进三页右边那一列()
    {
        var width = BagPageLayout.DetailStarsWidth(ShippedItems.Load().Stars.MaxStars);
        var bounds = ShippedConfig().BackpackGridBounds;

        Assert.True(width <= BagPageLayout.DetailWidth(BagPageLayout.PageColumns(bounds.Width, CarrySlotBar.SlotCount)));
        Assert.True(width <= OrderPageLayout.DetailWidth);
        Assert.True(width <= SellPageLayout.DetailMinWidth);
        Assert.Equal(new PixelPoint(0, (UIMetrics.LineHeight - BagPageLayout.StarSize.Height) / 2), BagPageLayout.DetailStarAt(0));
        Assert.Equal(BagPageLayout.StarSize.Width + BagPageLayout.DetailStarGap, BagPageLayout.DetailStarAt(1).X);
        Assert.True(BagPageLayout.DetailStarGap >= 1);
    }
}
