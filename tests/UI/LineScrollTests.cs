using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 面板里放字的那几块怎么按整行滚：一步走整行、翻一屏留一行、到两头停住，细滚动条只在放不下时出现、字宽不看有没有条，
/// 钮按看得见的占全文多少拉。
/// </summary>
/// <remarks>用例里那一块看得见 10 行（技能说明框那么高），全文 25 行时能滚 15 行。</remarks>
public class LineScrollTests
{
    private const int Visible = 10;
    private const int Long = 25;

    [Fact]
    public void 一行的高是行距18_放字那一块的高取它的整数倍()
    {
        Assert.Equal(18, LineScroll.LineStep);
        Assert.Equal(LineScroll.LineStep, UIMetrics.LineHeight + LineScroll.LineGap);
        Assert.Equal(10, LineScroll.BarColumn);
    }

    /// <summary>条出现与否不改字宽：同一块的字宽只看那一块多宽，所以同一段字有条没条折行一样。</summary>
    [Fact]
    public void 字宽不看有没有条_右边那一列一直留着()
    {
        var width = LineScroll.TextWidth(250);

        Assert.True(LineScroll.BarShown(Long, Visible));
        Assert.False(LineScroll.BarShown(Visible, Visible));
        Assert.Equal(240, width);
        Assert.Throws<ArgumentOutOfRangeException>(() => LineScroll.TextWidth(LineScroll.BarColumn));
    }

    [Fact]
    public void 放得下时滚不动_条不出现()
    {
        Assert.Equal(0, LineScroll.MaxTop(Visible, Visible));
        Assert.Equal(0, LineScroll.Wheel(0, 3, Visible, Visible));
        Assert.Equal(0, LineScroll.PageDown(0, 4, Visible));
        Assert.False(LineScroll.BarShown(0, Visible));
    }

    [Fact]
    public void 滚轮一格走一整行_到两头停住()
    {
        Assert.Equal(1, LineScroll.Wheel(0, 1, Long, Visible));
        Assert.Equal(4, LineScroll.Wheel(6, -2, Long, Visible));
        Assert.Equal(0, LineScroll.Wheel(1, -5, Long, Visible));
        Assert.Equal(15, LineScroll.Wheel(14, 5, Long, Visible));
    }

    /// <summary>看得见 10 行时一下翻 9 行：上一屏最后那一行（第 9 行）翻过去之后在最上面。</summary>
    [Fact]
    public void PageDown一下翻一屏_上一屏最后一行留在最上面()
    {
        Assert.Equal(9, LineScroll.PageDown(0, Long, Visible));
        Assert.Equal(15, LineScroll.PageDown(9, Long, Visible));
        Assert.Equal(6, LineScroll.PageUp(15, Long, Visible));
        Assert.Equal(0, LineScroll.PageUp(6, Long, Visible));
    }

    [Fact]
    public void 只看得见一行时翻一屏也走一行()
    {
        Assert.Equal(1, LineScroll.PageStep(1));
        Assert.Equal(1, LineScroll.PageDown(0, 3, 1));
    }

    /// <summary>槽 180 高：看得见 10 行占全文 25 行的五分之二，钮长 72；滚到底时钮贴着槽底。</summary>
    [Fact]
    public void 钮的长短按看得见的占全文多少拉_滚到底贴着槽底()
    {
        Assert.Equal((0, 72), LineScroll.Knob(0, Long, Visible, 6));
        Assert.Equal((108, 72), LineScroll.Knob(15, Long, Visible, 6));
        Assert.Equal((36, 72), LineScroll.Knob(5, Long, Visible, 6));
    }

    /// <summary>全文 1000 行时照比例钮只有 2 高，比钮那张图上下不拉伸的两段加起来还短：取那个最短的。</summary>
    [Fact]
    public void 钮不短于那张图上下不拉伸的两段()
    {
        Assert.Equal((0, 6), LineScroll.Knob(0, 1000, Visible, 6));
        Assert.Equal((174, 6), LineScroll.Knob(990, 1000, Visible, 6));
    }

    /// <summary>钮长 72，槽里能挪 108：钮的中间对着 36 是第 0 行，对着 90 是第 7.5 行取 8，拖出槽外停在两头。</summary>
    [Fact]
    public void 拖钮时照钮的中间指着哪_停在整行上()
    {
        Assert.Equal(0, LineScroll.TopAt(36, Long, Visible, 6));
        Assert.Equal(8, LineScroll.TopAt(90, Long, Visible, 6));
        Assert.Equal(0, LineScroll.TopAt(-50, Long, Visible, 6));
        Assert.Equal(15, LineScroll.TopAt(500, Long, Visible, 6));
        Assert.Equal(0, LineScroll.TopAt(90, Visible, Visible, 6));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(18, 1)]
    [InlineData(26.9, 1)]
    [InlineData(27, 2)]
    [InlineData(270, 15)]
    public void 引擎滚到的像素换成最近的那一整行(double scrolled, int top)
    {
        Assert.Equal(top, LineScroll.TopOf(scrolled));
    }

    [Fact]
    public void 看得见的行数至少1_全文行数不得为负()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => LineScroll.MaxTop(5, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => LineScroll.MaxTop(-1, Visible));
    }
}
