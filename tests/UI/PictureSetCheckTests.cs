using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>一样东西一张图的那一组资源：缺、重、册外、暂无与图打架、尺寸不对，一次全报、一行一处。</summary>
public class PictureSetCheckTests
{
    private static readonly PictureSet Set = new("状态", "Status Icons", "Status Id", "Icon");

    private static readonly PixelSize Small = new(16, 16);

    private static readonly string[] Known = ["block", "fury"];

    [Fact]
    public void 配齐了没有一条()
    {
        PictureEntry?[] entries = [new("block", Small, false), new("fury", null, true)];

        Assert.Empty(PictureSetCheck.Problems(Set, entries, Known, Known, Small));
    }

    [Fact]
    public void 一定要有图的那一样没有资源_点名它()
    {
        PictureEntry?[] entries = [new("block", Small, false)];

        var problem = Assert.Single(PictureSetCheck.Problems(Set, entries, Known, Known, Small));

        Assert.Equal("状态「fury」没有图 —— 在 Status Icons 里给它配一份", problem);
    }

    [Fact]
    public void 不要求有图的那几样不配也行()
    {
        PictureEntry?[] entries = [new("block", Small, false)];

        Assert.Empty(PictureSetCheck.Problems(Set, entries, Known, ["block"], Small));
    }

    [Fact]
    public void 空着的一项_两份配给同一样_配给册外的_各报一行()
    {
        PictureEntry?[] entries = [new("block", Small, false), null, new("block", Small, false), new("nobody", Small, false)];

        var problems = PictureSetCheck.Problems(Set, entries, Known, ["block"], Small);

        Assert.Equal(3, problems.Count);
        Assert.Contains("Status Icons 第 1 项（从 0 数）是空的", problems);
        Assert.Contains(problems, p => p.Contains("第 0 项与第 2 项（从 0 数）都配给了状态「block」", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("状态「nobody」不在册", StringComparison.Ordinal));
    }

    [Fact]
    public void 没勾暂无也没配图_勾了暂无又配了图_都报()
    {
        PictureEntry?[] entries = [new("block", null, false), new("fury", Small, true)];

        var problems = PictureSetCheck.Problems(Set, entries, Known, Known, Small);

        Assert.Equal(2, problems.Count);
        Assert.Contains("状态「block」的 Icon 是空的 —— 还没画就勾上 Not Drawn Yet（暂无）", problems);
        Assert.Contains(problems, p => p.StartsWith("状态「fury」勾了 Not Drawn Yet（暂无），又配了 Icon", StringComparison.Ordinal));
    }

    [Fact]
    public void 图的尺寸不对_写清应当多大实际多大()
    {
        PictureEntry?[] entries = [new("block", new PixelSize(16, 32), false), new("fury", null, true)];

        var problem = Assert.Single(PictureSetCheck.Problems(Set, entries, Known, Known, Small));

        Assert.Equal("状态「block」的 Icon 应当正好 16×16，实际 16×32", problem);
    }

    [Fact]
    public void 还是暂无的那几样按标识排不重复()
    {
        PictureEntry?[] entries = [new("fury", null, true), null, new("block", null, true), new("fury", null, true), new("x", Small, false)];

        Assert.Equal(["block", "fury"], PictureSetCheck.NotDrawnYet(entries));
    }
}
