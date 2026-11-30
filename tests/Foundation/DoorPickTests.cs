using Tinderhearth.Rules.Foundation.Maps;
using Xunit;

namespace Tinderhearth.Rules.Tests.Foundation;

/// <summary>按下进门那一下进哪一扇：要站在那扇门的门口范围里；鼠标右键还要指着它，手柄的交互键不看指针；几扇都算挑最近的。</summary>
/// <remarks>规则在设计仓 decisions/ADR-0027-进出室内改成点一下门.md。挑错不报错，表现是进了隔壁那栋楼，所以每种情形各一条。</remarks>
public class DoorPickTests
{
    private static DoorPick.Candidate Door(string id, bool inReach, bool underPointer = false, float distance = 16f) =>
        new(id, inReach, underPointer, distance);

    [Fact]
    public void 站在门口范围里右键指着那扇门_进它()
    {
        Assert.Equal("Tavern", DoorPick.Pick([Door("Tavern", inReach: true, underPointer: true)], withPointer: true));
    }

    [Fact]
    public void 门口范围外右键指着那扇门_不进()
    {
        Assert.Null(DoorPick.Pick([Door("Tavern", inReach: false, underPointer: true)], withPointer: true));
    }

    [Fact]
    public void 站在门口范围里右键却没指着门_不进()
    {
        Assert.Null(DoorPick.Pick([Door("Tavern", inReach: true, underPointer: false)], withPointer: true));
    }

    [Fact]
    public void 两扇门都在范围里_右键进指着的那一扇_不看哪扇近()
    {
        var picked = DoorPick.Pick(
            [Door("Near", inReach: true, underPointer: false, distance: 4f), Door("Far", inReach: true, underPointer: true, distance: 30f)],
            withPointer: true);

        Assert.Equal("Far", picked);
    }

    [Fact]
    public void 手柄的交互键不看指针_站在哪扇门的门口范围里就进哪扇()
    {
        Assert.Equal("Tavern", DoorPick.Pick([Door("Tavern", inReach: true, underPointer: false)], withPointer: false));
    }

    [Fact]
    public void 手柄的交互键_一扇门的范围都不在_不进()
    {
        Assert.Null(DoorPick.Pick([Door("Tavern", inReach: false)], withPointer: false));
    }

    [Fact]
    public void 两扇门的范围都在_手柄进离人近的那一扇()
    {
        var picked = DoorPick.Pick(
            [Door("Far", inReach: true, distance: 30f), Door("Near", inReach: true, distance: 4f)], withPointer: false);

        Assert.Equal("Near", picked);
    }

    [Fact]
    public void 一样近按名字挑_同一个局面每次挑同一扇()
    {
        var picked = DoorPick.Pick(
            [Door("West", inReach: true, distance: 8f), Door("East", inReach: true, distance: 8f)], withPointer: false);

        Assert.Equal("East", picked);
    }

    [Fact]
    public void 图上一扇门都没有_不进()
    {
        Assert.Null(DoorPick.Pick([], withPointer: true));
    }
}
