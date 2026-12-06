using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 范围落在哪几格：只打一个人的就是点的那一格；剑那一种是施放者身边那一圈里、以点的那一格为中间连着的三格，
/// 直着点是横着一排，斜着点是拐角那三格，点的那一格在第一个，再是它顺时针、逆时针那一格。
/// </summary>
/// <remarks>施放者都站在 (5,5)。格子的 y 往下长：(5,4) 是正上。</remarks>
public class SkillAreasTests
{
    private static readonly GridCell Caster = new(5, 5);

    [Fact]
    public void 只打一个人的就是点的那一格()
    {
        Assert.Equal([new GridCell(8, 2)], SkillAreas.CellsOf(SkillArea.Single, Caster, new GridCell(8, 2)));
    }

    /// <summary>八个方向各点一次：直着点（上下左右）是横着那一排，斜着点是拐角那三格。</summary>
    [Theory]
    [InlineData(0, -1, 1, -1, -1, -1)]    // 正上：右上、左上，横着一排
    [InlineData(1, -1, 1, 0, 0, -1)]      // 右上：正右、正上，拐角
    [InlineData(1, 0, 1, 1, 1, -1)]       // 正右：右下、右上，竖着一排
    [InlineData(1, 1, 0, 1, 1, 0)]        // 右下：正下、正右
    [InlineData(0, 1, -1, 1, 1, 1)]       // 正下：左下、右下
    [InlineData(-1, 1, -1, 0, 0, 1)]      // 左下：正左、正下
    [InlineData(-1, 0, -1, -1, -1, 1)]    // 正左：左上、左下
    [InlineData(-1, -1, 0, -1, -1, 0)]    // 左上：正上、正左
    public void 剑那一种是点的那一格与它在那一圈里两边的两格(int dx, int dy, int cwX, int cwY, int ccwX, int ccwY)
    {
        var cells = SkillAreas.CellsOf(SkillArea.Arc, Caster, new GridCell(5 + dx, 5 + dy));

        Assert.Equal([new GridCell(5 + dx, 5 + dy), new GridCell(5 + cwX, 5 + cwY), new GridCell(5 + ccwX, 5 + ccwY)], cells);
        Assert.All(cells, cell => Assert.Equal(1, GridDistance.Between(Caster, cell)));
    }

    [Theory]
    [InlineData(5, 3)]
    [InlineData(5, 5)]
    [InlineData(7, 6)]
    public void 剑那一种点的格子不挨着施放者就抛(int x, int y)
    {
        Assert.Throws<ArgumentException>(() => SkillAreas.CellsOf(SkillArea.Arc, Caster, new GridCell(x, y)));
    }
}
