using System.Globalization;
using Tinderhearth.Rules.Foundation.Config;

namespace Tinderhearth.Rules.UI;

/// <summary>
/// 游戏菜单里背包那一页怎么排：顶上一行按钮，下面左边底板上几行几列、每一块多大、图放在哪，右边那一列写指着的那一样。
/// </summary>
/// <remarks>
/// 页上一格对着背包里一格。每格是一张格子框（<see cref="UIMetrics.Cell"/>），框里正中是一个基础单位的图；格子框挨着格子框、
/// 不留缝。占不止一格的东西，那几格并成一个大框（同一张格子框按九宫格拉开），图照占地的大小画、放在大框正中、不缩放
/// （设计仓 production/界面绘制约定.md 的「尺寸阶梯」一节）。全部用画好的件拼，代码照这几个数摆，不另画、也不靠目测调位置；
/// 配置里各级放不放得进游戏菜单的内容区，由测试判。
///
/// 页上先排随身栏那一排，再排网格，都从左到右、从上到下。随身栏那一排单独一行，与网格之间隔一组（<see cref="CarryGap"/>）：
/// 它是手上那几格，不是背包的一行，挨着画就读成了背包的第一行。它与网格左边对齐，背包升了级、网格变宽，它也不挪地方；
/// 比网格宽时也不折行，页照它排宽（<see cref="PageColumns"/>）。
/// 网格照背包各级里最宽、最高的那个画，这一级还没开的格子画成锁着的（<see cref="LockedCells"/>），升了级页面不变大小。
/// </remarks>
public static class BagPageLayout
{
    /// <summary>
    /// 格子底板（作者画的 inner-panel）的边到格子多远：「框的内边距」那一档，正好是那张底板的放置区域四周各 8。
    /// </summary>
    /// <remarks>
    /// 取「面板外框到里面的东西」那一档 16 的话，页签换成 21 高之后，最高一级的背包在游戏菜单的内容区里差 3 像素放不下
    /// （「放得进」那条测试判）。
    /// </remarks>
    public const int FramePadding = UIMetrics.Grid;

    /// <summary>品质星那一张件多大：填充（<c>kit/star_fill</c>）与线稿（<c>kit/star_line</c>）一样大，叠在一处画（测试判）。</summary>
    public static PixelSize StarSize { get; } = UIArtManifest.Find("kit", "star_fill").Size;

    /// <summary>
    /// 一块右上角写几颗星的那几个迷你字的左上角，相对那一块的左上角：右边与上边照件数那一套对齐格子角
    /// （<see cref="HudLayout.CellCornerInset"/>），字形对齐图标那一格的角。
    /// </summary>
    /// <remarks>
    /// 星记放在右上角，件数照旧在右下角、随身栏的格号在左上角：一格 22 宽，左下角放不下小星、星数与两位数的件数，
    /// 件数会盖住星数（工作区根 desc/文本展示规则.md 的「背包页」一节写的是左下角，设计仓台账 UI-40）。
    /// </remarks>
    /// <param name="blockWidth">那一块多宽，像素（<see cref="BlockSize"/>）。</param>
    /// <param name="stars">几颗星，至少 1。</param>
    public static PixelPoint CellStarDigitsAt(int blockWidth, int stars) =>
        new(blockWidth - HudLayout.CellCornerInset - MiniFont.WidthOf(StarDigits(stars)), HudLayout.CellCornerInset);

    /// <summary>那颗小星的左上角：挨在星数左边，叠掉星数那一格左边那一列描边，顶边与星数那一格齐。</summary>
    /// <param name="blockWidth">那一块多宽，像素。</param>
    /// <param name="stars">几颗星，至少 1。</param>
    public static PixelPoint CellStarAt(int blockWidth, int stars)
    {
        var digits = CellStarDigitsAt(blockWidth, stars);
        return new PixelPoint(digits.X - StarSize.Width + MiniFont.Outline, digits.Y);
    }

    /// <summary>星数写成哪几个迷你字。</summary>
    public static string StarDigits(int stars)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(stars, 1);
        return stars.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>右边那一列画星那一行，星与星之间空几像素：星的两个尖在那张件最左、最右那一列，挨着排就连成一串。</summary>
    public const int DetailStarGap = 1;

    /// <summary>那一行里第 <paramref name="index"/> 颗星（从 0 数）的左上角，相对那一行的左上角：从左往右排，竖着放在那一行正中。</summary>
    public static PixelPoint DetailStarAt(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        return new PixelPoint(index * (StarSize.Width + DetailStarGap), (UIMetrics.LineHeight - StarSize.Height) / 2);
    }

