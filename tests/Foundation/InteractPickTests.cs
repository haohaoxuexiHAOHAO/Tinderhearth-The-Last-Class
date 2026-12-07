using Tinderhearth.Rules.Foundation.Maps;
using Xunit;

namespace Tinderhearth.Rules.Tests.Foundation;

/// <summary>
/// 在一张图上按交互键那一下落到哪：按键（F、手柄的交互键）用范围里离人最近的那一样，一样都不在就落到地上；
/// 鼠标左键照指着的那一样，够不着就什么都不做，没指着东西就落到地上；按键提示出在按键会用的那一样上。
/// </summary>
/// <remarks>
/// 规则在工作区根 desc/按键操作.md 的「在基地和城区里」。挑错不报错，表现是进了隔壁那栋楼、站在板跟前却出了门，
/// 或者站在床边点地却睡了，所以每种情形各一条。
/// </remarks>
public class InteractPickTests
{
    private static InteractPick.Candidate Door(string id, bool inReach, bool underPointer = false, float distance = 16f) =>
        new(id, IsDoor: true, InReach: inReach, UnderPointer: underPointer, Distance: distance);

    private static InteractPick.Candidate Spot(string id, bool inReach, bool underPointer = false, float distance = 16f) =>
        new(id, IsDoor: false, InReach: inReach, UnderPointer: underPointer, Distance: distance);

    private static InteractPick.Choice Pick(InteractPick.Press press, params InteractPick.Candidate[] candidates) =>
        InteractPick.Pick(candidates, press);

    private static void AssertThing(string expected, InteractPick.Choice choice)
    {
        Assert.Equal(InteractPick.Target.Thing, choice.Target);
        Assert.Equal(expected, choice.Thing?.Id);
    }

    private static void AssertGround(InteractPick.Choice choice)
    {
        Assert.Equal(InteractPick.Target.Ground, choice.Target);
        Assert.Null(choice.Thing);
    }

    [Fact]
    public void 站在门口范围里按键_进门()
    {
        AssertThing("Tavern", Pick(InteractPick.Press.Key, Door("Tavern", inReach: true)));
    }

    [Fact]
    public void 站在委托板跟前按键_开板()
    {
        AssertThing("Board", Pick(InteractPick.Press.Key, Spot("Board", inReach: true)));
    }

    [Fact]
    public void 哪一样的范围里都不在_按键落到地上()
    {
        AssertGround(Pick(InteractPick.Press.Key, Door("Tavern", inReach: false), Spot("Bed", inReach: false)));
    }

    [Fact]
    public void 图上一样能用的都没有_按键与点都落到地上()
    {
        AssertGround(Pick(InteractPick.Press.Key));
        AssertGround(Pick(InteractPick.Press.Pointer));
    }

    /// <summary>按键不看指针：指着门而人站在床边，按键照旧是床。</summary>
    [Fact]
    public void 按键不看指针()
    {
        AssertThing(
            "Bed",
            Pick(InteractPick.Press.Key, Spot("Bed", inReach: true), Door("Door", inReach: false, underPointer: true)));
    }

    [Theory]
    [InlineData(4f, 30f, "Board")]
    [InlineData(30f, 4f, "Door")]
    public void 几样都够得着_按键用离人最近的那一样(float boardDistance, float doorDistance, string expected)
    {
        AssertThing(
            expected,
            Pick(
                InteractPick.Press.Key,
                Spot("Board", inReach: true, distance: boardDistance),
                Door("Door", inReach: true, distance: doorDistance)));
    }

    [Fact]
    public void 一样近按名字挑_名字也一样门在前()
    {
        AssertThing(
            "East",
            Pick(InteractPick.Press.Key, Door("West", inReach: true, distance: 8f), Door("East", inReach: true, distance: 8f)));

        var choice = Pick(InteractPick.Press.Key, Spot("Same", inReach: true, distance: 8f), Door("Same", inReach: true, distance: 8f));
        Assert.True(choice.Thing?.IsDoor);
    }

    [Fact]
    public void 同一个局面不管先后_每次挑同一样()
    {
        var a = Spot("Board", inReach: true, distance: 8f);
        var b = Door("Door", inReach: true, distance: 8f);
        var c = Spot("Bed", inReach: true, distance: 8f);

        AssertThing("Bed", Pick(InteractPick.Press.Key, a, b, c));
        AssertThing("Bed", Pick(InteractPick.Press.Key, c, b, a));
        AssertThing("Bed", Pick(InteractPick.Press.Key, b, a, c));
    }

    [Fact]
    public void 鼠标点够得着的门_进门()
    {
        AssertThing("Tavern", Pick(InteractPick.Press.Pointer, Door("Tavern", inReach: true, underPointer: true)));
    }

    /// <summary>屏幕上看得到就点得动，等于一次免费传送；也不落到它底下那一格上。</summary>
    [Fact]
    public void 鼠标点够不着的那一样_什么都不做_也不落到地上()
    {
        var choice = Pick(InteractPick.Press.Pointer, Door("Tavern", inReach: false, underPointer: true));

        Assert.Equal(InteractPick.Target.Nothing, choice.Target);
        Assert.Equal("Tavern", choice.Thing?.Id);
    }

    /// <summary>站在床的范围里点一格地，锄的是那一格，不是睡。</summary>
    [Fact]
    public void 鼠标没指着东西_落到地上_站在床边也一样()
    {
        AssertGround(Pick(InteractPick.Press.Pointer, Spot("Bed", inReach: true, underPointer: false)));
    }

    [Fact]
    public void 鼠标指着两样_用够得着的那一样_不看哪样近()
    {
        AssertThing(
            "Far",
            Pick(
                InteractPick.Press.Pointer,
                Spot("Near", inReach: false, underPointer: true, distance: 4f),
                Spot("Far", inReach: true, underPointer: true, distance: 30f)));
    }

    [Fact]
    public void 鼠标指着两样都够得着_用近的那一样()
    {
        AssertThing(
            "Near",
            Pick(
                InteractPick.Press.Pointer,
                Spot("Far", inReach: true, underPointer: true, distance: 30f),
                Door("Near", inReach: true, underPointer: true, distance: 4f)));
    }

    [Fact]
    public void 鼠标只认指着的那一样_范围里别的不算()
    {
        AssertThing(
            "Board",
            Pick(
                InteractPick.Press.Pointer,
                Door("Door", inReach: true, distance: 4f),
                Spot("Board", inReach: true, underPointer: true, distance: 30f)));
    }

    [Fact]
    public void 按键提示出在按键会用的那一样上()
    {
        InteractPick.Candidate[] near = [Spot("Board", inReach: true, distance: 20f), Door("Door", inReach: true, distance: 4f)];
        InteractPick.Candidate[] far = [Spot("Board", inReach: false), Door("Door", inReach: false)];

        Assert.Equal("Door", InteractPick.Prompted(near)?.Id);
        Assert.Equal(Pick(InteractPick.Press.Key, near).Thing, InteractPick.Prompted(near));
        Assert.Null(InteractPick.Prompted(far));
    }
}
