using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>货物箱里的一堆：哪一样、几颗星、几件。</summary>
/// <param name="ItemId">哪一样。</param>
/// <param name="Stars">几颗星；不带品质的东西是 <c>null</c>。</param>
/// <param name="Count">几件：至少 1 件，不超过那一样的堆上限。</param>
public readonly record struct CargoStack(string ItemId, int? Stars, int Count);

/// <summary>家旁边的货物箱：订的货落在这里，等人来拿。只出不进，装不满。</summary>
/// <remarks>
/// 规则在设计仓 design/背包系统.md 的「满了怎么办」：它不是第三个容器，是东西落下来等人取的地方，没有往里放东西的入口。
/// 怎么搭在设计仓 design/经济系统.md 的「货物箱」一节。送进来的东西先摞到同一种、同样几颗星、没满的那几堆上，摞满了另起一堆，
/// 一堆不超过那一样的堆上限，与背包同一个口径；箱里的东西按送来的先后排。
/// 进来只有送货一条路（<see cref="Deliver"/>：订的货、以后任务奖励的东西），出去只有拿走一条路（<see cref="Take"/>）；
/// 拿进背包在 <see cref="CargoTaking"/>，从背包往箱里放没有入口。
/// </remarks>
public sealed class CargoBox
{
    private readonly List<CargoStack> _stacks;

    /// <summary>一个空的货物箱。</summary>
    public CargoBox() => _stacks = [];

    private CargoBox(List<CargoStack> stacks) => _stacks = stacks;

    /// <summary>箱里的每一堆，按送来的先后排。</summary>
    public IReadOnlyList<CargoStack> Stacks => _stacks;

    /// <summary>箱里一样东西都没有。</summary>
    public bool IsEmpty => _stacks.Count == 0;

    /// <summary>这一样、这几颗星一共有几件：每一堆加起来。</summary>
    public int CountOf(string itemId, int? stars) =>
        _stacks.Where(s => s.ItemId == itemId && s.Stars == stars).Sum(s => s.Count);

    /// <summary>送进来几件：先摞到同一种、同样几颗星、没满的那几堆上，摞满了另起一堆。装不满，所以一件都不会被拒。</summary>
    /// <param name="itemId">哪一样，要在册。</param>
    /// <param name="stars">几颗星，要在范围里；不带品质的东西是 <c>null</c>。</param>
    /// <param name="count">几件，至少 1 件。</param>
    /// <param name="items">在册的物品：堆上限读这里。</param>
    /// <exception cref="ArgumentException">那一样不在册，或星数与它带不带品质对不上、不在范围里。什么都不送进来。</exception>
    public void Deliver(string itemId, int? stars, int count, ItemCatalog items)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentNullException.ThrowIfNull(items);
        var limit = items.StarsProblem(itemId, stars) is { } problem
            ? throw new ArgumentException(problem, nameof(itemId))
            : items.Items[itemId].StackLimit;

        var left = count;
        for (var i = 0; i < _stacks.Count && left > 0; i++)
        {
            var stack = _stacks[i];
            if (stack.ItemId != itemId || stack.Stars != stars || stack.Count >= limit)
            {
                continue;
            }

            var moved = Math.Min(left, limit - stack.Count);
            _stacks[i] = stack with { Count = stack.Count + moved };
            left -= moved;
        }

        while (left > 0)
        {
            var moved = Math.Min(left, limit);
            _stacks.Add(new CargoStack(itemId, stars, moved));
            left -= moved;
        }
    }

    /// <summary>从第 <paramref name="index"/> 堆（从 0 数，按送来的先后）拿走几件：拿完了那一堆就没了，后面的往前挪一位。</summary>
    /// <param name="index">第几堆。</param>
    /// <param name="count">拿走几件：1 到那一堆的件数。</param>
    /// <remarks>拿到哪去由调用方定，这里只少；越界、件数不对是调用方的错，当场抛，箱里一件不少。</remarks>
    public void Take(int index, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _stacks.Count);
        var stack = _stacks[index];
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, stack.Count);

        if (count == stack.Count)
        {
            _stacks.RemoveAt(index);
        }
        else
        {
            _stacks[index] = stack with { Count = stack.Count - count };
        }
    }

    /// <summary>读回一个货物箱，每一堆照给的先后。哪一堆不在册、星数对不上、件数不对，全部问题一次列出来，点名第几堆。</summary>
    /// <param name="stacks">每一堆，按送来的先后。</param>
    /// <param name="items">在册的物品。</param>
    public static CargoBox Restore(IEnumerable<CargoStack> stacks, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(stacks);
        ArgumentNullException.ThrowIfNull(items);

        var list = stacks.ToList();
        var problems = new List<string>();
        for (var i = 0; i < list.Count; i++)
        {
            var stack = list[i];
            if (items.StarsProblem(stack.ItemId, stack.Stars) is { } problem)
            {
                problems.Add($"第 {i + 1} 堆：{problem}");
                continue;
            }

            var limit = items.Items[stack.ItemId].StackLimit;
            if (stack.Count < 1 || stack.Count > limit)
            {
                problems.Add($"第 {i + 1} 堆（「{stack.ItemId}」）记着 {stack.Count} 件，要在 1 到它的堆上限 {limit} 之间");
            }
        }

        return problems.Count == 0
            ? new CargoBox(list)
            : throw new InvalidDataException($"货物箱有 {problems.Count} 处读不出来：\n  " + string.Join("\n  ", problems));
    }

    /// <summary>整份复制。</summary>
    public CargoBox Clone() => new([.. _stacks]);
}
