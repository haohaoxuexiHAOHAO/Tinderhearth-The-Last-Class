using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>一个角色的战斗图：暂无要显式勾，两张都要配齐、都正好是填的那么大，一次全报。</summary>
/// <remarks>
/// 这几样不核的话都不报错：漏配一张，转到那边时人不见了；两张不一样大，转身那一下人挪一下；
/// 画好了却忘了去掉暂无，照旧画占位框。
/// </remarks>
public class BattleFigureCheckTests
{
    private static readonly PixelSize Size = new(32, 32);

    [Fact]
    public void 两张都配齐又正好那么大就全对()
    {
        Assert.Empty(BattleFigureCheck.Problems(notDrawnYet: false, Size, Size, Size));
    }

    [Fact]
    public void 勾了暂无两张都空着就全对()
    {
        Assert.Empty(BattleFigureCheck.Problems(notDrawnYet: true, null, null, Size));
    }

    [Fact]
    public void 勾了暂无又配了一张要报()
    {
        var problem = Assert.Single(BattleFigureCheck.Problems(notDrawnYet: true, Size, null, Size));

        Assert.Contains("暂无", problem, StringComparison.Ordinal);
    }

    [Fact]
    public void 没勾暂无缺了哪一张就点名哪一张()
    {
        var problem = Assert.Single(BattleFigureCheck.Problems(notDrawnYet: false, Size, null, Size));

        Assert.StartsWith("Facing Right", problem, StringComparison.Ordinal);
    }

    [Fact]
    public void 一张不是填的那么大就点名那一张与两个尺寸()
    {
        var problem = Assert.Single(BattleFigureCheck.Problems(notDrawnYet: false, new PixelSize(36, 36), Size, Size));

        Assert.StartsWith("Facing Left", problem, StringComparison.Ordinal);
        Assert.Contains("36×36", problem, StringComparison.Ordinal);
        Assert.Contains("32×32", problem, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 没填多大要报_暂无也要它画占位框(bool notDrawnYet)
    {
        var problems = notDrawnYet
            ? BattleFigureCheck.Problems(notDrawnYet, null, null, new PixelSize(0, 32))
            : BattleFigureCheck.Problems(notDrawnYet, Size, Size, new PixelSize(0, 32));

        Assert.Contains(problems, p => p.StartsWith("Picture Size", StringComparison.Ordinal));
    }

    [Fact]
    public void 几处不对一次全报()
    {
        Assert.Equal(2, BattleFigureCheck.Problems(notDrawnYet: false, null, new PixelSize(16, 16), Size).Count);
    }
}
