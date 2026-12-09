using Tinderhearth.Rules.Foundation.Maps;
using Xunit;

namespace Tinderhearth.Rules.Tests.Foundation;

/// <summary>
/// 在一张图上按 F（手柄是下面键）用哪一样：范围里离人最近的那一样，一样近按名字、再按门在前；一样都不在就不用。
/// </summary>
/// <remarks>
/// 规则在工作区根 desc/按键操作.md 的「在基地和城区里」。挑错不报错，表现是进了隔壁那栋楼、站在板跟前却出了门，
/// 所以每种情形各一条。F 不对地做事，跟前一样都没有时什么都不用，这一条也钉住。
/// </remarks>
public class InteractPickTests
{
    private static InteractPick.Candidate Door(string id, bool inReach, float distance = 16f) =>
        new(id, IsDoor: true, InReach: inReach, Distance: distance);

    private static InteractPick.Candidate Spot(string id, bool inReach, float distance = 16f) =>
        new(id, IsDoor: false, InReach: inReach, Distance: distance);

    private static InteractPick.Candidate? Pick(params InteractPick.Candidate[] candidates) => InteractPick.Pick(candidates);

    [Fact]
    public void 站在门口范围里_用门()
    {
        Assert.Equal("Tavern", Pick(Door("Tavern", inReach: true))?.Id);
    }

    [Fact]
    public void 站在委托板跟前_用板()
    {
        Assert.Equal("Board", Pick(Spot("Board", inReach: true))?.Id);
    }

    /// <summary>F 只用跟前的东西，不落到地上：对一格地做事是另一个键。</summary>
    [Fact]
    public void 哪一样的范围里都不在_什么都不用()
    {
        Assert.Null(Pick(Door("Tavern", inReach: false), Spot("Bed", inReach: false)));
    }

    [Fact]
    public void 图上一样能用的都没有_什么都不用()
    {
        Assert.Null(Pick());
    }

    [Theory]
    [InlineData(4f, 30f, "Board")]
    [InlineData(30f, 4f, "Door")]
    public void 几样都够得着_用离人最近的那一样(float boardDistance, float doorDistance, string expected)
    {
        Assert.Equal(
            expected,
            Pick(Spot("Board", inReach: true, distance: boardDistance), Door("Door", inReach: true, distance: doorDistance))?.Id);
    }

    /// <summary>离得近却不在范围里的不算：站在床边、门就在几步外，按 F 是睡。</summary>
    [Fact]
    public void 近的那一样不在范围里_用范围里的那一样()
    {
        Assert.Equal("Bed", Pick(Door("Door", inReach: false, distance: 4f), Spot("Bed", inReach: true, distance: 30f))?.Id);
    }

    [Fact]
    public void 一样近按名字挑_名字也一样门在前()
    {
        Assert.Equal("East", Pick(Door("West", inReach: true, distance: 8f), Door("East", inReach: true, distance: 8f))?.Id);
        Assert.True(Pick(Spot("Same", inReach: true, distance: 8f), Door("Same", inReach: true, distance: 8f))?.IsDoor);
    }

    [Fact]
    public void 同一个局面不管先后_每次挑同一样()
    {
        var a = Spot("Board", inReach: true, distance: 8f);
        var b = Door("Door", inReach: true, distance: 8f);
        var c = Spot("Bed", inReach: true, distance: 8f);

        Assert.Equal("Bed", Pick(a, b, c)?.Id);
        Assert.Equal("Bed", Pick(c, b, a)?.Id);
        Assert.Equal("Bed", Pick(b, a, c)?.Id);
    }
}
