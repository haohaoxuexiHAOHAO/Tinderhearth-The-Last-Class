using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Tests.Economy;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>右上角那一块：贴右上角，四行字一行一个行高；从上到下写季节与第几天、天气、时刻、钱。</summary>
/// <remarks>可读带、不压角色与两两不重叠那几条账由 <c>HudTests</c> 对每一块一起判，这里只钉这一块自己的形状与写法。</remarks>
public class DayPanelTests
{
    private static readonly TextCatalog Fake = new(new Dictionary<string, string>
    {
        [DayPanelLines.DateKey] = "date:{0}:{1}",
        [DayPanelLines.WeatherNoneKey] = "weather:none",
        ["season.spring"] = "春",
        [MoneyText.GoldKey] = "{0}金",
        [MoneyText.SilverKey] = "{0}银",
        [MoneyText.CopperKey] = "{0}铜",
        [MoneyText.BetweenKey] = "",
    });

    [Fact]
    public void 贴右上角_四行字一行一个行高()
    {
        var content = HudLayout.ContentSizeOf(HudBlock.DayPanel);

        Assert.Equal((HudLayout.DayPanelContentWidth, DayPanelLines.RowCount * UIMetrics.LineHeight), (content.Width, content.Height));
        Assert.Equal(new HudPlacement(HudAnchor.TopRight, UIMetrics.SafeMargin, UIMetrics.SafeMargin), HudLayout.PlacementOf(HudBlock.DayPanel));
    }

    /// <summary>从上到下：季节与第几天、天气（还没有，写暂无那一句）、时刻（十分钟一跳）、钱。</summary>
    [Fact]
    public void 四行依次写季节与第几天_天气_时刻_钱()
    {
        var world = TestWorlds.On(new GameDate(1, Season.Spring, 3), PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled), TestBags.Empty());
        world.AdvanceMinutes(ClockTime.At(14, 27).Minutes - ClockTime.Wake.Minutes);

        var lines = DayPanelLines.Of(world, Fake);

        Assert.Equal(["date:春:3", "weather:none", "14:20", MoneyText.Of(world.Wallet.Copper, Fake)], lines.InOrder);
        Assert.Equal(DayPanelLines.RowCount, lines.InOrder.Count);
    }

    [Fact]
    public void 文本表里有要的每一条()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var table = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));

        Assert.Empty(table.MissingKeys(DayPanelLines.TextKeys));
    }
}
