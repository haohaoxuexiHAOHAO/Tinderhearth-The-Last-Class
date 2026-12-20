using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>战斗里横着挪才转身、竖着走不转，开打时朝对方那一边。</summary>
/// <remarks>这两样错了都不报错：竖着走也转身，人就左右乱翻；开打背对敌人，只是看着别扭。</remarks>
public class BattleFacingTests
{
    [Theory]
    [InlineData(BattleFacing.Left, 1, BattleFacing.Right)]
    [InlineData(BattleFacing.Right, -1, BattleFacing.Left)]
    [InlineData(BattleFacing.Right, 1, BattleFacing.Right)]
    [InlineData(BattleFacing.Left, -3, BattleFacing.Left)]
    public void 横着挪就转向挪的那一边(BattleFacing now, int dx, BattleFacing expected)
    {
        Assert.Equal(expected, BattleFacings.After(now, dx));
    }

    [Theory]
    [InlineData(BattleFacing.Left)]
    [InlineData(BattleFacing.Right)]
    public void 正上正下不转身(BattleFacing now)
    {
        Assert.Equal(now, BattleFacings.After(now, 0));
    }

    [Fact]
    public void 开打时对方在右边就朝右_在左边就朝左()
    {
        Assert.Equal(BattleFacing.Right, BattleFacings.AtStart(2, [7, 8]));
        Assert.Equal(BattleFacing.Left, BattleFacings.AtStart(9, [3, 4]));
    }

    [Fact]
    public void 对方两边都有时看平均落在哪边()
    {
        // 平均是第 5 列，在第 6 列的人左边。
        Assert.Equal(BattleFacing.Left, BattleFacings.AtStart(6, [1, 9]));
        Assert.Equal(BattleFacing.Right, BattleFacings.AtStart(4, [1, 9]));
    }

    [Fact]
    public void 正好齐平或对方没人时朝右()
    {
        Assert.Equal(BattleFacing.Right, BattleFacings.AtStart(5, [5, 5]));
        Assert.Equal(BattleFacing.Right, BattleFacings.AtStart(5, [3, 7]));
        Assert.Equal(BattleFacing.Right, BattleFacings.AtStart(5, []));
    }
}
