using Tinderhearth.Rules.Foundation.Terrain;
using Xunit;

namespace Tinderhearth.Rules.Tests.Foundation;

/// <summary>显示层一种地形一层：一个显示格在每一层取图块表上哪一格，四个角从数据层哪几格读。</summary>
/// <remarks>每一套、每一块整块在哪读排法，用例只判取法：整块按位置取模、几个角照四角编码、顺序在后面的也算前面那一种。</remarks>
public class OutdoorLayersTests
{
    private static SheetTerrain Of(OutdoorTerrain terrain) => OutdoorSheetLayout.Terrains.Single(t => t.Terrain == terrain);

    private static DisplayCorners All(OutdoorTerrain? terrain) =>
        new(TopLeft: terrain, TopRight: terrain, BottomLeft: terrain, BottomRight: terrain);

    /// <summary>四角编码对着的那一格：在那一套的左上角上加编码表里的位置。</summary>
    private static SheetCell SetCell(OutdoorTerrain terrain, int code)
    {
        var set = Of(terrain).Set!.Value;
        var offset = OutdoorSheetLayout.CodeToSetCell[code];
        return new SheetCell(set.Column + offset.Column, set.Row + offset.Row);
    }

    /// <summary>四个角都算时取整块里 (x mod 宽, y mod 高) 那一格，负坐标往下取模：-1 是最后一列，宽多 1 回到第二列。</summary>
    [Fact]
    public void 四个角都算时按位置取整块里那一格_负坐标也对()
    {
        var block = Of(OutdoorTerrain.Grass).Block;
        var corners = All(OutdoorTerrain.Grass);

        Assert.Equal(new SheetCell(block.Column, block.Row), OutdoorLayers.CellAt(OutdoorTerrain.Grass, corners, 0, 0));
        Assert.Equal(new SheetCell(block.Right - 1, block.Bottom - 1), OutdoorLayers.CellAt(OutdoorTerrain.Grass, corners, -1, -1));
        Assert.Equal(new SheetCell(block.Column + 1, block.Row), OutdoorLayers.CellAt(OutdoorTerrain.Grass, corners, block.Width + 1, -block.Height));
    }

    /// <summary>只有左边两个角是草：照四角编码 1010 取草那一套里的那一格。</summary>
    [Fact]
    public void 几个角算时照四角编码取那一套里的一格()
    {
        var corners = new DisplayCorners(TopLeft: OutdoorTerrain.Grass, TopRight: OutdoorTerrain.Dirt,
            BottomLeft: OutdoorTerrain.Grass, BottomRight: OutdoorTerrain.Dirt);

        Assert.Equal(SetCell(OutdoorTerrain.Grass, 0b1010), OutdoorLayers.CellAt(OutdoorTerrain.Grass, corners, 3, 7));
    }

    [Fact]
    public void 一个角都不算时这一层空着()
    {
        Assert.Null(OutdoorLayers.CellAt(OutdoorTerrain.Grass, All(OutdoorTerrain.Dirt), 0, 0));
        Assert.Null(OutdoorLayers.CellAt(OutdoorTerrain.Deep, All(OutdoorTerrain.Shallow), 0, 0));
    }

    /// <summary>上边两个角是草、下边两个角是浅水：裸土与草两层取整块，浅水那一层取那一套里的一格，深水那一层空着。</summary>
    [Fact]
    public void 顺序在后面的地形也算前面那一种()
    {
        var corners = new DisplayCorners(TopLeft: OutdoorTerrain.Grass, TopRight: OutdoorTerrain.Grass,
            BottomLeft: OutdoorTerrain.Shallow, BottomRight: OutdoorTerrain.Shallow);

        Assert.Equal(new SheetCell(Of(OutdoorTerrain.Dirt).Block.Column, Of(OutdoorTerrain.Dirt).Block.Row),
            OutdoorLayers.CellAt(OutdoorTerrain.Dirt, corners, 0, 0));
        Assert.Equal(new SheetCell(Of(OutdoorTerrain.Grass).Block.Column, Of(OutdoorTerrain.Grass).Block.Row),
            OutdoorLayers.CellAt(OutdoorTerrain.Grass, corners, 0, 0));
        Assert.Equal(SetCell(OutdoorTerrain.Shallow, 0b0011), OutdoorLayers.CellAt(OutdoorTerrain.Shallow, corners, 0, 0));
        Assert.Null(OutdoorLayers.CellAt(OutdoorTerrain.Deep, corners, 0, 0));
    }

