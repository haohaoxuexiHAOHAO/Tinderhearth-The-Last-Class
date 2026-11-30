namespace Tinderhearth.Rules.Foundation.Maps;

/// <summary>朝一条出口推了多久：人在出口那一段里、朝外推着就往上加，松开、转开或走出那一段就从零再算，加够了换图，只换一次。</summary>
/// <remarks>
/// 规则在工作区根 desc/经营规则.md 的「在城区里走动」：要朝边界一直走约半秒才换图，轻轻碰到不会换。要推多久从配置读
/// （<see cref="MapConfig"/>）。推够那一帧之后接着推也不再回 true，要先松开或走开才重新算，所以推一回只换一次图。
/// </remarks>
public sealed class ExitPush
{
    /// <summary>推够多少秒才换图。</summary>
    /// <param name="holdSeconds">要为正。</param>
    public ExitPush(double holdSeconds)
    {
        HoldSeconds = holdSeconds > 0 && double.IsFinite(holdSeconds)
            ? holdSeconds
            : throw new ArgumentOutOfRangeException(nameof(holdSeconds), $"朝出口推多久才换图要为正，实际 {holdSeconds}");
    }

    /// <summary>推够多少秒才换图。</summary>
    public double HoldSeconds { get; }

    /// <summary>这一回已经推了多少秒。</summary>
    public double HeldSeconds { get; private set; }

    /// <summary>这一回推够了没有：推够那一帧起为 true，松开或走开之后回到 false。</summary>
    public bool Done { get; private set; }

    /// <summary>过一帧。推够了的那一帧回 true，其余各帧回 false。</summary>
    /// <param name="inReach">这一帧人在不在出口那一段里。</param>
    /// <param name="pushingOutward">这一帧朝不朝出口外面推（<see cref="CardinalDirections.IsPushedBy"/>）。</param>
    /// <param name="deltaSeconds">这一帧多长，秒，不得为负。</param>
    public bool Tick(bool inReach, bool pushingOutward, double deltaSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(deltaSeconds);
        if (!inReach || !pushingOutward)
        {
            Reset();
            return false;
        }

        if (Done)
        {
            return false;
        }

        HeldSeconds += deltaSeconds;
        Done = HeldSeconds >= HoldSeconds;
        return Done;
    }

    /// <summary>从零再算：换到这张图上、站到到达点时，各条出口都从这里起。</summary>
    public void Reset()
    {
        HeldSeconds = 0;
        Done = false;
    }
}
