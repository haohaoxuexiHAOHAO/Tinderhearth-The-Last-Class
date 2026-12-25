using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Combat;

/// <summary>去了的一个人这一趟拿到了什么、交到家旁边货物箱的是什么。</summary>
/// <param name="CharacterId">是谁。</param>
/// <param name="Gained">这一趟在战斗区域里拿到的每一样，同一种、同样几颗星的合成一堆，照头一回拿到的先后（<see cref="BattleLoot.Gains"/>）。</param>
/// <param name="Delivered">交到货物箱的那几样；主角、委托没完成、什么都没交的是空的。</param>
public sealed record TripLoot(string CharacterId, IReadOnlyList<LootStack> Gained, IReadOnlyList<LootStack> Delivered);

/// <summary>委托完成时每个学生交几件到家旁边的货物箱：从他这一趟拿到的、还在他背包里的东西里挑。</summary>
/// <remarks>
/// 规则在工作区根 desc/经营规则.md 的「战利品归属」：交几件、交哪几件看他与主角的关系。人际系统做好之前都按最低那一档：
/// 交 1 件，交他这一趟拿到的里最差的那一件（设计仓台账 GP-38 那一侧定各档）。最差先比稀有度，再比星数（没有星数的算最少），
/// 再比价（没有价的算最便宜）；都一样的照头一回拿到的先后，先拿到的先交。这一趟拿到、后来丢了或开掉了的不算，
/// 交的是还在他背包里的那一件。这一趟什么都没拿到、或者拿到的都不在了的不交；委托失败与撤出关卡都不交，由调用方判。
/// </remarks>
public static class ExpeditionHandover
{
    /// <summary>人际系统做好之前每个学生交几件：最低那一档。</summary>
    public const int LowestTierCount = 1;

    /// <summary>
    /// 这个学生这一次交哪几件：从 <paramref name="gained"/> 里挑还在 <paramref name="bag"/> 里的，最差的那一件先。只挑，不改背包。
    /// </summary>
    /// <param name="gained">他这一趟拿到的（<see cref="BattleLoot.Gains"/>）。</param>
    /// <param name="bag">他现在的背包。</param>
    /// <param name="items">在册的物品：稀有度那几档的先后与价照它查。</param>
    public static IReadOnlyList<LootStack> Pick(IReadOnlyList<LootStack> gained, Bag bag, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(gained);
        ArgumentNullException.ThrowIfNull(bag);
        ArgumentNullException.ThrowIfNull(items);

        var picked = new List<LootStack>();
        var left = LowestTierCount;
        foreach (var stack in gained
                     .Select((s, order) => (Stack: s, Order: order))
                     .OrderBy(s => RarityOrder(s.Stack.Item, items))
                     .ThenBy(s => s.Stack.Stars ?? 0)
                     .ThenBy(s => Prices.DealOf(s.Stack.Item.Id, s.Stack.Stars, items) ?? 0)
                     .ThenBy(s => s.Order)
                     .Select(s => s.Stack))
        {
            if (left == 0)
            {
                break;
            }

            var count = Math.Min(Math.Min(stack.Count, CountIn(bag, stack.Item.Id, stack.Stars)), left);
            if (count > 0)
            {
                picked.Add(stack with { Count = count });
                left -= count;
            }
        }

        return picked;
    }

    /// <summary>照挑好的从他的背包里拿走、送进家旁边的货物箱。挑的时候核过都在，拿不到是调用方的错，当场抛、什么都不改。</summary>
    public static void Deliver(IReadOnlyList<LootStack> picked, Bag bag, CargoBox cargo)
    {
        ArgumentNullException.ThrowIfNull(picked);
        ArgumentNullException.ThrowIfNull(bag);
        ArgumentNullException.ThrowIfNull(cargo);

        var trial = bag.Clone();
        foreach (var stack in picked)
        {
            if (!Take(trial, stack))
            {
                throw new InvalidOperationException($"要交的「{stack.Item.Id}」×{stack.Count} 不在他背包里了：挑的时候核过都在");
            }
        }

        foreach (var stack in picked)
        {
            _ = Take(bag, stack);
            cargo.Deliver(stack.Item.Id, stack.Stars, stack.Count, bag.Items);
        }
    }

    /// <summary>从背包里拿走这几件：同一种、同样几颗星的那几堆照先后拿，拿够为止。不够就一件都不拿。</summary>
    private static bool Take(Bag bag, LootStack stack)
    {
        if (CountIn(bag, stack.Item.Id, stack.Stars) < stack.Count)
        {
            return false;
        }

        var left = stack.Count;
        foreach (var place in Places(bag))
        {
            if (left == 0)
            {
                break;
            }

            if (bag.StackAt(place) is { } held && held.Holds(stack.Item.Id, stack.Stars))
            {
                var take = Math.Min(left, held.Count);
                _ = bag.TryRemoveAt(place, take);
                left -= take;
            }
        }

        return true;
    }

    private static int CountIn(Bag bag, string itemId, int? stars) =>
        Places(bag).Select(bag.StackAt).OfType<ItemStack>().Where(s => s.Holds(itemId, stars)).Sum(s => s.Count);

    /// <summary>背包里记着一堆的每一处：先随身栏那一排，再网格里每一堆的左上角。</summary>
    private static IEnumerable<BagPlace> Places(Bag bag) =>
        Enumerable.Range(0, bag.CarryCount).Select(BagPlace.Carry)
            .Concat(Enumerable.Range(0, bag.SlotCount).Where(i => bag.Slots[i] is not null).Select(BagPlace.Grid))
            .Where(p => bag.StackAt(p) is not null)
            .ToList();

    private static int RarityOrder(ItemDefinition item, ItemCatalog items) =>
        items.Rarities.First(r => r.Id == item.RarityId).SortOrder;
}
