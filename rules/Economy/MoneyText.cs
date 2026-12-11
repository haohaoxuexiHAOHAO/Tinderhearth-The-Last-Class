using System.Globalization;
using Tinderhearth.Rules.Foundation.Text;

namespace Tinderhearth.Rules.Economy;

/// <summary>钱写成屏上那一串：金币、银币、铜币三位，是 0 的那一位不写。</summary>
/// <remarks>
/// 100 铜换 1 银、100 银换 1 金，出自工作区根 desc/特殊建筑.md 的「鲨鱼商会」；写法照 desc/物品.md 里基础价那一行
/// （「12 金币 20 银币 60 铜币」）。一个铜都没有时写「0 铜币」，不留空。每一位怎么写在文本表 ui.money.* 那几条。
/// </remarks>
public static class MoneyText
{
    /// <summary>1 银是几铜。</summary>
    public const int CopperPerSilver = 100;

    /// <summary>1 金是几银。</summary>
    public const int SilverPerGold = 100;

    /// <summary>金币那一位，<c>{0}</c> 填几个。</summary>
    public const string GoldKey = "ui.money.gold";

    /// <summary>银币那一位，<c>{0}</c> 填几个。</summary>
    public const string SilverKey = "ui.money.silver";

    /// <summary>铜币那一位，<c>{0}</c> 填几个。</summary>
    public const string CopperKey = "ui.money.copper";

    /// <summary>两位之间夹的那一段。</summary>
    public const string BetweenKey = "ui.money.between";

    /// <summary>上面那几条键，给核文本表用。</summary>
    public static readonly IReadOnlyList<string> TextKeys = [GoldKey, SilverKey, CopperKey, BetweenKey];

    /// <summary>这么多钱写成一串。</summary>
    /// <param name="copper">多少钱，以铜计，不得为负。</param>
    /// <param name="text">文本表。</param>
    public static string Of(int copper, TextCatalog text)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(copper);
        ArgumentNullException.ThrowIfNull(text);

        const int copperPerGold = CopperPerSilver * SilverPerGold;
        (string Key, int Count)[] parts =
        [
            (GoldKey, copper / copperPerGold),
            (SilverKey, copper % copperPerGold / CopperPerSilver),
            (CopperKey, copper % CopperPerSilver),
        ];
        var shown = parts.Where(p => p.Count > 0).Select(p => Format(text, p.Key, p.Count)).ToList();
        return shown.Count > 0 ? string.Join(text[BetweenKey], shown) : Format(text, CopperKey, 0);
    }

    /// <summary>按文本表里那一条的写法填值。那一条的占位写错了是内容的错，报出是哪一条。</summary>
    private static string Format(TextCatalog text, string key, int count)
    {
        var template = text[key];
        try
        {
            return string.Format(CultureInfo.InvariantCulture, template, count);
        }
        catch (FormatException e)
        {
            throw new InvalidDataException($"文本表里「{key}」那一条的占位写错了（「{template}」，要填 1 个）：{e.Message}", e);
        }
    }
}
