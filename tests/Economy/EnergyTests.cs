using System.Text.Json;
using System.Text.Json.Nodes;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>每个人的精力：上限从体质算、换算从配置读，主角熬了夜低一截；扣了就少、扣不起就一点都不扣，回满之后人人都是上限。</summary>
/// <remarks>
/// 规则在工作区根 desc/经营规则.md 的「精力」与 desc/各类公式计算.md 的「精力」。配置的数是测试用值，
/// 工程里那一份只核读不读得进来。
/// </remarks>
public class EnergyTests
{
    private static readonly EnergyConfig Config = TestEnergy.Config;

    private static readonly CharacterDefinition Jin = TestCharacters.Definition("jin", constitution: 5);
    private static readonly CharacterDefinition Student = TestCharacters.Definition("xuesheng", constitution: 3);

    private static WorldState World() =>
        TestWorlds.On(Calendar.StartDate, PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled), TestBags.Empty());

    [Theory]
    [InlineData(0, 40)]
    [InlineData(5, 70)]
    [InlineData(9, 94)]
    public void 精力上限是底数加上每点体质给的乘体质(int constitution, int cap)
    {
        Assert.Equal(cap, Config.CapOf(TestCharacters.Definition("someone", constitution).Attributes, upLateLastNight: false));
    }

    [Fact]
    public void 工程里那一份配置读得进来()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "config", "energy.json");

        var config = EnergyConfig.Parse(File.ReadAllText(path));

        Assert.True(config.CapBase > 0);
    }

    [Theory]
    [InlineData("capBase")]
    [InlineData("capPerConstitution")]
    [InlineData("lateNightCapCut")]
    [InlineData("clearEnergy")]
    [InlineData("tillEnergy")]
    [InlineData("plantEnergy")]
    [InlineData("waterEnergy")]
    [InlineData("harvestEnergy")]
    [InlineData("physicalDiscountBase")]
    [InlineData("physicalDiscountPerStrength")]
    [InlineData("physicalDiscountMax")]
    public void 配置缺一格载入被拒并点名那一格(string key)
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "config", "energy.json");
        var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        Assert.True(json.Remove(key));

        var e = Assert.Throws<JsonException>(() => EnergyConfig.Parse(json.ToJsonString()));

        Assert.Contains(key, e.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void 底数不为正被拒()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TestEnergy.Config with { CapBase = 0 });
    }

    /// <summary>熬夜压低的点数不得为负，照表扣的每一样至少 1，折扣的底数与上界在 0 到 1 之间、不含 1，每点力量给的不得为负。</summary>
    [Fact]
    public void 熬夜与亲自干活那几格写坏了被拒()
    {
        var c = TestEnergy.Config;
        Assert.Throws<ArgumentOutOfRangeException>(() => c with { LateNightCapCut = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => c with { ClearEnergy = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => c with { TillEnergy = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => c with { PlantEnergy = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => c with { WaterEnergy = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => c with { HarvestEnergy = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => c with { PhysicalDiscountBase = -0.1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => c with { PhysicalDiscountBase = 1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => c with { PhysicalDiscountPerStrength = -0.01 });
        Assert.Throws<ArgumentOutOfRangeException>(() => c with { PhysicalDiscountPerStrength = double.NaN });
        Assert.Throws<ArgumentOutOfRangeException>(() => c with { PhysicalDiscountMax = 1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => c with { PhysicalDiscountMax = double.NaN });
    }

    /// <summary>主角昨晚熬了夜：今天他的上限压低熬夜那一项，学生照旧；还剩的跟着少。</summary>
    [Fact]
    public void 熬了夜主角的上限压低熬夜那一项_学生照旧()
    {
        var world = World();
        world.SetUpLateLastNight(true);

        Assert.Equal(70 - Config.LateNightCapCut, world.EnergyCapOf(Jin, Config));
        Assert.Equal(70 - Config.LateNightCapCut, world.EnergyLeftOf(Jin, Config));
        Assert.Equal(58, world.EnergyCapOf(Student, Config));
    }

    /// <summary>熬夜压低的比体质给的还多：上限是 0，不是负数。</summary>
    [Fact]
    public void 熬夜压低的比体质给的多_上限是零()
    {
        var config = Config with { LateNightCapCut = 100 };

        Assert.Equal(0, config.CapOf(Jin.Attributes, upLateLastNight: true));
    }

    [Fact]
    public void 醒来那一刻谁都是满的()
    {
        var world = World();

        Assert.Equal(ClockTime.Wake, world.Time);
        Assert.Equal(70, world.EnergyLeftOf(Jin, Config));
        Assert.Equal(58, world.EnergyLeftOf(Student, Config));
    }

    [Fact]
    public void 扣了几点就少几点_各人各算()
    {
        var world = World();

        world.SpendEnergy(Jin, 25, Config);
        world.SpendEnergy(Jin, 5, Config);

        Assert.Equal(40, world.EnergyLeftOf(Jin, Config));
        Assert.Equal(58, world.EnergyLeftOf(Student, Config));
    }

    [Fact]
    public void 扣的比剩下的多被拒_一点都不扣()
    {
        var world = World();
        world.SpendEnergy(Student, 50, Config);

        var e = Assert.Throws<InvalidOperationException>(() => world.SpendEnergy(Student, 9, Config));

        Assert.Contains("只剩 8 点", e.Message);
        Assert.Equal(8, world.EnergyLeftOf(Student, Config));
    }

    [Fact]
    public void 回满之后人人都是上限()
    {
        var world = World();
        world.SpendEnergy(Jin, 70, Config);
        world.SpendEnergy(Student, 1, Config);

        world.Energy.RestoreAll();

        Assert.Equal(70, world.EnergyLeftOf(Jin, Config));
        Assert.Equal(58, world.EnergyLeftOf(Student, Config));
    }

    [Fact]
    public void 往后推几小时现在就晚几小时()
    {
        var world = World();

        world.AdvanceHours(4);

        Assert.Equal(ClockTime.At(10, 30), world.Time);
    }
}
