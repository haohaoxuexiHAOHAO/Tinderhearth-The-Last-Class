using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 头顶的气泡怎么排：一行字装在框里、离描边各一个内边距，尾巴最上面一行压在框最下面那一行上，尾巴尖对着说话的人、离头顶空一点；
/// 框挪开时尾巴跟着挪，不压到框的两个角。
/// </summary>
/// <remarks>框的九宫格四条边与尾巴多大是素材资源里的数，这里拿 world/bubble 与 world/bubble_tail 那两张（1 像素的描边、7×6 的尾巴）演。</remarks>
public class SpeechBubbleLayoutTests
{
    private const int Edge = 1;
    private const int TailWidth = 7;
    private const int TailHeight = 6;

    [Fact]
    public void 框装下一行字_字离描边各一个内边距()
    {
        var pad = WorldUILayout.BubblePadding;
        Assert.Equal(Edge + pad + UIMetrics.LineHeight + pad + Edge, WorldUILayout.BubbleHeight(Edge, Edge));
        Assert.Equal(Edge + pad + 37 + pad + Edge, WorldUILayout.BubbleWidth(37, Edge, Edge));
    }

    /// <summary>作者画的那一张 26 高：一行字的框照这一套算出来也是 26。</summary>
    [Fact]
    public void 一行字的框与作者那一张一样高()
    {
        Assert.Equal(26, WorldUILayout.BubbleHeight(Edge, Edge));
    }

    /// <summary>尾巴的第一行落在框的最下面一行上，尾巴尖离头顶空一个组内间距，整个气泡都在头顶上面。</summary>
    [Fact]
    public void 尾巴最上面一行压在框最下面那一行上_尖离头顶空一点()
    {
        var height = WorldUILayout.BubbleHeight(Edge, Edge);
        var boxTop = WorldUILayout.BubbleTopY(height, TailHeight);
        var tailTop = WorldUILayout.BubbleTailTopY(TailHeight);

        Assert.Equal(1, WorldUILayout.BubbleTailOverlap);
        Assert.Equal(boxTop + height - WorldUILayout.BubbleTailOverlap, tailTop);
        Assert.Equal(-WorldUILayout.BubbleGapAboveHead, tailTop + TailHeight);
        Assert.True(boxTop + height <= 0, "气泡框的底边要在头顶上面");
    }

    /// <summary>作者那条尾巴最下面一行是「aa.....」：两列取整，尖在第 0 列。</summary>
    [Fact]
    public void 尖在最下面一行不透明那一段的正中()
    {
        Assert.Equal(0, WorldUILayout.BubbleTailTipX([true, true, false, false, false, false, false]));
        Assert.Equal(1, WorldUILayout.BubbleTailTipX([true, true, true, false, false, false, false, false]));
        Assert.Equal(4, WorldUILayout.BubbleTailTipX([false, false, false, true, true, true, true, false]));
        Assert.Throws<ArgumentException>(() => WorldUILayout.BubbleTailTipX([false, false]));
    }

    [Fact]
    public void 框居中时尖正对着人()
    {
        var width = WorldUILayout.BubbleWidth(48, Edge, Edge);
        var left = WorldUILayout.CenteredLeftX(width);

        var tailLeft = WorldUILayout.BubbleTailLeftX(1, TailWidth, left, width, Edge, Edge);

        Assert.Equal(0, tailLeft + 1);
    }

    [Fact]
    public void 框挪开了尾巴跟着挪_不压到框的两个角()
    {
        var width = WorldUILayout.BubbleWidth(48, Edge, Edge);

        // 框整个挪到人的右边：尾巴挪到框的左角里面那一格，不再正对着人。
        Assert.Equal(20 + Edge, WorldUILayout.BubbleTailLeftX(1, TailWidth, 20, width, Edge, Edge));

        // 框整个挪到人的左边：尾巴挪到框的右角里面那一格。
        var left = -width - 20;
        Assert.Equal(left + width - Edge - TailWidth, WorldUILayout.BubbleTailLeftX(1, TailWidth, left, width, Edge, Edge));
    }

    [Fact]
    public void 尺寸写坏了当场报错()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldUILayout.BubbleWidth(0, Edge, Edge));
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldUILayout.BubbleHeight(-1, Edge));
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldUILayout.BubbleTopY(26, WorldUILayout.BubbleTailOverlap));
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldUILayout.BubbleTailTopY(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldUILayout.BubbleTailLeftX(TailWidth, TailWidth, 0, 30, Edge, Edge));
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldUILayout.BubbleTailLeftX(1, TailWidth, 0, TailWidth + 1, Edge, Edge));
    }

    [Fact]
    public void 气泡露的时长为正()
    {
        Assert.True(WorldUILayout.BubbleSeconds > 0);
    }
}
