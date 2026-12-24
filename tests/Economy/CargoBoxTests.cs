using Tinderhearth.Rules.Economy;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 家旁边的货物箱：送进来的先摞到同一种、同样几颗星、没满的那几堆上，摞满了另起一堆；装不满；不在册、星数对不上的送不进来；
/// 拿走一部分那一堆少那么多件，拿完了那一堆就没了；读回来时每一堆都核过；复制出来的与原件不共用。
/// </summary>
/// <remarks>规则在设计仓 design/背包系统.md 的「满了怎么办」。物品是测试用的那一小份，一堆 20 件。</remarks>
public class CargoBoxTests
{
    private const int StackLimit = 20;

    [Fact]
    public void 送进来的先摞到同一样没满的那一堆上_满了另起一堆()
    {
        var box = new CargoBox();

        box.Deliver(TestBags.TurnipSeed, null, 15, TestBags.Items);
        box.Deliver(TestBags.TurnipSeed, null, 10, TestBags.Items);

        Assert.Equal(
            [new CargoStack(TestBags.TurnipSeed, null, StackLimit), new CargoStack(TestBags.TurnipSeed, null, 5)],
            box.Stacks);
        Assert.Equal(25, box.CountOf(TestBags.TurnipSeed, null));
    }

    [Fact]
    public void 一次送很多也装得下_一堆不超过堆上限()
    {
        var box = new CargoBox();

        box.Deliver(TestBags.TurnipSeed, null, (StackLimit * 3) + 1, TestBags.Items);

        Assert.Equal(4, box.Stacks.Count);
        Assert.All(box.Stacks, s => Assert.InRange(s.Count, 1, StackLimit));
        Assert.Equal((StackLimit * 3) + 1, box.CountOf(TestBags.TurnipSeed, null));
    }

    [Fact]
    public void 星数不同的不摞在一起_按送来的先后排()
    {
        var box = new CargoBox();

        box.Deliver(TestBags.Turnip, TestBags.OneStar, 3, TestBags.Items);
        box.Deliver(TestBags.TurnipSeed, null, 2, TestBags.Items);
        box.Deliver(TestBags.Turnip, TestBags.ThreeStars, 1, TestBags.Items);
        box.Deliver(TestBags.Turnip, TestBags.OneStar, 4, TestBags.Items);

        Assert.Equal(
            [
                new CargoStack(TestBags.Turnip, TestBags.OneStar, 7),
                new CargoStack(TestBags.TurnipSeed, null, 2),
                new CargoStack(TestBags.Turnip, TestBags.ThreeStars, 1),
            ],
            box.Stacks);
    }

    [Theory]
    [InlineData("missing", null)]
    [InlineData(TestBags.Turnip, null)]
    [InlineData(TestBags.TurnipSeed, TestBags.OneStar)]
    [InlineData(TestBags.Turnip, 0)]
    [InlineData(TestBags.Turnip, 11)]
    public void 不在册或星数对不上的送不进来_箱里一件不多(string itemId, int? stars)
    {
        var box = new CargoBox();
        box.Deliver(TestBags.TurnipSeed, null, 1, TestBags.Items);

        Assert.Throws<ArgumentException>(() => box.Deliver(itemId, stars, 1, TestBags.Items));

        Assert.Equal([new CargoStack(TestBags.TurnipSeed, null, 1)], box.Stacks);
    }

    [Fact]
    public void 件数不到1件被拒()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CargoBox().Deliver(TestBags.TurnipSeed, null, 0, TestBags.Items));
    }

    [Fact]
    public void 读回来照存的先后_一处一处都核过并点名第几堆()
    {
        CargoStack[] good = [new(TestBags.TurnipSeed, null, 5), new(TestBags.Turnip, TestBags.ThreeStars, StackLimit)];
        Assert.Equal(good, CargoBox.Restore(good, TestBags.Items).Stacks);

        CargoStack[] bad =
        [
            new(TestBags.TurnipSeed, null, 5),
            new("missing", null, 1),
            new(TestBags.Turnip, null, 1),
            new(TestBags.TurnipSeed, null, StackLimit + 1),
            new(TestBags.TurnipSeed, null, 0),
        ];
        var e = Assert.Throws<InvalidDataException>(() => CargoBox.Restore(bad, TestBags.Items));

        Assert.Contains("4 处", e.Message);
        foreach (var at in (string[])["第 2 堆", "第 3 堆", "第 4 堆", "第 5 堆"])
        {
            Assert.Contains(at, e.Message);
        }

        Assert.DoesNotContain("第 1 堆", e.Message);
    }

    /// <summary>每日结算在副本上跑、写档成功才换上去：副本里多送了货，原件一件不多。</summary>
    [Fact]
    public void 改副本的货物箱不碰原件()
    {
        var world = TestWorlds.NewGame(PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled), TestBags.Empty());
        world.Cargo.Deliver(TestBags.TurnipSeed, null, 3, TestBags.Items);

        var copy = world.Clone();
        copy.Cargo.Deliver(TestBags.TurnipSeed, null, 4, TestBags.Items);

        Assert.Equal(3, world.Cargo.CountOf(TestBags.TurnipSeed, null));
        Assert.Equal(7, copy.Cargo.CountOf(TestBags.TurnipSeed, null));
    }

    [Fact]
    public void 拿走一部分_那一堆少那么多件_先后不变()
    {
        var box = new CargoBox();
        box.Deliver(TestBags.TurnipSeed, null, 15, TestBags.Items);
        box.Deliver(TestBags.Turnip, TestBags.OneStar, 3, TestBags.Items);

        box.Take(0, 4);

        Assert.Equal(
            [new CargoStack(TestBags.TurnipSeed, null, 11), new CargoStack(TestBags.Turnip, TestBags.OneStar, 3)],
            box.Stacks);
    }

    [Fact]
    public void 拿完那一堆就没了_后面的往前挪一位()
    {
        var box = new CargoBox();
        box.Deliver(TestBags.TurnipSeed, null, 15, TestBags.Items);
        box.Deliver(TestBags.Turnip, TestBags.OneStar, 3, TestBags.Items);

        box.Take(0, 15);

        Assert.Equal([new CargoStack(TestBags.Turnip, TestBags.OneStar, 3)], box.Stacks);
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(1, 1)]
    [InlineData(0, 0)]
    [InlineData(0, 6)]
    public void 越界或件数不对是调用方的错_箱里一件不少(int index, int count)
    {
        var box = new CargoBox();
        box.Deliver(TestBags.TurnipSeed, null, 5, TestBags.Items);

        Assert.Throws<ArgumentOutOfRangeException>(() => box.Take(index, count));

        Assert.Equal([new CargoStack(TestBags.TurnipSeed, null, 5)], box.Stacks);
    }

    [Fact]
    public void 开新档时货物箱是空的()
    {
        var world = TestWorlds.NewGame(PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled), TestBags.Empty());

        Assert.True(world.Cargo.IsEmpty);
    }
}
