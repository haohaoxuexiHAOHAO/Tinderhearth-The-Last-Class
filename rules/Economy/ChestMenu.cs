using System.Globalization;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>右键背包里的宝箱弹出的小菜单写什么、开过之后屏上那一行写什么。</summary>
/// <remarks>
/// 写法照工作区根 desc/文本展示规则.md 的「背包页」与「即时提示」：菜单里那一项写「打开」，背包里有那一把钥匙才亮；
/// 开成了屏上一行写开的是什么、开出了什么，几样东西的写法与打死敌人拿到东西那一串一样（<see cref="LootText.ListOf"/>）；
/// 放不下不让开，写一句怎么办。没有钥匙时那一项暗着、点不了，不另写一句。字全在文本表里。
/// </remarks>
public static class ChestMenu
{
    /// <summary>小菜单里开宝箱那一项。</summary>
    public const string OpenKey = "ui.chest.open";

    /// <summary>开成了：依次填宝箱的名字、开出来的那几样。</summary>
    public const string OpenedKey = "ui.chest.opened";

    /// <summary>开出来的东西背包放不下，没开。</summary>
    public const string NoRoomKey = "ui.chest.no_room";

    /// <summary>要在文本表里有的那几条，连同写几样东西那一串用的几条。</summary>
    public static IReadOnlyList<string> TextKeys => [OpenKey, OpenedKey, NoRoomKey, LootText.StackKey, LootText.JoinKey, .. ItemNames.TextKeys];

    /// <summary>开过之后屏上那一行。那一处不是宝箱、没有钥匙时点不到「打开」，交来是调用方的错，当场抛。</summary>
    /// <param name="result">开的结果（<see cref="ChestOpening.Open"/>）。</param>
    /// <param name="items">在册的物品：名字从这里找。</param>
    /// <param name="text">文本表。</param>
    public static string LineOf(ChestOpenResult result, ItemCatalog items, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(text);
        return result.Refusal switch
        {
            null => Format(
                text,
                OpenedKey,
                text[items.Items[result.Chest!.Id].NameKey],
                LootText.ListOf(result.Gained.Select(s => new LootStack(items.Items[s.ItemId], s.Stars, s.Count)), text)),
            ChestOpenRefusal.NoRoom => text[NoRoomKey],
            var other => throw new ArgumentOutOfRangeException(
                nameof(result), other, "那一处不是宝箱或没有钥匙时「打开」点不到：小菜单照它暗着"),
        };
    }

    /// <summary>按文本表里那一条的写法填值。那一条的占位写错了是内容的错，报出是哪一条。</summary>
    private static string Format(TextCatalog text, string key, params object[] values)
    {
        var template = text[key];
        try
        {
            return string.Format(CultureInfo.InvariantCulture, template, values);
        }
        catch (FormatException e)
        {
            throw new InvalidDataException(
                $"文本表里「{key}」那一条的占位写错了（「{template}」，要填 {values.Length} 个）：{e.Message}", e);
        }
    }
}
