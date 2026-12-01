using System.Text.Json;
using System.Text.Json.Nodes;
using Tinderhearth.Rules.Foundation.Maps;
using Xunit;

namespace Tinderhearth.Rules.Tests.Foundation;

/// <summary>朝出口推着走：推够配置里那么久才换图，轻轻碰到不换，松开、转开或走出那一段都从零再算，推一回只换一次。</summary>
/// <remarks>
/// 规则在工作区根 desc/经营规则.md 的「在城区里走动」。一帧取 0.125 秒，加几次都是准的，判得出差一帧；
/// 工程里那一份配置只核读不读得进来，推多久是手感量，作者实机再调。
/// </remarks>
public class ExitPushTests
{
    private const double Frame = 0.125;

    /// <summary>在出口那一段里朝外推着过这么多帧，交回推够了的是第几帧（从 1 数）；一直没推够是 0。</summary>
    private static int PushFor(ExitPush push, int frames)
    {
        for (var i = 1; i <= frames; i++)
        {
            if (push.Tick(inReach: true, pushingOutward: true, Frame))
            {
                return i;
            }
        }

        return 0;
    }

    [Theory]
    [InlineData(0.25, 2)]
    [InlineData(0.5, 4)]
    [InlineData(1.0, 8)]
    public void 一直推够配置里那么久才换(double hold, int frame)
    {
        Assert.Equal(frame, PushFor(new ExitPush(hold), frames: 20));
    }

    [Fact]
    public void 轻轻碰到不换()
    {
        var push = new ExitPush(0.5);

        Assert.Equal(0, PushFor(push, frames: 3));
        Assert.False(push.Done);
        Assert.Equal(0.375, push.HeldSeconds);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void 松开转开或走出那一段_都从零再算(bool inReach, bool pushingOutward)
    {
        var push = new ExitPush(0.5);
        Assert.Equal(0, PushFor(push, frames: 3));

        Assert.False(push.Tick(inReach, pushingOutward, Frame));

        Assert.Equal(0, push.HeldSeconds);
        Assert.Equal(0, PushFor(push, frames: 3));
        Assert.Equal(1, PushFor(push, frames: 1));
    }

    [Fact]
    public void 推够之后接着推不再换第二次_松开再推够才再换()
    {
        var push = new ExitPush(0.5);
        Assert.Equal(4, PushFor(push, frames: 4));

        Assert.Equal(0, PushFor(push, frames: 10));
        Assert.True(push.Done);

        push.Tick(inReach: true, pushingOutward: false, Frame);
        Assert.False(push.Done);
        Assert.Equal(4, PushFor(push, frames: 10));
    }

    [Fact]
    public void 换到一张图上从零算()
    {
        var push = new ExitPush(0.5);
        Assert.Equal(0, PushFor(push, frames: 3));

        push.Reset();

        Assert.Equal(0, push.HeldSeconds);
        Assert.Equal(4, PushFor(push, frames: 10));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-0.5)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void 推多久不为正被拒(double hold)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ExitPush(hold));
    }

    [Fact]
    public void 一帧的长度为负被拒()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ExitPush(0.5).Tick(inReach: true, pushingOutward: true, -Frame));
    }

    [Theory]
    [InlineData(CardinalDirection.North, 0f, -1f, true)]
    [InlineData(CardinalDirection.North, 0f, 1f, false)]
    [InlineData(CardinalDirection.North, 1f, 0f, false)]
    [InlineData(CardinalDirection.North, -0.7071f, -0.7071f, true)]
    [InlineData(CardinalDirection.North, 0.9f, -0.3f, false)]
    [InlineData(CardinalDirection.North, 0f, 0f, false)]
    [InlineData(CardinalDirection.East, 1f, 0f, true)]
    [InlineData(CardinalDirection.South, 0f, 1f, true)]
    [InlineData(CardinalDirection.West, -1f, 0f, true)]
    [InlineData(CardinalDirection.West, 1f, 0f, false)]
    public void 朝出口外推才算_斜着按算_沿着边走不算(CardinalDirection direction, float x, float y, bool pushed)
    {
        Assert.Equal(pushed, direction.IsPushedBy(x, y));
    }

    [Theory]
    [InlineData(CardinalDirection.North, 0, -1)]
    [InlineData(CardinalDirection.East, 1, 0)]
    [InlineData(CardinalDirection.South, 0, 1)]
    [InlineData(CardinalDirection.West, -1, 0)]
    public void 从出口进来时脸朝图里_与出图那一向相反(CardinalDirection direction, int x, int y)
    {
        Assert.Equal((x, y), direction.Step());
        Assert.Equal((-x, -y), direction.Opposite());
    }

    [Fact]
    public void 出口朝哪一向没选_当场报错()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CardinalDirection.NotSet.Step());
        Assert.Throws<ArgumentOutOfRangeException>(() => CardinalDirection.NotSet.IsPushedBy(0f, -1f));
    }

    [Fact]
    public void 工程里那一份配置读得进来()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "config", "maps.json");

        var config = MapConfig.Parse(File.ReadAllText(path));

        Assert.True(config.ExitHoldSeconds > 0);
    }

    [Theory]
    [InlineData("exitHoldSeconds")]
    [InlineData("loadingMinSeconds")]
    [InlineData("defeatBlackoutSeconds")]
    public void 配置缺一格载入被拒并点名(string key)
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "config", "maps.json");
        var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        Assert.True(json.Remove(key));

        var e = Assert.Throws<JsonException>(() => MapConfig.Parse(json.ToJsonString()));

        Assert.Contains(key, e.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-0.5)]
    public void 配置里推多久不为正被拒(double hold)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new MapConfig { ExitHoldSeconds = hold, LoadingMinSeconds = 1, DefeatBlackoutSeconds = 1 });
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    public void 配置里加载页停多久不为正被拒(double seconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new MapConfig { ExitHoldSeconds = 0.5, LoadingMinSeconds = seconds, DefeatBlackoutSeconds = 1 });
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    public void 配置里打输了黑屏停多久不为正被拒(double seconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new MapConfig { ExitHoldSeconds = 0.5, LoadingMinSeconds = 1, DefeatBlackoutSeconds = seconds });
    }
}
