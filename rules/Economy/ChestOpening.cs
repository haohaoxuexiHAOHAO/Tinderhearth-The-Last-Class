using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>开一个宝箱为什么没开成。</summary>
public enum ChestOpenRefusal
{
    /// <summary>那一处放的不是宝箱，或者是空的。</summary>
    NotAChest,

    /// <summary>背包里没有它那一把钥匙。</summary>
    NoKey,

    /// <summary>开出来的东西背包放不下：去掉那一个宝箱与那一把钥匙之后也放不下。</summary>
    NoRoom,
}

/// <summary>开一个宝箱的结果：开成了是开出来的那几堆，没开成是为什么。</summary>
/// <param name="Chest">开的是哪一种宝箱；那一处不是宝箱时是 <c>null</c>。</param>
/// <param name="Refusal">没开成是为什么；开成了是 <c>null</c>。</param>
/// <param name="Gained">开出来、进了背包的那几堆，同一种、同样几颗星的合成一堆，照头一回开出来的先后；没开成是空的。</param>
public sealed record ChestOpenResult(ChestDefinition? Chest, ChestOpenRefusal? Refusal, IReadOnlyList<CargoStack> Gained)
{
    /// <summary>开成了。</summary>
    public bool Opened => Refusal is null;
}

/// <summary>开背包里的宝箱：宝箱与钥匙各少一件，开出来的东西进同一个背包；放不下就不让开。</summary>
/// <remarks>
/// 规则在工作区根 desc/经营规则.md 的「背包与仓库」（宝箱那几条）与 desc/物品.md 的「宝箱与钥匙」：背包里有它那一把钥匙才开得了；
/// 打开时宝箱与钥匙各没了一件，开出来的东西进开的那个人的背包；放不下就不让开。开出几件、哪几样、几颗星照那一份宝箱定义掷
/// （<see cref="ChestDefinition"/>），会变异的拿到手时再掷一次变异（<see cref="LootConfig.Gained"/>）。
///
/// 掷的那一串随机数从世界种子与这一局已经开过几个宝箱定下（<see cref="WorldState.ChestsOpened"/>），开成了才往前走一个：
/// 放不下被拒之后腾出地方再开，开出来的跟那一次一样，不能靠反复开挑结果。开过几个进存档，读档之后接着往下掷。
/// 放不放得下是在一份副本上先去掉宝箱与钥匙、再放开出来的那几堆，全放得下才在背包上照做一遍。
/// 怎么搭在设计仓 design/战利品系统.md 的「宝箱怎么开」。
/// </remarks>
public static class ChestOpening
{
    /// <summary>这一处放的那一堆是哪一种宝箱；空的、不是宝箱是 <c>null</c>。被一堆盖着的那几格算那一堆。</summary>
    public static ChestDefinition? ChestAt(Bag bag, BagPlace place, IReadOnlyDictionary<string, ChestDefinition> chests)
    {
        ArgumentNullException.ThrowIfNull(bag);
        ArgumentNullException.ThrowIfNull(chests);
        return StackOf(bag, place) is { } stack && chests.TryGetValue(stack.ItemId, out var chest) ? chest : null;
    }

    /// <summary>背包里有没有这种宝箱的那一把钥匙。</summary>
    public static bool HasKey(Bag bag, ChestDefinition chest)
    {
        ArgumentNullException.ThrowIfNull(bag);
        ArgumentNullException.ThrowIfNull(chest);
        return KeyPlace(bag, chest) is not null;
    }

    /// <summary>
    /// 开这一处的那个宝箱：背包是世界里某一个人的（主角的或名册里一个学生的），开出来的进这个背包。
    /// 开成了宝箱与钥匙各少一件、开出来的放进去、这一局开过的宝箱多一个；没开成什么都不改。
    /// </summary>
    /// <param name="world">这一局：掷的那一串从它的种子与开过几个定下，开成了在它上面记一个。</param>
    /// <param name="bag">开的那个人的背包，要是 <paramref name="world"/> 里的一个。</param>
    /// <param name="place">宝箱在背包里的哪一处。</param>
    /// <param name="chests">在册的宝箱定义，按宝箱的标识给。</param>
    /// <param name="loot">拿到手时变异的几率。</param>
    /// <exception cref="ArgumentException">背包不是这一局里的：开出来的会进一个存档里没有的背包。</exception>
    public static ChestOpenResult Open(
        WorldState world, Bag bag, BagPlace place, IReadOnlyDictionary<string, ChestDefinition> chests, LootConfig loot)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(bag);
        ArgumentNullException.ThrowIfNull(chests);
        ArgumentNullException.ThrowIfNull(loot);
        if (!ReferenceEquals(bag, world.Bag) && !world.StudentBags.Values.Any(b => ReferenceEquals(b, bag)))
        {
            throw new ArgumentException("开宝箱的背包不是这一局里谁的：开出来的会进一个存档里没有的背包", nameof(bag));
        }

