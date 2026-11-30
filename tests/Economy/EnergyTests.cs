using System.Text.Json;
using System.Text.Json.Nodes;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>每个人的精力：上限从体质算、换算从配置读，扣了就少、扣不起就一点都不扣，回满之后人人都是上限。</summary>
/// <remarks>
/// 规则在工作区根 desc/经营规则.md 的「精力」与 desc/各类公式计算.md 的「精力」。配置的数是测试用值，
/// 工程里那一份只核读不读得进来。
/// </remarks>
public class EnergyTests
{
    private static readonly EnergyConfig Config = new() { CapBase = 40, CapPerConstitution = 6 };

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
        Assert.Equal(cap, Config.CapOf(TestCharacters.Definition("someone", constitution).Attributes));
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
        Assert.Throws<ArgumentOutOfRangeException>(() => new EnergyConfig { CapBase = 0, CapPerConstitution = 6 });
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