    /// <summary>那一行画 <paramref name="stars"/> 颗星有多宽：放得进右边那一列才画得下（测试判）。</summary>
    public static int DetailStarsWidth(int stars)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(stars, 1);
        return DetailStarAt(stars - 1).X + StarSize.Width;
    }

    /// <summary>
    /// 拿着一堆指着别处时，要占的那一块上画的预览离那一块的边多远：1 格那一块上正好是当前操作格那张件的原尺寸
    /// （它比一格地大一圈），大的那几块把它按九宫格拉开。
    /// </summary>
    public const int PreviewInset = (UIMetrics.Cell - (UIMetrics.BaseUnit + (WorldUILayout.CellCursorOutset * 2))) / 2;

    /// <summary>随身栏那一排占几行：有随身栏就是一整行，几格不够一行也占一整行，比网格宽也不折行。</summary>
    public static int CarryRows(int carryCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(carryCount);
        return carryCount > 0 ? 1 : 0;
    }

    /// <summary>页上几列：网格几格宽，随身栏那一排比它宽时照随身栏那一排。网格靠左，右边空着的那几列不画格子。</summary>
    /// <param name="gridColumns">网格几格宽：背包页上是各级里最宽的那一级，货物箱与收购页上是背包这一级。</param>
    /// <param name="carryCount">随身栏几格。</param>
    public static int PageColumns(int gridColumns, int carryCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(gridColumns, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(carryCount);
        return Math.Max(gridColumns, carryCount);
    }

    /// <summary>随身栏那一排与网格之间隔多远：两样东西，隔一组。</summary>
    public const int CarryGap = GroupGap;

    /// <summary>页上一共几行：随身栏那一行，加网格几格高。</summary>
    public static int PageRows(int gridHeight, int carryCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(gridHeight, 1);
        return CarryRows(carryCount) + gridHeight;
    }

    /// <summary>格子那一片多宽：一行 <paramref name="columns"/> 格（页上几列，见 <see cref="PageColumns"/>）。</summary>
    public static int GridWidth(int columns) => Span(columns, nameof(columns));

    /// <summary>几行格子挨着排多高：<paramref name="rows"/> 张格子框。</summary>
    public static int GridHeight(int rows) => Span(rows, nameof(rows));

    /// <summary>格子那一片多高：页上 <paramref name="rows"/> 行（见 <see cref="PageRows"/>），有随身栏那一排时加上它与网格之间那一段。</summary>
    /// <param name="rows">页上几行。</param>
    /// <param name="carryRows">其中随身栏占几行（<see cref="CarryRows"/>）。</param>
    public static int PageHeight(int rows, int carryRows) => GridHeight(rows) + (carryRows > 0 ? CarryGap : 0);

    /// <summary>底板多宽。底板多高不看格数：它铺满按钮那一行下面那一块（<see cref="BodyHeight"/>），格子那一片竖着放在正中。</summary>
    public static int FrameWidth(int columns) => GridWidth(columns) + (2 * FramePadding);

    /// <summary>格子那一片要的高，加上下两圈底板边距：放得进 <see cref="BodyHeight"/> 才画得下（测试判）。</summary>
    public static int FrameHeightNeeded(int rows, int carryRows) => PageHeight(rows, carryRows) + (2 * FramePadding);

    /// <summary>
    /// 页上第 <paramref name="column"/> 列、第 <paramref name="row"/> 行那一格的左上角，相对格子那一片的左上角：
    /// 网格那几行在随身栏那几行下面再隔 <see cref="CarryGap"/>。
    /// </summary>
    /// <param name="column">第几列，从 0 数。</param>
    /// <param name="row">第几行，从 0 数，随身栏那一行算在里面（<see cref="Tinderhearth.Rules.Economy.BagPage.PositionOf"/>）。</param>
    /// <param name="carryRows">随身栏占开头几行（<see cref="CarryRows"/>）。</param>
    public static PixelPoint CellOrigin(int column, int row, int carryRows)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfNegative(carryRows);
        var gap = carryRows > 0 && row >= carryRows ? CarryGap : 0;
        return new PixelPoint(column * UIMetrics.Cell, (row * UIMetrics.Cell) + gap);
    }

    /// <summary>宽 <paramref name="width"/>、高 <paramref name="height"/> 格的一块多大：几格就几张格子框那么大，挨着不留缝。</summary>
    public static PixelSize BlockSize(int width, int height) =>
        new(Span(width, nameof(width)), Span(height, nameof(height)));

    /// <summary>那一块里的图多大：占地乘基础单位，与图标核对同一个数（代码仓 rules/Economy/ItemIconCheck.cs）。</summary>
    public static PixelSize PictureSize(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        return new PixelSize(width * UIMetrics.BaseUnit, height * UIMetrics.BaseUnit);
    }

    /// <summary>那一块里的图离那一块左上角多远：放在正中。1 格那一块上就是图标在格子里的那个位置。</summary>
    public static PixelPoint PictureOffset(int width, int height)
    {
        var block = BlockSize(width, height);
        var picture = PictureSize(width, height);
        return new PixelPoint((block.Width - picture.Width) / 2, (block.Height - picture.Height) / 2);
    }

    /// <summary>带字的按钮多高，见 <see cref="ButtonLayout.Height"/>。</summary>
    public const int ButtonHeight = ButtonLayout.Height;

    /// <summary>两组之间隔多远：按钮那一行与下面之间，随身栏那一排与网格之间，底板与右边那一列之间。</summary>
    /// <remarks>设计仓 production/界面绘制约定.md 的「排版」一节：组内 4，两组之间 16，组内一定小于组与组之间。</remarks>
    public const int GroupGap = 2 * UIMetrics.Grid;

    /// <summary>顶上那一行多高：一键整理与丢弃排成一行。</summary>
    public const int ToolbarHeight = ButtonHeight;

    /// <summary>按钮那一行下面那一块多高：底板与右边那一列都这么高，铺到内容区底边。</summary>
    /// <remarks>
    /// 与代码仓 <c>src/UI/BagPageView.cs</c> 里的排法逐项对应：那边改了间距或多了一行，这里要跟着改，
    /// 否则「放得下」那几条测试判的就不是画出来的那一页。
    /// </remarks>
    public static int BodyHeight => GameMenuLayout.ContentHeight - ToolbarHeight - GroupGap;

    /// <summary>右边那一列多宽：内容区去掉底板与它们之间那一段。</summary>
    /// <param name="pageColumns">页上几列（<see cref="PageColumns"/>，网格取背包各级里最宽的那一级）。</param>
    public static int DetailWidth(int pageColumns) => GameMenuLayout.ContentWidth - FrameWidth(pageColumns) - GroupGap;

    /// <summary>右边那一列头上多高：名字、稀有度与类别、画星那一行，各一行。那一列不放图、不要框，件数看左边格子角上。</summary>
    public const int DetailHeaderHeight = 3 * UIMetrics.LineHeight;

    /// <summary>右边那一列下面那一块的字占多宽：右边留着细滚动条那一列。</summary>
    /// <param name="pageColumns">页上几列，同 <see cref="DetailWidth"/>。</param>
    public static int DetailBodyWidth(int pageColumns) => LineScroll.TextWidth(DetailWidth(pageColumns));

    /// <summary>下面那一块看得见几行：头上与它隔一组，高取一行的整数倍，放不下按整行滚。</summary>
    public static int DetailBodyLines => (BodyHeight - DetailHeaderHeight - GroupGap) / LineScroll.LineStep;

    /// <summary>
    /// 页上哪几格画成锁着的：网格照各级里最大的那个画，这一级还没开的格。随身栏那一行只画随身栏那几格，不画锁着的格子。
    /// 按行、每行从左到右排。
    /// </summary>
    /// <param name="pageColumns">页上几列（<see cref="PageColumns"/>）。</param>
    /// <param name="pageRows">页上几行：随身栏那一行，加各级里最高的那一级几格高（<see cref="PageRows"/>）。</param>
    /// <param name="carryCount">随身栏几格。</param>
    /// <param name="open">背包这一级的网格：在页上左上角，随身栏那一行下面。</param>
    /// <exception cref="ArgumentException">随身栏那一排比页宽，或者背包这一级比页大：页上画不下。</exception>
    public static IReadOnlyList<(int Column, int Row)> LockedCells(int pageColumns, int pageRows, int carryCount, GridSize open)
    {
        var carryRows = CarryRows(carryCount);
        if (carryCount > pageColumns)
        {
            throw new ArgumentException(
                $"随身栏那 {carryCount} 格比页上 {pageColumns} 列宽：页的列数照 {nameof(PageColumns)} 取", nameof(carryCount));
        }

        if (open.Width > pageColumns || carryRows + open.Height > pageRows)
        {
            throw new ArgumentException($"背包这一级 {open} 比页上画的 {pageColumns} 列、{pageRows} 行还大", nameof(open));
        }

        var locked = new List<(int Column, int Row)>();
        for (var row = carryRows; row < pageRows; row++)
        {
            for (var column = 0; column < pageColumns; column++)
            {
                if (column >= open.Width || row - carryRows >= open.Height)
                {
                    locked.Add((column, row));
                }
            }
        }

        return locked;
    }

    /// <summary>丢之前那一问一行放几个全宽字：问句里有名称、品质与件数，放不下就折行。</summary>
    public const int ConfirmLineChars = 20;

    /// <summary>那一问的框多宽：一行字加两边的框内边距（与游戏菜单外框同一档）。</summary>
    public const int ConfirmWidth = (ConfirmLineChars * UIMetrics.FontSize) + (2 * GameMenuLayout.FramePadding);

    /// <summary>几格排成一行或一列有多长：每格一张格子框，挨着不留缝。</summary>
    private static int Span(int cells, string name)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(cells, 1, name);
        return cells * UIMetrics.Cell;
    }
}
