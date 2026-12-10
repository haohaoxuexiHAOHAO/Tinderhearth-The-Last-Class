using Tinderhearth.Rules.Economy;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 对一格地做事那一下做的是哪一格：鼠标点着人上下左右挨着的那一格就做那一格，点在别处、用手柄时做人面前那一格。
/// </summary>
/// <remarks>人站在 (5, 5)、朝下，面前那一格是 (5, 6)。</remarks>
public class WorkCellTests
{
    private static readonly GridCell Player = new(5, 5);
    private static readonly GridCell Front = new(5, 6);

    [Theory]
    [InlineData(5, 4)]
    [InlineData(5, 6)]
    [InlineData(4, 5)]
    [InlineData(6, 5)]
    public void 点着上下左右挨着的那一格_做那一格(int x, int y)
    {
        var pointer = new GridCell(x, y);

        Assert.Equal(pointer, WorkCell.Of(Player, Front, pointer));
    }

    /// <summary>斜角、脚下、两格外、更远：都做人面前那一格。</summary>
    [Theory]
    [InlineData(4, 4)]
    [InlineData(6, 6)]
    [InlineData(5, 5)]
    [InlineData(5, 3)]
    [InlineData(7, 5)]
    [InlineData(20, -8)]
    public void 点在别处_做人面前那一格(int x, int y)
    {
        Assert.Equal(Front, WorkCell.Of(Player, Front, new GridCell(x, y)));
    }

    [Fact]
    public void 用手柄时没有指针_做人面前那一格()
    {
        Assert.Equal(Front, WorkCell.Of(Player, Front, pointer: null));
    }

    [Theory]
    [InlineData(5, 5)]
    [InlineData(6, 6)]
    [InlineData(5, 7)]
    public void 面前那一格不挨着人_当场报错(int x, int y)
    {
        Assert.Throws<ArgumentException>(() => WorkCell.Of(Player, new GridCell(x, y), pointer: null));
    }
}
