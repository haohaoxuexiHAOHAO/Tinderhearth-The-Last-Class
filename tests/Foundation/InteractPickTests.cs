using Tinderhearth.Rules.Foundation.Maps;
using Xunit;

namespace Tinderhearth.Rules.Tests.Foundation;

/// <summary>
/// 在一张图上按下那一下落到谁身上：进门要站在门口范围里，右键还要指着那扇门；委托板这类东西站在跟前按交互键就用；
/// 键鼠的交互键不进门、右键不开板；手柄的交互键门与板一起比，挑近的。
/// </summary>
/// <remarks>
/// 门的规则在设计仓 decisions/ADR-0027-进出室内改成点一下门.md。挑错不报错，表现是进了隔壁那栋楼、或者站在板跟前却出了门，所以每种情形各一条。
/// </remarks>
public class InteractPickTests
{
    private static InteractPick.Candidate Door(string id, bool inReach, bool underPointer = false, float distance = 16f) =>
        new(id, IsDoor: true, InReach: inReach, UnderPointer: underPointer, Distance: distance);

    private static InteractPick.Candidate Spot(string id, bool inReach, float distance = 16f) =>
        new(id, IsDoor: false, InReach: inReach, UnderPointer: false, Distance: distance);

    private static string? Picked(InteractPick.Press press, params InteractPick.Candidate[] candidates) =>
        InteractPick.Pick(candidates, press)?.Id;

    [Fact]
    public void 站在门口范围里右键指着那扇门_进它()
    {
        Assert.Equal("Tavern", Picked(InteractPick.Press.EnterClick, Door("Tavern", inReach: true, underPointer: true)));
    }

    [Fact]
    public void 门口范围外右键指着那扇门_不进()
    {
        Assert.Null(Picked(InteractPick.Press.EnterClick, Door("Tavern", inReach: false, underPointer: true)));
    }

    [Fact]
    public void 站在门口范围里右键却没指着门_不进()
    {
        Assert.Null(Picked(InteractPick.Press.EnterClick, Door("Tavern", inReach: true, underPointer: false)));
    }

    [Fact]
    public void 两扇门都在范围里_右键进指着的那一扇_不看哪扇近()
    {
        var picked = Picked(
            InteractPick.Press.EnterClick,
            Door("Near", inReach: true, underPointer: false, distance: 4f),
            Door("Far", inReach: true, underPointer: true, distance: 30f));

        Assert.Equal("Far", picked);
    }

    [Fact]
    public void 手柄的交互键不看指针_站在哪扇门的门口范围里就进哪扇()
    {
        Assert.Equal("Tavern", Picked(InteractPick.Press.GamepadInteract, Door("Tavern", inReach: true, underPointer: false)));
    }

    [Fact]
    public void 手柄的交互键_一扇门的范围都不在_不进()
    {
        Assert.Null(Picked(InteractPick.Press.GamepadInteract, Door("Tavern", inReach: false)));
    }

    [Fact]
    public void 两扇门的范围都在_手柄进离人近的那一扇()
    {
        var picked = Picked(
            InteractPick.Press.GamepadInteract, Door("Far", inReach: true, distance: 30f), Door("Near", inReach: true, distance: 4f));

        Assert.Equal("Near", picked);
    }

    [Fact]
    public void 一样近按名字挑_同一个局面每次挑同一扇()
    {
        var picked = Picked(
            InteractPick.Press.GamepadInteract, Door("West", inReach: true, distance: 8f), Door("East", inReach: true, distance: 8f));

        Assert.Equal("East", picked);
    }

    [Fact]
    public void 图上一扇门都没有_不进()
    {
        Assert.Null(Picked(InteractPick.Press.EnterClick));
    }

    [Fact]
    public void 站在委托板跟前按交互键_用它()
    {
        Assert.Equal("Board", Picked(InteractPick.Press.InteractKey, Spot("Board", inReach: true)));
    }

    [Fact]
    public void 离委托板远了按交互键_什么都不发生()
    {
        Assert.Null(Picked(InteractPick.Press.InteractKey, Spot("Board", inReach: false)));
    }

    /// <summary>键鼠的交互键是左键与 F：左键是锄地那一下，进门用右键，所以它从不进门。</summary>
    [Fact]
    public void 键鼠的交互键不进门_站在门口按也不进()
    {
        Assert.Null(Picked(InteractPick.Press.InteractKey, Door("Door", inReach: true, underPointer: true)));
    }

    [Fact]
    public void 右键只进门_站在委托板跟前右键不开板()
    {
        var board = new InteractPick.Candidate("Board", IsDoor: false, InReach: true, UnderPointer: true, Distance: 4f);

        Assert.Null(Picked(InteractPick.Press.EnterClick, board));
    }

    [Fact]
    public void 委托板与门都够得着_键鼠的交互键开板_右键进门()
    {
        var board = Spot("Board", inReach: true, distance: 20f);
        var door = Door("Door", inReach: true, underPointer: true, distance: 4f);

        Assert.Equal("Board", Picked(InteractPick.Press.InteractKey, board, door));
        Assert.Equal("Door", Picked(InteractPick.Press.EnterClick, board, door));
    }

    [Theory]
    [InlineData(4f, 30f, "Board")]
    [InlineData(30f, 4f, "Door")]
    public void 委托板与门都够得着_手柄的交互键挑离人近的那一样(float boardDistance, float doorDistance, string expected)
    {
        var picked = Picked(
            InteractPick.Press.GamepadInteract,
            Spot("Board", inReach: true, distance: boardDistance),
            Door("Door", inReach: true, distance: doorDistance));

        Assert.Equal(expected, picked);
    }

    [Fact]
    public void 委托板与门一样近_手柄按名字挑()
    {
        var picked = Picked(
            InteractPick.Press.GamepadInteract, Door("Door", inReach: true, distance: 8f), Spot("Board", inReach: true, distance: 8f));

        Assert.Equal("Board", picked);
    }

    [Fact]
    public void 挑中的是门还是别的东西_交回来时写着()
    {
        var picked = InteractPick.Pick([Spot("Board", inReach: true)], InteractPick.Press.GamepadInteract);

        Assert.NotNull(picked);
        Assert.False(picked.Value.IsDoor);
    }
}
