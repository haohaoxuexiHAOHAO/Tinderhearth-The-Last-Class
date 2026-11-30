namespace Tinderhearth.Rules.Foundation.Maps;

/// <summary>一条出口朝哪一向出图：人要朝这一向推着走才换图。</summary>
/// <remarks>排在第一个的 <see cref="NotSet"/> 是「还没选」：检查器里这一格没选就是它，载入时当场报错，不拿哪一向当默认。</remarks>
public enum ExitDirection
{
    NotSet,
    North,
    East,
    South,
    West,
}

/// <summary>出口朝向的几样算法。</summary>
public static class ExitDirections
{
    /// <summary>朝这一向走一格，横纵各挪几格。纵向往下为正，与引擎的屏幕坐标一样，所以北是 (0, -1)。</summary>
    public static (int X, int Y) Step(this ExitDirection direction) => direction switch
    {
        ExitDirection.North => (0, -1),
        ExitDirection.East => (1, 0),
        ExitDirection.South => (0, 1),
        ExitDirection.West => (-1, 0),
        _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, "出口朝哪一向还没选"),
    };

    /// <summary>从这条出口进到图里时脸朝哪一向：与出图那一向相反，朝着图里。</summary>
    public static (int X, int Y) Inward(this ExitDirection direction)
    {
        var (x, y) = direction.Step();
        return (-x, -y);
    }

    /// <summary>这一下移动算不算朝这一向推：朝这一向的分量为正，而且不比横着的那一向小。</summary>
    /// <remarks>
    /// 斜着按（两向一样大）算推着：键盘上同时按上与左，走得也是往上。横着贴着边走不算，不然沿着图边走过出口那一段也会换图。
    /// 两个分量是输入门面给的移动方向（<c>InputRouter.MoveDirection</c>），纵向往下为正。
    /// </remarks>
    public static bool IsPushedBy(this ExitDirection direction, float moveX, float moveY)
    {
        var (x, y) = direction.Step();
        var outward = (moveX * x) + (moveY * y);
        var sideways = Math.Abs(moveX * y) + Math.Abs(moveY * x);
        return outward > 0f && outward >= sideways;
    }
}