        if (ChestAt(bag, place, chests) is not { } chest)
        {
            return new(null, ChestOpenRefusal.NotAChest, []);
        }

        if (!HasKey(bag, chest))
        {
            return new(chest, ChestOpenRefusal.NoKey, []);
        }

        var gained = Roll(chest, bag.Items, loot, world.Seed, world.ChestsOpened);
        var trial = bag.Clone();
        if (!TakeChestAndKey(trial, place, chest) || !trial.TryAddAll([.. gained.Select(s => (s.ItemId, s.Stars, s.Count))]))
        {
            return new(chest, ChestOpenRefusal.NoRoom, []);
        }

        // 副本上全成了，同一份背包上照做一遍一定也成：先后与内容都一样。
        if (!TakeChestAndKey(bag, place, chest) || !bag.TryAddAll([.. gained.Select(s => (s.ItemId, s.Stars, s.Count))]))
        {
            throw new InvalidOperationException($"开「{chest.Id}」在副本上放得下、在背包上却放不下：两边应当一模一样");
        }

        world.RecordChestOpened();
        return new(chest, null, gained);
    }

    /// <summary>
    /// 这一局开第 <paramref name="opened"/> 个宝箱（从 0 数）时，这一种开出来的是什么：先掷几件，再一件一件掷哪一样、几颗星、变不变异，
    /// 同一种、同样几颗星的合成一堆。同一个种子、同一个序号，掷出来的每一样都一样。
    /// </summary>
    public static IReadOnlyList<CargoStack> Roll(ChestDefinition chest, ItemCatalog items, LootConfig loot, int worldSeed, int opened)
    {
        ArgumentNullException.ThrowIfNull(chest);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(loot);
        ArgumentOutOfRangeException.ThrowIfNegative(opened);

        var random = new Random(SeedOf(worldSeed, opened));
        var pieces = random.Next(chest.Pieces.Min, chest.Pieces.Max + 1);
        var drawn = new List<(string ItemId, int? Stars)>();
        for (var i = 0; i < pieces; i++)
        {
            var item = items.Items[chest.Opens[random.Next(chest.Opens.Count)]];
            int? stars = item.HasQuality ? random.Next(chest.Stars.Min, chest.Stars.Max + 1) : null;
            drawn.Add((loot.Gained(item.Id, items, random.NextDouble), stars));
        }

        return
        [
            .. drawn
                .GroupBy(d => d)
                .Select(g => new CargoStack(g.Key.ItemId, g.Key.Stars, g.Count())),
        ];
    }

    /// <summary>从这一处拿走一个宝箱、从背包里头一堆钥匙拿走一把。哪一样拿不到就是 <c>false</c>。</summary>
    private static bool TakeChestAndKey(Bag bag, BagPlace place, ChestDefinition chest)
    {
        var anchor = bag.AnchorOf(place) ?? place;
        if (!bag.TryRemoveAt(anchor, 1))
        {
            return false;
        }

        return KeyPlace(bag, chest) is { } key && bag.TryRemoveAt(key, 1);
    }

    /// <summary>背包里头一堆这把钥匙在哪：先随身栏那一排，再网格从左上角数起；没有是 <c>null</c>。</summary>
    private static BagPlace? KeyPlace(Bag bag, ChestDefinition chest)
    {
        for (var i = 0; i < bag.CarryCount; i++)
        {
            if (bag.Carry[i] is { } stack && stack.ItemId == chest.KeyId)
            {
                return BagPlace.Carry(i);
            }
        }

        for (var i = 0; i < bag.SlotCount; i++)
        {
            if (bag.Slots[i] is { } stack && stack.ItemId == chest.KeyId)
            {
                return BagPlace.Grid(i);
            }
        }

        return null;
    }

    /// <summary>这一处记的那一堆：被一堆盖着的格算那一堆。</summary>
    private static ItemStack? StackOf(Bag bag, BagPlace place) =>
        bag.AnchorOf(place) is { } anchor ? bag.StackAt(anchor) : null;

    /// <summary>种子与序号拼成一个整数种子：两半各占 32 位，再搅匀，序号挨着的两个开出来的不挨着。</summary>
    private static int SeedOf(int worldSeed, int opened)
    {
        var mixed = unchecked(((ulong)(uint)worldSeed << 32) | (uint)opened);
        mixed = unchecked((mixed ^ (mixed >> 30)) * 0xBF58476D1CE4E5B9UL);
        mixed = unchecked((mixed ^ (mixed >> 27)) * 0x94D049BB133111EBUL);
        return unchecked((int)(mixed ^ (mixed >> 31)));
    }
}
