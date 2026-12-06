using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>一键整理一次的结果。</summary>
public enum BagArrangeResult
{
    /// <summary>照新的先后摆好了。</summary>
    Arranged,

    /// <summary>照新的先后摆不下全部，一格都没动：网格有碎片，新摆法比原来的更费地方。</summary>
    NoRoom,
}

/// <summary>丢一堆的结果。</summary>
public enum BagDiscardResult
{
    /// <summary>整堆丢掉了，那一格变空。</summary>
    Discarded,

    /// <summary>那一格是空的，没东西可丢。</summary>
    NothingThere,

    /// <summary>那一样声明了不可丢弃（任务物品这一类），一件都没丢。</summary>
    NotDiscardable,
}

/// <summary>
/// 一键整理排的先后：先比类别，比不出来依次比种类、品质、件数与先后，于是同一批东西不管原来怎么摆都排成同一个样子。
/// 规则在设计仓 design/背包系统.md 的「一键整理」一节。
/// </summary>
/// <remarks>
/// 排出来的顺序只由每一堆自己的内容定，不读它原来在第几格：整理两次与整理一次一样。
/// 类别按在册的先后比，不按标识的字母：按从大类往下走的那一串逐段比，于是同一个大类下面的小类挨在一起。
/// 同一种东西里品质好的在前：品质那一轴在册时由低到高排好了，倒着比。件数多的在前，最后是最近进来的在前。
/// </remarks>
internal static class BagOrder
{
    /// <summary>整理时两堆谁在前。</summary>
    public static Comparison<ItemStack> Tidy(ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(items);

        var categoryRank = CategoriesInOrder(items)
            .Select((id, rank) => (id, rank))
            .ToDictionary(e => e.id, e => e.rank, StringComparer.Ordinal);
        var qualityRank = items.Qualities
            .Select((tier, rank) => (tier.Id, rank))
            .ToDictionary(e => e.Id, e => e.rank, StringComparer.Ordinal);

        // 没有品质这条轴的算 -1。同一种东西要么都有品质、要么都没有，所以它只在种类相同时才比得到，比的总是同一类。
        int Quality(ItemStack s) => s.QualityId is { } quality ? qualityRank[quality] : -1;
        int Category(ItemStack s) => categoryRank[items.Items[s.ItemId].CategoryId];

        return (a, b) => First(
            Category(a).CompareTo(Category(b)),
            string.CompareOrdinal(a.ItemId, b.ItemId),
            Quality(b).CompareTo(Quality(a)),
            b.Count.CompareTo(a.Count),
            b.AcquiredSequence.CompareTo(a.AcquiredSequence));
    }

    /// <summary>
    /// 在册的类别按从大类往下走的那一串逐段比出来的先后：大类在前，它下面的小类紧跟着它，再到下一个大类。
    /// </summary>
    public static IReadOnlyList<string> CategoriesInOrder(ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(items);

        List<string> PathOf(string id)
        {
            var path = new List<string>();
            for (string? at = id; at is not null; at = items.Categories[at].ParentId)
            {
                path.Insert(0, at);
            }

            return path;
        }

        var paths = items.Categories.Keys.ToDictionary(id => id, PathOf, StringComparer.Ordinal);
        return [.. items.Categories.Keys.Order(Comparer<string>.Create((a, b) => ComparePaths(paths[a], paths[b])))];
    }

    /// <summary>两串逐段比；一串是另一串的开头时，短的在前（大类排在它的小类前面）。</summary>
    private static int ComparePaths(IReadOnlyList<string> a, IReadOnlyList<string> b)
    {
        for (var i = 0; i < Math.Min(a.Count, b.Count); i++)
        {
            var step = string.CompareOrdinal(a[i], b[i]);
            if (step != 0)
            {
                return step;
            }
        }

        return a.Count.CompareTo(b.Count);
    }

    /// <summary>第一个比得出先后的那一项。</summary>
    private static int First(params int[] results) => results.FirstOrDefault(r => r != 0);
}
