using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Tests.Economy;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 右上角那一块：作者那一整张原尺寸贴右上角，不坐深色底；季节格、第几天与时刻、金银铜三格都在那一张里、两两不重叠；
/// 上面那条写「第几天 时刻」，下面写金银铜三个数，是 0 写 0，金币多了写到四个 9。
/// </summary>
/// <remarks>
/// 可读带、不压角色与两两不重叠那几条账由 <c>HudTests</c> 对每一块一起判，这里只钉这一块自己的形状与写法。
/// 几格的坐标照作者那张图量的，对不对图只能作者实机看；这里核的是它们不出那一张、不叠在一起、数的那三格挨着各自那枚币的左边。
/// </remarks>
public class DayPanelTests
{
    private static readonly TextCatalog Fake = new(new Dictionary<string, string>
    {
        [DayPanelView.DayLineKey] = "day:{0}:{1}",
    });

    [Fact]
    public void 贴右上角_原尺寸_不坐深色底()
    {
        var size = HudLayout.SizeOf(HudBlock.DayPanel);

        Assert.Equal((DayPanelLayout.Width, DayPanelLayout.Height), (size.Width, size.Height));
        Assert.Equal((0, 0), HudLayout.InsetOf(HudBlock.DayPanel));
        Assert.Equal(new HudPlacement(HudAnchor.TopRight, UIMetrics.SafeMargin, UIMetrics.SafeMargin), HudLayout.PlacementOf(HudBlock.DayPanel));
    }

    [Fact]
    public void 几格都在那一张里_两两不重叠()
    {
        var panel = new HudRect(0, 0, DayPanelLayout.Width, DayPanelLayout.Height);
        var cells = DayPanelLayout.Cells;

        Assert.All(cells, cell => Assert.True(
            cell.X >= 0 && cell.Y >= 0 && cell.Right <= panel.Right && cell.Bottom <= panel.Bottom, $"{cell} 出了那一张"));
        for (var i = 0; i < cells.Count; i++)
        {
            for (var j = i + 1; j < cells.Count; j++)
            {
                Assert.False(cells[i].Overlaps(cells[j]), $"{cells[i]} 与 {cells[j]} 叠在一起");
            }
        }
    }

    [Fact]
    public void 季节格与天气格一个小图标大_字条一行高()
    {
        Assert.Equal((UIMetrics.IconSmall, UIMetrics.IconSmall), (DayPanelLayout.Season.Width, DayPanelLayout.Season.Height));
        Assert.Equal((UIMetrics.IconSmall, UIMetrics.IconSmall), (DayPanelLayout.Weather.Width, DayPanelLayout.Weather.Height));
        Assert.All(
            [DayPanelLayout.DayLine, DayPanelLayout.Gold, DayPanelLayout.Silver, DayPanelLayout.Copper],
            cell => Assert.Equal(UIMetrics.LineHeight, cell.Height));
    }

    [Fact]
    public void 上面写第几天与时刻_季节只交图标()
    {
        var world = TestWorlds.On(new GameDate(1, Season.Summer, 3), PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled), TestBags.Empty());
        world.AdvanceMinutes(ClockTime.At(14, 27).Minutes - ClockTime.Wake.Minutes);

        var view = DayPanelView.Of(world, Fake);

        Assert.Equal("day:3:14:20", view.DayLine);
        Assert.Equal(Season.Summer, view.Season);
    }

    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(5, 0, 0, 5)]
    [InlineData(1234567, 123, 45, 67)]
    [InlineData(10000, 1, 0, 0)]
    public void 钱拆成金银铜三个数_是0写0(int copper, int gold, int silver, int copperLeft)
    {
        Assert.Equal((gold, silver, copperLeft), DayPanelView.Coins(copper));
    }

    [Fact]
    public void 金币超过四位写四个9()
    {
        var world = TestWorlds.On(Calendar.StartDate, PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled), TestBags.Empty());
        Assert.True(world.Wallet.TrySpend(world.Wallet.Copper));
        world.Wallet.Add((12345 * 10000) + (6 * 100) + 7);

        var view = DayPanelView.Of(world, Fake);

        Assert.Equal(("9999", "6", "7"), (view.Gold, view.Silver, view.Copper));
    }

    [Fact]
    public void 四季各有一个标识_照一年里的先后()
    {
        Assert.Equal(["spring", "summer", "autumn", "winter"], DayPanelView.SeasonIds);
    }

    [Fact]
    public void 文本表里有要的每一条()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var table = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));

        Assert.Empty(table.MissingKeys(DayPanelView.TextKeys));
    }
}
