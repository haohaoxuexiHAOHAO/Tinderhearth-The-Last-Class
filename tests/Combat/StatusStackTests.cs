using Tinderhearth.Rules.Combat;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 同一个状态叠了几层一共算多少：第 1 层全算，第 2 层乘折算比例，第 3 层乘它的平方……；几层的数不一样时先按强弱排。
/// 叠上去、到上限、剩几回合怎么取，在 <see cref="BattleMarkTests"/> 里照讨伐真挂一次看。
/// </summary>
public class StatusStackTests
{
    /// <summary>工作区根 desc/各类公式计算.md 那个例子：「标记」每层让闪避率降 10%，2 层降 19%，4 层降 34%，10 层降 65%（desc 写的是取整的数）。</summary>
    [Theory]
    [InlineData(1, 0.1)]
    [InlineData(2, 0.19)]
    [InlineData(4, 0.3439)]
    [InlineData(10, 0.6513215599)]
    public void 照desc那个例子_每层降10时叠几层降多少(int layers, double expected)
    {
        Assert.Equal(expected, StatusStack.Combine(Enumerable.Repeat(0.1, layers), 0.9), precision: 10);
    }

    /// <summary>
    /// 每多一层只算前一层的九成，所以叠得再多，也到不了一层的 10 倍：每层 10% 的「标记」叠 100 层还差 0.00003 到 100%。
    /// 叠到几百层时差的那一点比双精度能写下的还小，算出来就是 1。
    /// </summary>
    [Fact]
    public void 叠得再多也到不了一层的10倍()
    {
        var total = StatusStack.Combine(Enumerable.Repeat(0.1, 100), 0.9);

        Assert.InRange(total, 0.9999, 1.0);
        Assert.True(total < 1.0, $"叠 100 层算出 {total}，到了一层的 10 倍");
    }

    /// <summary>几层的数不一样时先按强弱排，最强的是第 1 层：0.05 与 0.2 两层是 0.2 + 0.05 × 0.9，不看谁先挂上。</summary>
    [Fact]
    public void 几层的数不一样时先按强弱排_最强的是第1层()
    {
        Assert.Equal(0.245, StatusStack.Combine([0.05, 0.2], 0.9), precision: 10);
    }

    [Fact]
    public void 折算比例是1时照加()
    {
        Assert.Equal(0.3, StatusStack.Combine(Enumerable.Repeat(0.1, 3), 1), precision: 10);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    [InlineData(double.NaN)]
    public void 折算比例不在0到1之间当场报错(double ratio)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => StatusStack.Combine([0.1], ratio));
    }
}
