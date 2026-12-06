using Tinderhearth.Rules.Foundation.Config;

namespace Tinderhearth.Rules.UI;

/// <summary>
/// 游戏菜单里背包那一页怎么排：顶上一行按钮，下面左边深色厚框里几行几列、每一块多大、图放在哪，右边那一列写指着的那一样。
/// </summary>
/// <remarks>
/// 页上一格对着背包里一格。每格是一张格子框（<see cref="UIMetrics.Cell"/>），框里正中是一个基础单位的图；格子框挨着格子框、
/// 不留缝。占不止一格的东西，那几格并成一个大框（同一张格子框按九宫格拉开），图照占地的大小画、放在大框正中、不缩放
/// （设计仓 production/界面绘制约定.md 的「尺寸阶梯」一节）。全部用画好的件拼，代码照这几个数摆，不另画、也不靠目测调位置；
/// 配置里各级放不放得进游戏菜单的内容区，由测试判。
///
/// 页上先排随身栏那一排，再排网格，都从左到右、从上到下。随身栏那一排单独一行，居中对着这一级的网格
/// （<see cref="CarryOffset"/>），与网格之间隔一组（<see cref="CarryGap"/>）：它是手上那几格，不是背包的一行，挨着画就读成了背包的第一行。
/// 网格照背包各级里最宽、最高的那个画，这一级还没开的格子画成锁着的（<see cref="LockedCells"/>），升了级页面不变大小。
/// </remarks>
public static class BagPageLayout
{
    /// <summary>深色厚框到格子多远。与游戏菜单外框同一档：那张厚框的圆角占得深，挨近了格子会压在角上。</summary>
    public const int FramePadding = GameMenuLayout.FramePadding;

    /// <summary>品质点落在一块的左下角，离那一块的边这么远：与 1 格那一块里图的左下角对齐。</summary>
    public const int PipInset = UIMetrics.CellInset;

    /// <summary>
    /// 拿着一堆指着别处时，要占的那一块上画的预览离那一块的边多远：1 格那一块上正好是当前操作格那张件的原尺寸
    /// （它比一格地大一圈），大的那几块把它按九宫格拉开。
    /// </summary>
    public const int PreviewInset = (UIMetrics.Cell - (UIMetrics.BaseUnit + (WorldUILayout.CellCursorOutset * 2))) / 2;

