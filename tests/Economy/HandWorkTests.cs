using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 主角亲自干地里的活花精力：每一样照表扣，开荒与种植那四样都是体力活、力量越高扣得越少、至少扣 1 点，清枯株不扣；
/// 不事先查够不够，还剩就做得了、扣到 0 为止，剩 0 时要扣精力的那几样做不了
/// （工作区根 desc/经营规则.md 的「精力」与「主角亲自干活」，desc/各类公式计算.md 的「精力」）。
/// </summary>
/// <remarks>
/// 配置是测试用的那一份（<see cref="TestEnergy"/>）：照表开荒 10、锄地 8、播种 2、浇水 3、收获 5，体力活每点力量少扣一成、最多五成。
/// 挑的力量都让打完折的数离 .5 远，或者正好是二进制里写得准的 .5，免得浮点差一丝换了舍入的方向。
/// </remarks>
public class HandWorkTests
{
    private static readonly EnergyConfig Config = TestEnergy.Config;

    /// <summary>主角，力量是这么多，体质 5：上限 70。</summary>
    private static CharacterDefinition Jin(int strength) =>
        TestCharacters.Definition(CharacterDefinition.ProtagonistId, constitution: 5) with
        {
            Attributes = new CharacterAttributes { Strength = strength, Agility = 1, Constitution = 5, Intellect = 1 },
        };

    private static WorldState World() =>
        TestWorlds.On(Calendar.StartDate, PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled), TestBags.Empty());

    /// <summary>力量是 0：体力活不打折，每一样就是表上那个数；清枯株不扣。</summary>
    [Theory]
    [InlineData(PlotWork.Clear, 10)]
    [InlineData(PlotWork.Till, 8)]
    [InlineData(PlotWork.Plant, 2)]
    [InlineData(PlotWork.Water, 3)]
    [InlineData(PlotWork.Harvest, 5)]
    [InlineData(PlotWork.ClearWithered, 0)]
    public void 每一样照表扣_清枯株不扣(PlotWork work, int cost)
    {
        Assert.Equal(cost, Config.WorkCostOf(work, Jin(0).Attributes));
    }

    /// <summary>体力活每点力量少扣一成，到五成为止，四舍五入（1.5 进成 2、2.5 进成 3）。</summary>
    [Theory]
    [InlineData(PlotWork.Clear, 2, 8)]
    [InlineData(PlotWork.Clear, 9, 5)]
    [InlineData(PlotWork.Till, 3, 6)]
    [InlineData(PlotWork.Plant, 5, 1)]
    [InlineData(PlotWork.Water, 5, 2)]
    [InlineData(PlotWork.Harvest, 4, 3)]
    [InlineData(PlotWork.Harvest, 5, 3)]
    public void 体力活力量越高扣得越少_到五成为止(PlotWork work, int strength, int cost)
    {
        Assert.Equal(cost, Config.WorkCostOf(work, Jin(strength).Attributes));
    }

    /// <summary>开荒与种植那四样（锄地、播种、浇水、收获）都是体力活；清枯株不扣精力，不算。</summary>
    [Theory]
    [InlineData(PlotWork.Clear, true)]
    [InlineData(PlotWork.Till, true)]
    [InlineData(PlotWork.Plant, true)]
    [InlineData(PlotWork.Water, true)]
    [InlineData(PlotWork.Harvest, true)]
    [InlineData(PlotWork.ClearWithered, false)]
    public void 开荒与种植那四样是体力活_清枯株不是(PlotWork work, bool physical)
    {
        Assert.Equal(physical, work.IsPhysical());
    }

    /// <summary>打完折不到半点：照样扣 1 点。</summary>
    [Fact]
    public void 体力活再怎么打折也至少扣一点()
    {
        var config = Config with { HarvestEnergy = 1, PhysicalDiscountPerStrength = 0.2, PhysicalDiscountMax = 0.9 };

        Assert.Equal(1, config.WorkCostOf(PlotWork.Harvest, Jin(9).Attributes));
    }

    /// <summary>做成一下扣一笔，各样照表：锄一格、播一格，还剩 70 − 8 − 2。</summary>
    [Fact]
    public void 做成一下扣一笔()
    {
        var world = World();
        var jin = Jin(0);

        var tilled = HandWork.Pay(PlotWork.Till, world, jin, Config);
        var planted = HandWork.Pay(PlotWork.Plant, world, jin, Config);

        Assert.Equal((8, 2), (tilled, planted));
        Assert.Equal(60, world.EnergyLeftOf(jin, Config));
    }

    /// <summary>不事先查够不够：只剩 1 点也开得了荒，这一下扣到 0 为止。</summary>
    [Fact]
    public void 只剩一点也做得了_这一下扣到零为止()
    {
        var world = World();
        var jin = Jin(0);
        world.SpendEnergy(jin, 69, Config);

        var can = HandWork.HasEnergyFor(PlotWork.Clear, world, jin, Config);
        var paid = HandWork.Pay(PlotWork.Clear, world, jin, Config);

        Assert.True(can);
        Assert.Equal(1, paid);
        Assert.Equal(0, world.EnergyLeftOf(jin, Config));
    }

    /// <summary>精力用光了：要扣精力的那几样都做不了。</summary>
    [Theory]
    [InlineData(PlotWork.Clear)]
    [InlineData(PlotWork.Till)]
    [InlineData(PlotWork.Plant)]
    [InlineData(PlotWork.Water)]
    [InlineData(PlotWork.Harvest)]
    public void 剩零时要扣精力的那几样做不了(PlotWork work)
    {
        var world = World();
        var jin = Jin(0);
        world.SpendEnergy(jin, 70, Config);

        Assert.False(HandWork.HasEnergyFor(work, world, jin, Config));
    }

    /// <summary>清枯株不花精力：剩 0 也照做，一点都不扣。</summary>
    [Fact]
    public void 剩零时清枯株照做_一点都不扣()
    {
        var world = World();
        var jin = Jin(0);
        world.SpendEnergy(jin, 70, Config);

        var can = HandWork.HasEnergyFor(PlotWork.ClearWithered, world, jin, Config);
        var paid = HandWork.Pay(PlotWork.ClearWithered, world, jin, Config);

        Assert.True(can);
        Assert.Equal(0, paid);
    }

    /// <summary>昨晚熬了夜：扣到 0 为止看的是压低之后的上限。</summary>
    [Fact]
    public void 熬了夜的那一天扣到压低之后的上限为止()
    {
        var world = World();
        var jin = Jin(0);
        world.SetUpLateLastNight(true);
        world.SpendEnergy(jin, 70 - Config.LateNightCapCut - 1, Config);

        var paid = HandWork.Pay(PlotWork.Clear, world, jin, Config);

        Assert.Equal(1, paid);
        Assert.Equal(0, world.EnergyLeftOf(jin, Config));
    }

    /// <summary>亲自干活的是主角：交一个学生进来是调用方的错，当场抛，一点都不扣。</summary>
    [Fact]
    public void 交进来的不是主角就抛()
    {
        var world = World();
        var student = TestCharacters.Definition("xuesheng", constitution: 5);

        Assert.Throws<ArgumentException>(() => HandWork.Pay(PlotWork.Till, world, student, Config));
        Assert.Throws<ArgumentException>(() => HandWork.HasEnergyFor(PlotWork.Till, world, student, Config));
        Assert.Equal(0, world.Energy.SpentBy("xuesheng"));
    }
}
