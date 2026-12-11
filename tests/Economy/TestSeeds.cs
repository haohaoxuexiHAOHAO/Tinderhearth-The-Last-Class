using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>测试用的一批种子：在册作物的种子按标识排，取前几样，每样一满堆、无品质。几份端到端拿它直接放进背包，把随身栏那一排放满。</summary>
/// <remarks>
/// 游戏里种子要订、从家旁边的货物箱拿（<see cref="Ordering"/>、<see cref="CargoTaking"/>）；这几份端到端测的是种、收与背包，
/// 种子从哪来不是它们要判的，所以直接放。按标识排是为了每次跑出来的摆法一样。
/// </remarks>
internal static class TestSeeds
{
    /// <summary>前 <paramref name="kinds"/> 样种子，各一满堆（那一样的堆上限）。</summary>
    public static IReadOnlyList<(string ItemId, string? QualityId, int Count)> FirstKinds(
        IEnumerable<CropDefinition> crops, int kinds, ItemCatalog items) =>
    [
        .. crops
            .Select(c => c.SeedItemId)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .Take(kinds)
            .Select(id => (id, (string?)null, items.Items[id].StackLimit)),
    ];
}