    /// <summary>随身栏那几格占几行：几格不够一行也占一整行。</summary>
    public static int CarryRows(int carryCount, int columns)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(carryCount);
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        return (carryCount + columns - 1) / columns;
    }

    /// <summary>随身栏那一排往右挪几列：比网格窄时居中，差的那几列两边各一半、单的那一列放右边；不比网格窄不挪。</summary>
    public static int CarryOffset(int carryCount, int columns)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(carryCount);
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        return carryCount < columns ? (columns - carryCount) / 2 : 0;
    }

    /// <summary>随身栏那一排与网格之间隔多远：两样东西，隔一组。</summary>
    public const int CarryGap = GroupGap;

    /// <summary>页上一共几行：随身栏那几行，加网格几格高。</summary>
    public static int PageRows(int gridHeight, int carryCount, int columns)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(gridHeight, 1);
        return CarryRows(carryCount, columns) + gridHeight;
    }

    /// <summary>格子那一片多宽：一行 <paramref name="columns"/> 格（背包网格几格宽）。</summary>
    public static int GridWidth(int columns) => Span(columns, nameof(columns));

    /// <summary>几行格子挨着排多高：<paramref name="rows"/> 张格子框。</summary>
    public static int GridHeight(int rows) => Span(rows, nameof(rows));

    /// <summary>格子那一片多高：页上 <paramref name="rows"/> 行（见 <see cref="PageRows"/>），有随身栏那一排时加上它与网格之间那一段。</summary>
    /// <param name="rows">页上几行。</param>
    /// <param name="carryRows">其中随身栏占几行（<see cref="CarryRows"/>）。</param>
    public static int PageHeight(int rows, int carryRows) => GridHeight(rows) + (carryRows > 0 ? CarryGap : 0);

    /// <summary>深色厚框多宽。厚框多高不看格数：它铺满按钮那一行下面那一块（<see cref="BodyHeight"/>），格子那一片竖着放在正中。</summary>
    public static int FrameWidth(int columns) => GridWidth(columns) + (2 * FramePadding);

    /// <summary>格子那一片要的高，加上下两圈厚框边距：放得进 <see cref="BodyHeight"/> 才画得下（测试判）。</summary>
    public static int FrameHeightNeeded(int rows, int carryRows) => PageHeight(rows, carryRows) + (2 * FramePadding);

    /// <summary>
    /// 页上第 <paramref name="column"/> 列、第 <paramref name="row"/> 行那一格的左上角，相对格子那一片的左上角：
    /// 网格那几行在随身栏那几行下面再隔 <see cref="CarryGap"/>。
    /// </summary>
    /// <param name="column">第几列，从 0 数。</param>
    /// <param name="row">第几行，从 0 数，随身栏那几行算在里面（<see cref="Tinderhearth.Rules.Economy.BagPage.PositionOf"/>）。</param>
    /// <param name="carryRows">随身栏占开头几行。</param>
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

    /// <summary>带字的按钮多高：一行字加上下的内容边距（像素主题里带字的按钮那一项取面板内边距）。</summary>
    public const int ButtonHeight = UIMetrics.LineHeight + (2 * UIMetrics.PanelPadding);

    /// <summary>两组之间隔多远：按钮那一行与下面之间，随身栏那一排与网格之间，厚框与右边那一列之间。</summary>
    /// <remarks>设计仓 production/界面绘制约定.md 的「排版」一节：组内 4，两组之间 16，组内一定小于组与组之间。</remarks>
    public const int GroupGap = 2 * UIMetrics.Grid;

    /// <summary>顶上那一行多高：一键整理与丢弃排成一行。</summary>
    public const int ToolbarHeight = ButtonHeight;

    /// <summary>按钮那一行下面那一块多高：厚框与右边那一列都这么高，铺到内容区底边。</summary>
    /// <remarks>
    /// 与代码仓 <c>src/UI/BagPageView.cs</c> 里的排法逐项对应：那边改了间距或多了一行，这里要跟着改，
    /// 否则「放得下」那几条测试判的就不是画出来的那一页。
    /// </remarks>
    public static int BodyHeight => GameMenuLayout.ContentHeight - ToolbarHeight - GroupGap;

    /// <summary>右边那一列多宽：内容区去掉厚框与它们之间那一段。</summary>
    /// <param name="pageColumns">页上几列：背包各级里最宽的那一级几格宽。</param>
    public static int DetailWidth(int pageColumns) => GameMenuLayout.ContentWidth - FrameWidth(pageColumns) - GroupGap;

    /// <summary>右边那一列头上那一格（作者画的 <c>kit/icon_frame</c>）比里面的图每一边宽多少：1 像素描边加 1 像素留白。</summary>
    public static int DetailIconInset =>
        (UIArtManifest.Find("kit", "icon_frame").Size.Width - UIMetrics.IconSmall) / 2;

    /// <summary>右边那一列头上那一格多大：图照占地的大小画，两边各加 <see cref="DetailIconInset"/>，大东西那一格照九宫格拉开。</summary>
    public static PixelSize DetailIconSize(int width, int height)
    {
        var picture = PictureSize(width, height);
        return new PixelSize(picture.Width + (2 * DetailIconInset), picture.Height + (2 * DetailIconInset));
    }

    /// <summary>头上那一格右下角写件数，离那一格的边多远：字形对齐图的右下角，描边那一圈落在留白里。</summary>
    public static int DetailCornerInset => DetailIconInset - MiniFont.Outline;

    /// <summary>右边那一列头上多高：名字、稀有度与类别、品质三行。图那一格在左边，两格高的东西也放得下（测试判）。</summary>
    public const int DetailHeaderHeight = 3 * UIMetrics.LineHeight;

    /// <summary>右边那一列下面那一块的字占多宽：右边留着细滚动条那一列。</summary>
    /// <param name="pageColumns">页上几列，同 <see cref="DetailWidth"/>。</param>
    public static int DetailBodyWidth(int pageColumns) => LineScroll.TextWidth(DetailWidth(pageColumns));

    /// <summary>下面那一块看得见几行：头上与它隔一组，高取一行的整数倍，放不下按整行滚。</summary>
    public static int DetailBodyLines => (BodyHeight - DetailHeaderHeight - GroupGap) / LineScroll.LineStep;

    /// <summary>
    /// 页上哪几格画成锁着的：网格照各级里最大的那个画，这一级还没开的格。随身栏那几行只画随身栏那几格，不画锁着的格子。
    /// 按行、每行从左到右排。
    /// </summary>
    /// <param name="pageColumns">页上几列：背包各级里最宽的那一级几格宽。</param>
    /// <param name="pageRows">页上几行：随身栏那几行，加各级里最高的那一级几格高（<see cref="PageRows"/>）。</param>
    /// <param name="carryCount">随身栏几格。</param>
    /// <param name="open">背包这一级的网格：在页上左上角，随身栏那几行下面。</param>
    /// <exception cref="ArgumentException">
    /// 这一级比随身栏那一排窄：随身栏那几格在这一级要多占一行，网格从第几行开始就与页上画的对不上（背包那一侧的格号照这一级的宽排）。
    /// </exception>
    public static IReadOnlyList<(int Column, int Row)> LockedCells(int pageColumns, int pageRows, int carryCount, GridSize open)
    {
        var carryRows = CarryRows(carryCount, pageColumns);
        if (CarryRows(carryCount, open.Width) != carryRows)
        {
            throw new ArgumentException(
                $"背包这一级 {open.Width} 格宽，比随身栏那 {carryCount} 格窄：随身栏在这一级要占 {CarryRows(carryCount, open.Width)} 行，"
                    + $"页上只留了 {carryRows} 行",
                nameof(open));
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
