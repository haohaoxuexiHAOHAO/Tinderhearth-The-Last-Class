using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Combat;
using Tinderhearth.Rules.Tests.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 熬夜：22:00 起（含 22:00）睡下或被强制结束算熬夜，之前睡不算，不分轻重；只压第二天主角的精力上限，第二天按时睡，第三天回来；
/// 醒来的摘要写出少了几点（工作区根 desc/经营规则.md 的「作息与熬夜」与「每日结算」，desc/各类公式计算.md 的「精力」）。
/// </summary>
/// <remarks>配置是测试用的那一份（<see cref="TestEnergy"/>）；走的是游戏里那一串结算（<see cref="StandardSettlement"/>）。</remarks>
public class LateNightTests
{
    private const int FallowDays = 7;

    private static readonly EnergyConfig Config = TestEnergy.Config;
    private static readonly CharacterDefinition Jin = TestCharacters.Definition(CharacterDefinition.ProtagonistId, constitution: 5);
    private static readonly CharacterDefinition Student = TestCharacters.Definition("xuesheng", constitution: 5);

    private static DailySettlement Settlement() =>
        StandardSettlement.Create(
            DailySettlementTests.FieldCrops, TestCommissions.Content, TestCommissions.Students, TestEconomy.Config, Config, FallowDays,
            () => false, _ => { }, _ => { });

    /// <summary>一份停在这一刻的世界：从醒来那一刻往后推过来。</summary>
    private static CurrentWorld At(int hour, int minute)
    {
        var world = DailySettlementTests.FieldOn(new GameDate(1, Season.Spring, 3));
        world.AdvanceMinutes(ClockTime.At(hour, minute).Minutes - ClockTime.Wake.Minutes);
        return new CurrentWorld(world);
    }

    [Theory]
    [InlineData(DayEndSource.Sleep, 21, 59, false)]
    [InlineData(DayEndSource.Sleep, 22, 0, true)]
    [InlineData(DayEndSource.Sleep, 25, 0, true)]
    [InlineData(DayEndSource.ForcedEnd, 25, 30, true)]
    public void 这样结束算不算熬夜(DayEndSource source, int hour, int minute, bool upLate)
    {
        Assert.Equal(upLate, DayClock.CountsAsLateNight(source, ClockTime.At(hour, minute)));
    }

    /// <summary>21:59 睡、22:00 睡、被强制结束：第二天主角的上限各是多少，摘要写着少了几点；第二天按时睡，第三天回到满的。</summary>
    [Theory]
    [InlineData(21, 59, DayEndSource.Sleep, false)]
    [InlineData(22, 0, DayEndSource.Sleep, true)]
    [InlineData(25, 30, DayEndSource.ForcedEnd, true)]
    public void 几点睡算不算熬夜_只压第二天_第三天回来(int hour, int minute, DayEndSource source, bool upLate)
    {
        var full = Config.CapOf(Jin.Attributes, upLateLastNight: false);
        var world = At(hour, minute);

        var first = Settlement().EndDay(world, source);
        var secondDay = world.State.EnergyCapOf(Jin, Config);
        var second = Settlement().EndDay(world, DayEndSource.Sleep);
        var thirdDay = world.State.EnergyCapOf(Jin, Config);

        Assert.True(first.Advanced);
        Assert.True(second.Advanced);
        Assert.Equal(upLate ? full - Config.LateNightCapCut : full, secondDay);
        Assert.Equal(upLate ? Config.LateNightCapCut : 0, first.Summary!.LateNightCapCut);
        Assert.Equal(full, thirdDay);
        Assert.Equal(0, second.Summary!.LateNightCapCut);
    }

    /// <summary>熬了夜睡下：醒来精力回满到压低之后的上限。</summary>
    [Fact]
    public void 熬了夜醒来精力回满到压低之后的上限()
    {
        var world = At(23, 0);
        world.State.SpendEnergy(Jin, 40, Config);

        Settlement().EndDay(world, DayEndSource.Sleep);

        Assert.Equal(Config.CapOf(Jin.Attributes, upLateLastNight: true), world.State.EnergyLeftOf(Jin, Config));
    }

    /// <summary>不分轻重：连着两晚熬夜，第三天照样只低那一截，不叠。</summary>
    [Fact]
    public void 连着两晚熬夜不叠()
    {
        var world = At(23, 0);
        Settlement().EndDay(world, DayEndSource.Sleep);
        world.State.AdvanceMinutes(ClockTime.At(23, 0).Minutes - ClockTime.Wake.Minutes);

        var second = Settlement().EndDay(world, DayEndSource.Sleep);

        Assert.Equal(Config.CapOf(Jin.Attributes, upLateLastNight: true), world.State.EnergyCapOf(Jin, Config));
        Assert.Equal(Config.LateNightCapCut, second.Summary!.LateNightCapCut);
    }

    /// <summary>学生不熬夜：主角熬了夜，学生第二天的上限照旧。</summary>
    [Fact]
    public void 主角熬了夜_学生的上限照旧()
    {
        var world = At(23, 0);

        Settlement().EndDay(world, DayEndSource.Sleep);

        Assert.True(world.State.UpLateLastNight);
        Assert.Equal(Config.CapOf(Student.Attributes, upLateLastNight: false), world.State.EnergyCapOf(Student, Config));
    }
}
