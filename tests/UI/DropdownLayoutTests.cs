using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>下拉框怎么排：按钮的宽照最长的那一样，列表与按钮一样宽，一行放得下那一样的字、也放得下一行字的高。</summary>
/// <remarks>放不下不报错：字会压到记号上、顶出那一行，或者一行比字矮、字被截掉一截。</remarks>
public class DropdownLayoutTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(12)]
    public void 列表与按钮一样宽_一行放得下最长的那一样(int longestChars)
    {
        Assert.True(DropdownLayout.RowTextWidth(longestChars) >= longestChars * UIMetrics.FontSize,
            $"最长 {longestChars} 个字，列表里一行只留了 {DropdownLayout.RowTextWidth(longestChars)} 像素放字");
    }

    [Fact]
    public void 按钮的宽照最长那一样定_多一个字宽一个字()
    {
        Assert.Equal(UIMetrics.FontSize, DropdownLayout.ButtonWidth(5) - DropdownLayout.ButtonWidth(4));
        Assert.Throws<ArgumentOutOfRangeException>(() => DropdownLayout.ButtonWidth(0));
    }

    /// <summary>列表行那张件竖着不拉：一行的高就是那张件的高，它得放得下一行字。</summary>
    [Fact]
    public void 一行放得下一行字的高_列表多高只由几行算出来()
    {
        Assert.True(DropdownLayout.RowHeight >= UIMetrics.LineHeight,
            $"列表行那张件 {DropdownLayout.RowHeight} 像素高，一行字要 {UIMetrics.LineHeight}");
        Assert.Equal((2 * DropdownLayout.ListPadding) + (3 * DropdownLayout.RowHeight), DropdownLayout.ListHeight(3));
        Assert.Throws<ArgumentOutOfRangeException>(() => DropdownLayout.ListHeight(0));
    }
}
