namespace Tinderhearth.Rules.Economy;

/// <summary>主角的钱包：里面有多少钱，以铜计。</summary>
/// <remarks>
/// 钱一律以铜记、是整数（设计仓 design/经济系统.md 的「钱」一节）。花钱时钱不够就不付，一个铜都不扣，
/// 并说得出还差多少：界面上每一处缺钱都要写差多少。学生的钱包跟学生上工一起做，归设计仓台账 GP-177。
/// </remarks>
public sealed class Wallet
{
    /// <summary>一个装着这么多钱的钱包。</summary>
    /// <param name="copper">有多少钱，以铜计，不得为负。</param>
    public Wallet(int copper)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(copper);
        Copper = copper;
    }

    /// <summary>有多少钱，以铜计。</summary>
    public int Copper { get; private set; }

    /// <summary>进一笔钱。</summary>
    /// <param name="copper">多少，以铜计，不得为负。</param>
    public void Add(int copper)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(copper);
        Copper = checked(Copper + copper);
    }

    /// <summary>付这么多钱还差多少，以铜计；付得起是 0。</summary>
    /// <param name="copper">要付多少，不得为负。</param>
    public int ShortfallOf(int copper)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(copper);
        return Math.Max(0, copper - Copper);
    }

    /// <summary>付一笔钱。钱不够就不付，一个铜都不扣，交回 <c>false</c>；差多少照 <see cref="ShortfallOf"/> 问。</summary>
    /// <param name="copper">要付多少，不得为负。</param>
    public bool TrySpend(int copper)
    {
        if (ShortfallOf(copper) > 0)
        {
            return false;
        }

        Copper -= copper;
        return true;
    }

    /// <summary>整份复制。</summary>
    public Wallet Clone() => new(Copper);
}
