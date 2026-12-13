using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>头顶的气泡怎么排：一行字装在框里，尾巴顶上那几行压进框底，尾巴尖离头顶空一点。</summary>
/// <remarks>框的九宫格四条边与尾巴多大是素材资源里的数，这里拿 world/bubble 与 world/bubble_tail 说明里写的那几个演。</remarks>
public class SpeechBubbleLayoutTests
{
    private const int Edge = 5;
    private const int TailHeight = 10;

    [Fact]
    public void 框的高刚好装下一行字_宽是字宽加左右两条边()
    {
        Assert.Equal(Edge + UIMetrics.LineHeight + Edge, WorldUILayout.BubbleHeight(Edge, Edge));
        Assert.Equal(Edge + 37 + Edge, WorldUILayout.BubbleWidth(37, Edge, Edge));
    }

    /// <summary>尾巴的第一行落在框的倒数第三行上，尾巴尖离头顶空一个组内间距，整个气泡都在头顶上面。</summary>
    [Fact]
    public void 尾巴顶上那几行压进框底_尾巴尖离头顶空一点()
    {
        var height = WorldUILayout.BubbleHeight(Edge, Edge);
        var boxTop = WorldUILayout.BubbleTopY(height, TailHeight);
        var tailTop = WorldUILayout.BubbleTailTopY(TailHeight);

        Assert.Equal(boxTop + height - WorldUILayout.BubbleTailOverlap, tailTop);
        Assert.Equal(-WorldUILayout.BubbleGapAboveHead, tailTop + TailHeight);
        Assert.True(boxTop + height <= 0, "气泡框的底边要在头顶上面");
    }

    [Fact]
    public void 尺寸写坏了当场报错()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldUILayout.BubbleWidth(0, Edge, Edge));
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldUILayout.BubbleHeight(-1, Edge));
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldUILayout.BubbleTopY(26, WorldUILayout.BubbleTailOverlap));
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldUILayout.BubbleTailTopY(0));
    }

    [Fact]
    public void 气泡露的时长为正()
    {
        Assert.True(WorldUILayout.BubbleSeconds > 0);
    }
}
