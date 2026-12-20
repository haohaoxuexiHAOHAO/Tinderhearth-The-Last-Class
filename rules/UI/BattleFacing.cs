namespace Tinderhearth.Rules.UI;

/// <summary>战斗里一个人朝哪边：只有朝左、朝右，各画一张图，代码不翻转。</summary>
/// <remarks>理由在设计仓 decisions/ADR-0042-战斗里每人画朝左朝右两张图.md。</remarks>
public enum BattleFacing
{
    Left,
    Right,
}

/// <summary>战斗里什么时候转身：横着挪才转，竖着走不转；开打时朝对方那一边。</summary>
/// <remarks>
/// 判在这里，是因为它错了不报错：竖着走一格也转身，人就左右乱翻；开打时背对着敌人，也只是看着别扭。
/// </remarks>
public static class BattleFacings
{
    /// <summary>横着挪了 <paramref name="dx"/> 之后朝哪：往右朝右，往左朝左，正上正下照旧朝 <paramref name="now"/>。</summary>
    /// <remarks>走一格与朝人冲一下都照它。斜着挪的横着有分量，照横的那一半转。</remarks>
    public static BattleFacing After(BattleFacing now, int dx) => dx switch
    {
        > 0 => BattleFacing.Right,
        < 0 => BattleFacing.Left,
        _ => now,
    };

    /// <summary>开打时朝哪：对方那几个人站的列平均落在他左边就朝左，否则朝右；正好齐平、对方没人也朝右。</summary>
    /// <param name="x">他站的那一格是第几列。</param>
    /// <param name="opponentXs">对方每个人站的那一格是第几列。</param>
    public static BattleFacing AtStart(int x, IReadOnlyCollection<int> opponentXs)
    {
        ArgumentNullException.ThrowIfNull(opponentXs);
        var sum = opponentXs.Sum(column => (long)column);
        return sum < (long)x * opponentXs.Count ? BattleFacing.Left : BattleFacing.Right;
    }
}
