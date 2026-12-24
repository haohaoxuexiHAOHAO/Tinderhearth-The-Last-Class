using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>
/// 开发期调试键往背包里放的大东西：在册物品里占不止一格的那几样，按标识排，一次一件，最后一件之后回到第一件；
/// 有品质的星数也轮着给。
/// </summary>
/// <remarks>
/// 这是开发期的脚手架：还没有别的路子拿到大东西，也还没有别的路子拿到星数不同的东西，作者要在背包页里看大图、试挪大块、
/// 看几颗星，就由这个键给。有了正式的来路，它跟着那个调试键一起删。不写死是哪几样：占不止一格的都算，以后加了别的大东西，
/// 这个键照样轮得到它。按标识排是为了每次运行结果一样：字典的枚举顺序不保证稳定，同一份内容在两次运行里给出不同的东西，
/// 这种不稳定查起来很贵。放不放得下由背包判（<see cref="Bag.TryAdd"/>）。
/// </remarks>
public static class BigItemSamples
{
    /// <summary>占不止一格的那几样，按标识排。一样都没有时是空的。</summary>
    public static IReadOnlyList<string> Kinds(ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(items);

        return
        [
            .. items.Items.Values
                .Where(item => item.Footprint.Width * item.Footprint.Height > 1)
                .Select(item => item.Id)
                .Order(StringComparer.Ordinal),
        ];
    }

    /// <summary>
    /// 轮完一圈要给几件：给到这么多件，哪一样、几颗星都回到第一件那样，是样数与星数个数的最小公倍数。一样大东西都没有时是 0。
    /// </summary>
    public static int Cycle(ItemCatalog items)
    {
        var kinds = Kinds(items).Count;
        return kinds == 0 ? 0 : LeastCommonMultiple(kinds, StarSpan(items.Stars));
    }

    /// <summary>
    /// 第几件（从 0 数）是哪一样、几颗星、几件：一次一件。哪一样照 <see cref="Kinds"/> 轮着；有品质的星数也轮着，
    /// 第 n 件比最少那几颗星多 n 颗，到最多之后从最少起，所以连着按几下就看得到星数不同的东西。
    /// </summary>
    /// <param name="items">在册物品与星数规矩。</param>
    /// <param name="index">第几件，0 到 <see cref="Cycle"/> 之前。越界当场抛，不静默绕回 —— 绕回由 <see cref="Next"/> 一处负责。</param>
    public static (string ItemId, int? Stars, int Count) Sample(ItemCatalog items, int index)
    {
        var kinds = Kinds(items);
        var cycle = Cycle(items);
        if (index < 0 || index >= cycle)
        {
            throw new ArgumentOutOfRangeException(
                nameof(index), $"占不止一格的东西一共 {kinds.Count} 样，轮完一圈 {cycle} 件（从 0 数），实际要第 {index} 件");
        }

        var item = items.Items[kinds[index % kinds.Count]];
        return (item.Id, item.HasQuality ? items.Stars.MinStars + (index % StarSpan(items.Stars)) : null, 1);
    }

    /// <summary>给完第几件之后下一回给第几件：往后一件，一圈给完回到第一件。</summary>
    /// <param name="index">刚给完的是第几件。</param>
    /// <param name="cycle">一圈几件（<see cref="Cycle"/>），至少 1。</param>
    public static int Next(int index, int cycle)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(cycle, 1);
        if (index < 0 || index >= cycle)
        {
            throw new ArgumentOutOfRangeException(nameof(index), $"一圈 {cycle} 件（从 0 数），实际是第 {index} 件");
        }

        return (index + 1) % cycle;
    }

    /// <summary>星数一共有几个取值。</summary>
    private static int StarSpan(ItemStarRule stars) => stars.MaxStars - stars.MinStars + 1;

    private static int LeastCommonMultiple(int a, int b) => a / GreatestCommonDivisor(a, b) * b;

    private static int GreatestCommonDivisor(int a, int b) => b == 0 ? a : GreatestCommonDivisor(b, a % b);
}
