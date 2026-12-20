namespace Tinderhearth.Rules.UI;

/// <summary>
/// 一个角色的战斗图（朝左一张、朝右一张）配得对不对：载入时那一次核对，一次全报、一行一处。尺寸由引擎层从资源读出来，规则层看不见图。
/// </summary>
/// <remarks>
/// 「暂无」要显式勾、两张都空着，理由同 <see cref="PictureSetCheck"/>：空着与漏填长得一样，而漏填不报错。
/// 两张都要正好是填的那么大：脚底对到原点的那个偏移整个节点只有一个值，两张不一样大，转身那一下人就挪一下，而那也不报错
/// （设计仓 production/像素绘制原则.md 的「脚底在每一帧里落在同一处」）。
/// </remarks>
public static class BattleFigureCheck
{
    /// <summary>核一份。全对返回空表。</summary>
    /// <param name="notDrawnYet">勾没勾「暂无」：两张都还没画好。</param>
    /// <param name="left">朝左那一张多大；没配是 <c>null</c>。</param>
    /// <param name="right">朝右那一张多大；没配是 <c>null</c>。</param>
    /// <param name="size">填的这两张图多大；还没画时占位框照它画。</param>
    public static IReadOnlyList<string> Problems(bool notDrawnYet, PixelSize? left, PixelSize? right, PixelSize size)
    {
        var problems = new List<string>();
        if (size.Width < 1 || size.Height < 1)
        {
            problems.Add($"Picture Size 是 {size} —— 要填这两张图有多大，两边都至少 1 像素");
        }

        if (notDrawnYet)
        {
            if (left is not null || right is not null)
            {
                problems.Add("勾了 Not Drawn Yet（暂无），又配了图 —— 两张都画好了就去掉暂无，还没画完就把 Facing Left 与 Facing Right 都清空");
            }

            return problems;
        }

        foreach (var (field, picture) in new[] { ("Facing Left", left), ("Facing Right", right) })
        {
            if (picture is not { } actual)
            {
                problems.Add($"{field} 是空的 —— 两张还没画完就勾上 Not Drawn Yet（暂无）");
            }
            else if (actual != size)
            {
                problems.Add($"{field} 是 {actual}，Picture Size 填的是 {size} —— 两张都要正好这么大");
            }
        }

        return problems;
    }
}
