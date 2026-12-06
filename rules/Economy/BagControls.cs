namespace Tinderhearth.Rules.Economy;

/// <summary>背包页上的一格是背包里的哪一处，以及在页上点一格、按丢弃对背包做什么。</summary>
/// <remarks>
/// 页上的格按「先随身栏那一排、再网格从左上角数起」排一个号（<see cref="PlaceOf"/>）；被一堆盖着的格算那一堆的。
/// 页上只有一键整理一个排的按钮，它直接是 <see cref="Bag.Tidy"/>：只动网格、不碰随身栏那一排。
/// 规则在设计仓 design/背包系统.md 的「一键整理」与「放在哪与挪动」两节。
/// </remarks>
public static class BagControls
{
    /// <summary>页上第 <paramref name="index"/> 格（从 0 数）是背包里哪一处：先随身栏那一排，再网格。</summary>
    public static BagPlace PlaceOf(Bag bag, int index)
    {
        ArgumentNullException.ThrowIfNull(bag);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, bag.CarryCount + bag.SlotCount);
        return index < bag.CarryCount ? BagPlace.Carry(index) : BagPlace.Grid(index - bag.CarryCount);
    }

    /// <summary>
    /// 挪一堆：拿起页上第 <paramref name="grabbed"/> 格上的那一堆，放到第 <paramref name="pointed"/> 格，拿起时点的那一格对准它。
    /// 随身栏那一排也挪得进挪得出 —— 玩家就是这样往手上放东西的。
    /// </summary>
    /// <returns>
    /// 挪过去了、合进同标识那一堆了、放不下（压到别的堆、出了网格或那一堆满了，不互换），或者占不止一格的东西要进随身栏；
    /// 后两种什么都没动。规则见 <see cref="Bag.Move(BagPlace, BagPlace)"/>。
    /// </returns>
    public static BagMoveResult Move(Bag bag, int grabbed, int pointed) =>
        bag.Move(PlaceOf(bag, grabbed), PlaceOf(bag, pointed));

    /// <summary>丢弃页上第 <paramref name="index"/> 格那一整堆。确认在界面那一侧，这里只管确认之后那一下。</summary>
    public static BagDiscardResult Discard(Bag bag, int index) => bag.TryDiscardAt(PlaceOf(bag, index));
}
