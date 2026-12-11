using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 家旁边的货物箱那一页怎么排、怎么滚：外框与委托板一样大；箱里看得见的那几行放不下时按整行滚，细滚动条的槽是那几行那么高；
/// 焦点走到看不见的那一行时滚到看得见它，已经看得见就不动。
/// </summary>
/// <remarks>背包各级放不放得进那一页在 CargoBoxPageTests：那一条要读工程里的配置与随身栏格数。</remarks>
public class CargoBoxLayoutTests
{
    private const int Visible = CargoBoxLayout.VisibleRows;

    [Fact]
    public void 外框与委托板一样大_两块厚框一样高_箱里那一片是整行()
    {
        Assert.Equal(CommissionBoardLayout.FrameWidth, CargoBoxLayout.FrameWidth);
        Assert.Equal(CommissionBoardLayout.FrameHeight, CargoBoxLayout.FrameHeight);
        Assert.Equal(Visible * UIMetrics.Cell, CargoBoxLayout.BoxViewHeight);
        Assert.Equal(
            CommissionBoardLayout.ContentHeight,
            UIMetrics.LineHeight + CargoBoxLayout.HeaderGap + UIMetrics.LineHeight + CargoBoxLayout.LabelGap + CargoBoxLayout.GridFrameHeight);
    }

    [Fact]
    public void 细滚动条的槽是看得见的那几行那么高_滚到底钮贴着槽底()
    {
        var rows = Visible * 2;
        var track = Visible * UIMetrics.Cell;

        Assert.Equal((0, track / 2), LineScroll.Knob(0, rows, Visible, 6, UIMetrics.Cell));
        Assert.Equal((track / 2, track / 2), LineScroll.Knob(Visible, rows, Visible, 6, UIMetrics.Cell));
        Assert.Equal((0, track), LineScroll.Knob(0, Visible, Visible, 6, UIMetrics.Cell));
        Assert.Equal(Visible, LineScroll.TopAt(track, rows, Visible, 6, UIMetrics.Cell));
    }

    [Fact]
    public void 焦点走到上面看不见的那一行_滚到它在最上面()
    {
        Assert.Equal(2, CargoBoxLayout.Follow(top: 5, row: 2, height: 1, rows: 20));
    }

    [Fact]
    public void 焦点走到下面看不见的那一行_滚到它在最下面_大东西整块都看得见()
    {
        Assert.Equal(1, CargoBoxLayout.Follow(top: 0, row: Visible, height: 1, rows: 20));
        Assert.Equal(2, CargoBoxLayout.Follow(top: 0, row: Visible, height: 2, rows: 20));
    }

    [Fact]
    public void 已经看得见就不动_箱里放得下时一直在最上面()
    {
        Assert.Equal(3, CargoBoxLayout.Follow(top: 3, row: 4, height: 1, rows: 20));
        Assert.Equal(0, CargoBoxLayout.Follow(top: 0, row: Visible - 1, height: 1, rows: Visible));
    }
}
