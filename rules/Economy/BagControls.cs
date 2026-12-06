using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>背包页上那几个控件此刻的状态（当前筛选条件），以及按下去对背包做什么。</summary>
/// <remarks>
/// 排序、筛选、一键整理、挪格与丢弃都经这一处，于是那几条硬约束只判一次：排序与整理只动网格、不碰随身栏那一排，
/// 被筛掉的那几堆什么都不碰。规则在设计仓 design/背包系统.md 的「排序、筛选与一键整理」一节。
///
/// 排序按一下排一次，不记成什么状态；一键整理一律照 <see cref="TidyKey"/> 排。页上的排序按钮只有按最近获得一个：
/// 按类别、按品质排看着与两个筛选重复，所以没有那两个按钮，也就没有一个要记着、要画成按下去的「当前排序键」。
///
/// 状态只在这一趟游戏里，不进存档：进来时筛选是全部都看。与随身栏选中位不存同一个理由
/// （界面那一侧 CarrySlotBar 的类注释）：它是看东西的方式，跨过一次退出不丢任何东西。
///
/// 页上的格按「先随身栏那一排、再网格从左上角数起」排一个号（<see cref="PlaceOf"/>）。挪格与丢弃碰到被筛掉的那一格当场抛：
/// 界面上被筛掉的格点不到，走到这里就是界面那一侧接错了；被一堆盖着的格算那一堆的。
/// </remarks>
public sealed class BagControls
{
    /// <summary>一键整理照哪个键排：同一类放一起，同一样里品质好的在前。</summary>
    public const BagSortKey TidyKey = BagSortKey.Category;

    /// <summary>当前筛选条件。</summary>
    public BagFilter Filter { get; private set; } = BagFilter.All;

    /// <summary>页上第 <paramref name="index"/> 格（从 0 数）是背包里哪一处：先随身栏那一排，再网格。</summary>
    public static BagPlace PlaceOf(Bag bag, int index)
    {
        ArgumentNullException.ThrowIfNull(bag);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, bag.CarryCount + bag.SlotCount);
        return index < bag.CarryCount ? BagPlace.Carry(index) : BagPlace.Grid(index - bag.CarryCount);
    }

    /// <summary>按一个键排一次网格。不记成状态，一键整理不跟着它。</summary>
    public BagArrangeResult SortBy(Bag bag, BagSortKey key)
    {
        ArgumentNullException.ThrowIfNull(bag);
        return bag.Sort(key, Filter);
    }

    /// <summary>一键整理网格：同标识的散堆并起来，照 <see cref="TidyKey"/> 排。</summary>
    public BagArrangeResult Tidy(Bag bag)
    {
        ArgumentNullException.ThrowIfNull(bag);
        return bag.Tidy(TidyKey, Filter);
    }

    /// <summary>页上第 <paramref name="index"/> 格在当前筛选下看不看得见。空格永远看得见；被一堆盖着的格跟着那一堆。</summary>
    public bool Shows(Bag bag, int index)
    {
        ArgumentNullException.ThrowIfNull(bag);
        return bag.AnchorOf(PlaceOf(bag, index)) is not { } at || Filter.Shows(bag.StackAt(at)!.Value, bag.Items);
    }

    /// <summary>
    /// 挪一堆：拿起页上第 <paramref name="grabbed"/> 格上的那一堆，放到第 <paramref name="pointed"/> 格，拿起时点的那一格对准它。
    /// 随身栏那一排也挪得进挪得出 —— 玩家就是这样往手上放东西的。
    /// </summary>
    /// <returns>
    /// 挪过去了、合进同标识那一堆了、放不下（压到别的堆、出了网格或那一堆满了，不互换），或者占不止一格的东西要进随身栏；
    /// 后两种什么都没动。规则见 <see cref="Bag.Move(BagPlace, BagPlace)"/>。
    /// </returns>
    public BagMoveResult Move(Bag bag, int grabbed, int pointed)
    {
        RequireShown(bag, grabbed);
        RequireShown(bag, pointed);
        return bag.Move(PlaceOf(bag, grabbed), PlaceOf(bag, pointed));
    }

    /// <summary>
    /// 拿着页上第 <paramref name="grabbed"/> 格那一堆、指着第 <paramref name="pointed"/> 格时，指着的地方画什么；
    /// 指着被筛掉的格什么都不画（那一格点不到），指着拿起时点的那一格也不画（点下去是放回去）。不改背包。
    /// </summary>
    public BagDropPreview? Preview(Bag bag, int grabbed, int pointed)
    {
        RequireShown(bag, grabbed);
        return Shows(bag, pointed) ? BagPage.DropPreviewOf(bag, grabbed, pointed) : null;
    }

    /// <summary>丢弃那一整堆。确认在界面那一侧，这里只管确认之后那一下。</summary>
    public BagDiscardResult Discard(Bag bag, int index)
    {
        RequireShown(bag, index);
        return bag.TryDiscardAt(PlaceOf(bag, index));
    }

    /// <summary>按类别筛挑一档（下拉框里挑的那一项），<c>null</c> 是全部。品质那一半不动。不在册的当场抛。</summary>
    public void ChooseCategory(ItemCatalog items, string? categoryId) =>
        Filter = Filter with { CategoryId = Chosen(CategoryChoices(items), categoryId, "类别") };

    /// <summary>按品质筛挑一档（下拉框里挑的那一项），<c>null</c> 是全部。类别那一半不动。不在册的当场抛。</summary>
    public void ChooseQuality(ItemCatalog items, string? qualityId) =>
        Filter = Filter with { QualityId = Chosen(QualityChoices(items), qualityId, "品质") };

    /// <summary>按类别筛的那几档，<c>null</c> 是全部，排在最前。</summary>
    public static IReadOnlyList<string?> CategoryChoices(ItemCatalog items) => [null, .. BagOrder.CategoriesInOrder(items)];

    /// <summary>按品质筛的那几档，<c>null</c> 是全部，排在最前。</summary>
    public static IReadOnlyList<string?> QualityChoices(ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return [null, .. items.Qualities.Select(q => q.Id)];
    }

    /// <summary>挑的这一档在不在那几档里：下拉框照那几档列，挑到不在册的就是界面那一侧接错了。</summary>
    private static string? Chosen(IReadOnlyList<string?> choices, string? chosen, string what) =>
        choices.Contains(chosen)
            ? chosen
            : throw new ArgumentException($"按{what}筛没有「{chosen}」这一档，能挑的是：{string.Join("、", choices.Select(c => c ?? "全部"))}", nameof(chosen));

    private void RequireShown(Bag bag, int index)
    {
        if (!Shows(bag, index))
        {
            throw new InvalidOperationException(
                $"背包{PlaceOf(bag, index)}被当前筛选筛掉了 —— 界面上它点不到，被筛掉的那几堆什么都不碰");
        }
    }
}
