using Tinderhearth.Rules.Economy;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 家旁边的货物箱：送进来的先摞到同种同品质、没满的那几堆上，摞满了另起一堆；装不满；不在册、品质对不上的送不进来；
/// 读回来时每一堆都核过；复制出来的与原件不共用。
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
    public void 品质不同的不摞在一起_按送来的先后排()
    {
        var box = new CargoBox();

        box.Deliver(TestBags.Turnip, TestBags.Common, 3, TestBags.Items);
        box.Deliver(TestBags.TurnipSeed, null, 2, TestBags.Items);
        box.Deliver(TestBags.Turnip, TestBags.Mutated, 1, TestBags.Items);
        box.Deliver(TestBags.Turnip, TestBags.Common, 4, TestBags.Items);

        Assert.Equal(
            [
                new CargoStack(TestBags.Turnip, TestBags.Common, 7),
                new CargoStack(TestBags.TurnipSeed, null, 2),
                new CargoStack(TestBags.Turnip, TestBags.Mutated, 1),
            ],
            box.Stacks);
    }

    [Theory]
    [InlineData("missing", null)]
    [InlineData(TestBags.Turnip, null)]
    [InlineData(TestBags.TurnipSeed, TestBags.Common)]
    [InlineData(TestBags.Turnip, "missing")]
    public void 不在册或品质对不上的送不进来_箱里一件不多(string itemId, string? qualityId)
    {
        var box = new CargoBox();
        box.Deliver(TestBags.TurnipSeed, null, 1, TestBags.Items);

        Assert.Throws<ArgumentException>(() => box.Deliver(itemId, qualityId, 1, TestBags.Items));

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
        CargoStack[] good = [new(TestBags.TurnipSeed, null, 5), new(TestBags.Turnip, TestBags.Common, StackLimit)];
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
    public void 开新档时货物箱是空的()
    {
        var world = TestWorlds.NewGame(PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled), TestBags.Empty());

        Assert.True(world.Cargo.IsEmpty);
    }
}
