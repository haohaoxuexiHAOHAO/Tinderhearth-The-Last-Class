using System.Globalization;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>一样东西在一句话里怎么写名字：带品质的，名字后面写品质。</summary>
/// <remarks>
/// 订货、货物箱与收购那几页的问句、即时提示与页顶那一句都照它写，写法只在文本表里一处（<see cref="WithQualityKey"/>）。
/// 格子旁边那一列把名字与品质分两行写，那在 <see cref="BagPage.DetailOf"/>。
/// </remarks>
public static class ItemNames
{
    /// <summary>带品质的东西名字怎么写，依次填名字与品质名。</summary>
    public const string WithQualityKey = "ui.item.with_quality";

    /// <summary>要在文本表里有的那一条。</summary>
    public static IReadOnlyList<string> TextKeys => [WithQualityKey];

    /// <summary>那一样叫什么：带品质的名字后面写品质。</summary>
    /// <param name="itemId">哪一样，要在册。</param>
    /// <param name="qualityId">哪一档品质，要在册；不带品质的是 <c>null</c>。</param>
    /// <param name="items">在册的物品与品质。</param>
    /// <param name="text">文本表。</param>
    public static string Of(string itemId, string? qualityId, ItemCatalog items, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(itemId);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(text);

        var name = text[items.Items[itemId].NameKey];
        if (qualityId is null)
        {
            return name;
        }

        var quality = items.Qualities.FirstOrDefault(q => q.Id == qualityId)
            ?? throw new ArgumentException($"品质「{qualityId}」不在册", nameof(qualityId));
        var template = text[WithQualityKey];
        try
        {
            return string.Format(CultureInfo.InvariantCulture, template, name, text[quality.NameKey]);
        }
        catch (FormatException e)
        {
            throw new InvalidDataException($"文本表里「{WithQualityKey}」那一条的占位写错了（「{template}」，要填 2 个）：{e.Message}", e);
        }
    }
}
