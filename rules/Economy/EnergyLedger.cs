namespace Tinderhearth.Rules.Economy;

/// <summary>每个人今天用掉了几点精力。还剩几点是上限减去它，上限随用随算（<see cref="EnergyConfig.CapOf"/>），不存。</summary>
/// <remarks>
/// 只记用掉的、不记剩下的：上限是派生量，存一份剩下的就会有对不上的一天（设计仓 design/存档系统.md 的「派生量」一节）。
/// 睡一觉回满就是把这一份清空（工作区根 desc/经营规则.md 的「精力」）。谁都没用过的时候这一份是空的，所以名册里有谁不归这里管。
/// </remarks>
public sealed class EnergyLedger
{
    private readonly Dictionary<string, int> _spent;

    /// <summary>谁都还没用过精力的那一份。</summary>
    public EnergyLedger() => _spent = new Dictionary<string, int>(StringComparer.Ordinal);

    private EnergyLedger(Dictionary<string, int> spent) => _spent = spent;

    /// <summary>这个人今天用掉了几点。</summary>
    public int SpentBy(string characterId)
    {
        ArgumentException.ThrowIfNullOrEmpty(characterId);
        return _spent.GetValueOrDefault(characterId);
    }

    /// <summary>这个人还剩几点：上限减去今天用掉的，最少 0。</summary>
    /// <param name="characterId">角色的标识。</param>
    /// <param name="cap">他现在的精力上限。</param>
    public int RemainingOf(string characterId, int cap) => Math.Max(0, cap - SpentBy(characterId));

    /// <summary>扣这个人几点精力。扣的比剩下的多就抛，一点都不扣：精力不够付这一趟的人，在准备页上就带不上。</summary>
    /// <param name="characterId">角色的标识。</param>
    /// <param name="points">扣几点，不得为负。</param>
    /// <param name="cap">他现在的精力上限。</param>
    public void Spend(string characterId, int points, int cap)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(points);
        var remaining = RemainingOf(characterId, cap);
        if (points > remaining)
        {
            throw new InvalidOperationException(
                $"「{characterId}」只剩 {remaining} 点精力，扣不了 {points} 点 —— 精力不够付这一趟的人在准备页上就带不上");
        }

        _spent[characterId] = SpentBy(characterId) + points;
    }

    /// <summary>扣这个人几点精力，不够就扣到 0 为止。返回真扣了几点。亲自干活这样扣：不事先查够不够，还剩就做得了。</summary>
    /// <param name="characterId">角色的标识。</param>
    /// <param name="points">要扣几点，不得为负。</param>
    /// <param name="cap">他现在的精力上限。</param>
    public int SpendUpTo(string characterId, int points, int cap)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(points);
        var spent = Math.Min(points, RemainingOf(characterId, cap));
        Spend(characterId, spent, cap);
        return spent;
    }

    /// <summary>全体回满：今天用掉的全部清掉。只有每日结算的「全体角色精力回复至上限」那一步调它。</summary>
    public void RestoreAll() => _spent.Clear();

    /// <summary>整份复制。</summary>
    public EnergyLedger Clone() => new(new Dictionary<string, int>(_spent, StringComparer.Ordinal));
}
