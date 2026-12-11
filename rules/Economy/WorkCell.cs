namespace Tinderhearth.Rules.Economy;

/// <summary>对一格地做事那一下做的是哪一格：人做哪一格，就朝着哪一格。</summary>
/// <remarks>
/// 手柄上一直是人面前那一格。键鼠上鼠标点着人上下左右挨着的那一格，就做那一格，人先转过去；点在别处（远处、斜角、
/// 脚下），做的还是人面前那一格，人不转。所以人朝哪与做的是哪一格总对得上，点远了也不会没反应。
/// 规则在工作区根 desc/按键操作.md 的「在基地和城区里」，照的是星露谷键鼠上的做法；怎么搭在设计仓 design/界面系统.md 的「当前操作格」一节。
///
/// 斜角不算挨着：人只有上下左右四个朝向，指斜角时没有朝向可转，画面上会变成身子朝正面、手在斜着锄。
/// 脚下那一格也不算：人朝不了自己站的那一格。
/// </remarks>
public static class WorkCell
{
    /// <summary>这一下做哪一格。做的时候人朝着它：它减去人站的那一格，就是人该朝的那一向。</summary>
    /// <param name="player">人站在哪一格。</param>
    /// <param name="front">人面前那一格：人站的那一格往他朝的那一向走一格。</param>
    /// <param name="pointer">鼠标指着哪一格；用手柄时没有，是 <c>null</c>。</param>
    public static GridCell Of(GridCell player, GridCell front, GridCell? pointer)
    {
        if (!IsBeside(player, front))
        {
            throw new ArgumentException($"人面前那一格 {front} 不挨着人站的那一格 {player} —— 它要往上下左右之一走一格", nameof(front));
        }

        return pointer is { } p && IsBeside(player, p) ? p : front;
    }

    /// <summary>两格上下左右挨着：横竖只差一格。斜角、同一格都不算。</summary>
    public static bool IsBeside(GridCell a, GridCell b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) == 1;
}
