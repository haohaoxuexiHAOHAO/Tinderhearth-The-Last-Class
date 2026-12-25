using System.Globalization;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>一样东西在一句话里怎么写名字：带品质的，名字后面的括号里写几颗星。</summary>
/// <remarks>
/// 写法照工作区根 desc/文本展示规则.md：例如作物1（3 星）。订货、货物箱与收购那几页的问句、即时提示与页顶那一句，打死敌人拿到了什么都照它写，
/// 写法只在文本表里一处（<see cref="WithStarsKey"/>）。格子旁边那一列把名字与星分两行写，那在 <see cref="BagPage.DetailOf"/>。
/// </remarks>
public static class ItemNames
{
    /// <summary>带品质的东西名字怎么写，依次填名字与星数。</summary>
    public const string WithStarsKey = "ui.item.with_stars";

    /// <summary>要在文本表里有的那一条。</summary>
    public static IReadOnlyList<string> TextKeys => [WithStarsKey];

    /// <summary>那一样叫什么：带品质的名字后面写几颗星。</summary>
    /// <param name="itemId">哪一样，要在册。</param>
    /// <param name="stars">几颗星；不带品质的是 <c>null</c>。星数对不对是装它的那一方核过的，这里只照写。</param>
    /// <param name="items">在册的物品。</param>
    /// <param name="text">文本表。</param>
    public static string Of(string itemId, int? stars, ItemCatalog items, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(itemId);
        ArgumentNullException.ThrowIfNull(items);
        return Of(items.Items[itemId], stars, text);
    }

    /// <summary>那一样叫什么，见另一个重载；手上已经是那一样的定义时用它（战斗日志里掉出来的那几样）。</summary>
    public static string Of(ItemDefinition item, int? stars, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(text);

        var name = text[item.NameKey];
        if (stars is not { } count)
        {
            return name;
        }

        var template = text[WithStarsKey];
        try
        {
            return string.Format(CultureInfo.InvariantCulture, template, name, count);
        }
        catch (FormatException e)
        {
            throw new InvalidDataException($"文本表里「{WithStarsKey}」那一条的占位写错了（「{template}」，要填 2 个）：{e.Message}", e);
        }
    }
}
