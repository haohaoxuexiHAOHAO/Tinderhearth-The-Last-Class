using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Combat;

/// <summary>一个技能的范围落在哪几格：施放者站在哪、点的那个人站在哪，就定了打到哪几格。</summary>
/// <remarks>
/// 只管格子，不管格子上站着谁；谁在那几格上、是不是对方，由 <see cref="Battle.StruckBy"/> 判。
/// 格子的 y 往下长，所以下面说的顺时针是屏幕上看的顺时针：正上、右上、正右、右下、正下、左下、正左、左上。
/// </remarks>
public static class SkillAreas
{
    /// <summary>施放者身边那一圈八格，相对施放者那一格，从正上起顺时针。</summary>
    private static readonly GridCell[] Ring =
    [
        new(0, -1), new(1, -1), new(1, 0), new(1, 1), new(0, 1), new(-1, 1), new(-1, 0), new(-1, -1),
    ];

    /// <summary>
    /// 这个范围打到的格子，照打的先后：点的那一格在第一个。<see cref="SkillArea.Arc"/> 再跟着它顺时针那一格、逆时针那一格，
    /// 所以直着点是横着一排，斜着点是拐角那三格。
    /// </summary>
    /// <param name="area">哪一种范围。</param>
    /// <param name="caster">施放者站的那一格。</param>
    /// <param name="aimed">点的那个人站的那一格。<see cref="SkillArea.Arc"/> 要它挨着施放者，不挨着就抛：那是调用方没先判施放距离。</param>
    public static IReadOnlyList<GridCell> CellsOf(SkillArea area, GridCell caster, GridCell aimed)
    {
        switch (area)
        {
            case SkillArea.Single:
                return [aimed];
            case SkillArea.Arc:
                var offset = new GridCell(aimed.X - caster.X, aimed.Y - caster.Y);
                var at = Array.IndexOf(Ring, offset);
                if (at < 0)
                {
                    throw new ArgumentException($"{aimed} 不挨着施放者那一格 {caster}：这一种范围只点身边那一圈里的人", nameof(aimed));
                }

                return
                [
                    aimed,
                    Shift(caster, Ring[(at + 1) % Ring.Length]),
                    Shift(caster, Ring[(at + Ring.Length - 1) % Ring.Length]),
                ];
            default:
                throw new ArgumentOutOfRangeException(nameof(area), area, "没有这一种范围");
        }
    }

    private static GridCell Shift(GridCell cell, GridCell by) => new(cell.X + by.X, cell.Y + by.Y);
}