    /// <summary>裸土没有那一套：四个角都有地形才铺整块，有一个角不算任何一种就空着。</summary>
    [Fact]
    public void 裸土只在四个角都算时铺整块()
    {
        var one = new DisplayCorners(TopLeft: OutdoorTerrain.Dirt, TopRight: OutdoorTerrain.Deep,
            BottomLeft: OutdoorTerrain.Grass, BottomRight: OutdoorTerrain.Shallow);
        var gap = one with { BottomRight = null };

        Assert.NotNull(OutdoorLayers.CellAt(OutdoorTerrain.Dirt, one, 0, 0));
        Assert.Null(OutdoorLayers.CellAt(OutdoorTerrain.Dirt, gap, 0, 0));
    }

    /// <summary>数据层刷了 (0,0) 到 (1,1) 这四格：范围外的角按最近的边缘格算。</summary>
    [Fact]
    public void 数据层范围外的角按最近的边缘格算()
    {
        var paint = new TerrainPaint(0, 0, 2, 2, new Dictionary<(int X, int Y), OutdoorTerrain?>
        {
            [(0, 0)] = OutdoorTerrain.Dirt, [(1, 0)] = OutdoorTerrain.Grass,
            [(0, 1)] = OutdoorTerrain.Shallow, [(1, 1)] = OutdoorTerrain.Deep,
        });

        Assert.Equal(OutdoorTerrain.Dirt, paint.At(-5, -1));
        Assert.Equal(OutdoorTerrain.Grass, paint.At(9, -3));
        Assert.Equal(OutdoorTerrain.Deep, paint.At(4, 8));
        Assert.Equal(All(OutdoorTerrain.Dirt), paint.CornersOf(0, 0));
    }

    /// <summary>范围里第二格没刷、第三格刷的那一块没标地形：都不算任何一种。</summary>
    [Fact]
    public void 范围里没刷的格与没标地形的格都不算任何一种()
    {
        var paint = new TerrainPaint(0, 0, 4, 1, new Dictionary<(int X, int Y), OutdoorTerrain?>
        {
            [(0, 0)] = OutdoorTerrain.Grass, [(2, 0)] = null, [(3, 0)] = OutdoorTerrain.Grass,
        });

        Assert.Null(paint.At(1, 0));
        Assert.Null(paint.At(2, 0));
        Assert.Equal(OutdoorTerrain.Grass, paint.At(3, 0));
    }

    /// <summary>显示格 (1, 1) 的四个角依次落在数据格 (0,0)、(1,0)、(0,1)、(1,1) 上。</summary>
    [Fact]
    public void 显示格的四个角落在左上那四个数据格上()
    {
        var paint = new TerrainPaint(0, 0, 2, 2, new Dictionary<(int X, int Y), OutdoorTerrain?>
        {
            [(0, 0)] = OutdoorTerrain.Dirt, [(1, 0)] = OutdoorTerrain.Grass,
            [(0, 1)] = OutdoorTerrain.Shallow, [(1, 1)] = OutdoorTerrain.Deep,
        });

        Assert.Equal(new DisplayCorners(TopLeft: OutdoorTerrain.Dirt, TopRight: OutdoorTerrain.Grass,
            BottomLeft: OutdoorTerrain.Shallow, BottomRight: OutdoorTerrain.Deep), paint.CornersOf(1, 1));
    }

    private static IEnumerable<SheetCell> InReadingOrder(IEnumerable<SheetCell> cells) =>
        cells.OrderBy(cell => cell.Row).ThenBy(cell => cell.Column);

    [Fact]
    public void 裸土那一层只用得到整块()
    {
        Assert.Equal(InReadingOrder(Of(OutdoorTerrain.Dirt).Block.Cells), OutdoorLayers.CellsUsedBy(OutdoorTerrain.Dirt));
    }

    /// <summary>四个角都不算的那一格空着不画，四个角都算的那一格换成整块，所以那一套只用得到另外几格。</summary>
    [Fact]
    public void 别的层用得到那一套除去两头的几格与整块()
    {
        var last = OutdoorSheetLayout.CodeToSetCell.Count - 1;
        var set = Enumerable.Range(1, last - 1).Select(code => SetCell(OutdoorTerrain.Shallow, code));
        var used = OutdoorLayers.CellsUsedBy(OutdoorTerrain.Shallow);

        Assert.Equal(InReadingOrder(set.Concat(Of(OutdoorTerrain.Shallow).Block.Cells)), used);
        Assert.DoesNotContain(SetCell(OutdoorTerrain.Shallow, 0), used);
        Assert.DoesNotContain(SetCell(OutdoorTerrain.Shallow, last), used);
    }

    [Fact]
    public void 要画的显示格比数据层多一行一列_只多在右下()
    {
        var paint = new TerrainPaint(2, -3, 4, 2, new Dictionary<(int X, int Y), OutdoorTerrain?>());
        var cells = paint.DisplayCells.ToList();

        Assert.Equal(5 * 3, cells.Count);
        Assert.Equal((2, -3), (cells.Min(c => c.X), cells.Min(c => c.Y)));
        Assert.Equal((6, -1), (cells.Max(c => c.X), cells.Max(c => c.Y)));
    }
}
