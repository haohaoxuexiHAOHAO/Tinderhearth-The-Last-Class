namespace Tinderhearth.Rules.Combat;

/// <summary>战斗里取整成整数的那一处：面板的点数类、伤害与命中那一掷掷出的数向下取整，命中几率四舍五入，都走它。</summary>
/// <remarks>
/// 乘出来本该是整数或正好一半的，浮点数会落在差一点点的下面：100 × 1.15 得 114.99999999999999，直接取整就少了 1 点；
/// 0.145 × 100 得 14.499999999999998，直接四舍五入就进不上 15。所以先把小数点后九位以外的尾巴抹掉再取整；
/// 面板、伤害、几率与掷出的数离九位小数还远，抹掉的只有浮点误差。
/// </remarks>
internal static class CombatRounding
{
    private const int KeptDecimals = 9;

    /// <summary>向下取整。</summary>
    public static int Floor(double value) => (int)Math.Floor(Math.Round(value, KeptDecimals));

    /// <summary>四舍五入，正好一半的往上进。</summary>
    public static int Round(double value) => (int)Math.Round(Math.Round(value, KeptDecimals), MidpointRounding.AwayFromZero);
}
