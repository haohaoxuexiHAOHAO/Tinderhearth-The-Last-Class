using System.Globalization;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Text;

namespace Tinderhearth.Rules.UI;

/// <summary>右上角那一块写什么：这一季（季节格盖它的图标）、第几天与时刻那一行、金银铜三个数。</summary>
/// <remarks>
/// 排在哪在 <see cref="DayPanelLayout"/>。时刻照屏上的写法（<see cref="ClockDisplay"/>）；钱照 <see cref="MoneyText"/> 的进位拆成三个数，
/// 是 0 写 0，金币超过 <see cref="DayPanelLayout.GoldShownMax"/> 写它。季节不写字，只看图标：带上季名那一行放不下。
/// 字在文本表里，这里只挑哪一句、填进哪几个数。
/// </remarks>
/// <param name="Season">这一季。</param>
/// <param name="DayLine">第几天与时刻，例如「第 3 天 6:30」。</param>
/// <param name="Gold">金币那一格写的数。</param>
/// <param name="Silver">银币那一格写的数。</param>
/// <param name="Copper">铜币那一格写的数。</param>
public sealed record DayPanelView(Season Season, string DayLine, string Gold, string Silver, string Copper)
{
    /// <summary>第几天与时刻那一行，依次填这一季的第几天与时刻。</summary>
    public const string DayLineKey = "ui.hud.day_line";

    /// <summary>精力那一条的名字：不画在屏上，给视图模型那一格（<see cref="HudGauge.Label"/>）。</summary>
    public const string VigorLabelKey = "ui.hud.vigor";

    /// <summary>这一块与精力那一条的名字要在文本表里有的那几条。</summary>
    public static IReadOnlyList<string> TextKeys => [DayLineKey, VigorLabelKey];

    /// <summary>四季的标识，照一年里的先后：季节图标资源上写的就是它。</summary>
    public static IReadOnlyList<string> SeasonIds => [.. Economy.Calendar.SeasonOrder.Select(SeasonIdOf)];

    /// <summary>一季的标识：英文名小写，例如 spring。</summary>
    public static string SeasonIdOf(Season season) => Enum.IsDefined(season)
        ? season.ToString().ToLowerInvariant()
        : throw new ArgumentOutOfRangeException(nameof(season), season, "没有这一季");

    /// <summary>这一刻的世界在右上角那一块写成什么。</summary>
    public static DayPanelView Of(WorldState world, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(text);
        var template = text[DayLineKey];
        string dayLine;
        try
        {
            dayLine = string.Format(CultureInfo.InvariantCulture, template, world.Date.Day, ClockDisplay.Of(world.Time));
        }
        catch (FormatException e)
        {
            throw new InvalidDataException($"文本表里「{DayLineKey}」那一条的占位写错了（「{template}」，要填 2 个）：{e.Message}", e);
        }

        var (gold, silver, copper) = Coins(world.Wallet.Copper);
        return new DayPanelView(world.Date.Season, dayLine, Number(Math.Min(gold, DayPanelLayout.GoldShownMax)), Number(silver), Number(copper));
    }

    /// <summary>这么多铜拆成几金、几银、几铜，进位照 <see cref="MoneyText"/>。</summary>
    /// <param name="copper">多少钱，以铜计，不得为负。</param>
    public static (int Gold, int Silver, int Copper) Coins(int copper)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(copper);
        const int copperPerGold = MoneyText.CopperPerSilver * MoneyText.SilverPerGold;
        return (copper / copperPerGold, copper % copperPerGold / MoneyText.CopperPerSilver, copper % MoneyText.CopperPerSilver);
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
