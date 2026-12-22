using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 讨伐那一屏左上角那一块：几格都在作者那一张里、两两不重叠；天气、白天黑夜与委托特性那三格正好是图上那三个透明的空格，
/// 写第几轮那一格落在一色铺满的羊皮纸上。拿生成器拷进来的那一张逐像素对，作者换了图这里先红。
/// </summary>
public class BattleInfoPanelTests
{
    private static PngPixels Panel() =>
        PngPixels.Read(Path.Combine(RepoFiles.Root(), "assets", "self-drawn", "ui", "hud", "battle_info_panel.png"));

    [Fact]
    public void 几格都在那一张里_两两不重叠()
    {
        var image = Panel();
        Assert.Equal((BattleInfoPanelLayout.Width, BattleInfoPanelLayout.Height), (image.Width, image.Height));
        var cells = BattleInfoPanelLayout.Cells;
        Assert.All(cells, cell => Assert.True(
            cell.X >= 0 && cell.Y >= 0 && cell.Right <= image.Width && cell.Bottom <= image.Height, $"{cell} 出了那一张"));
        for (var i = 0; i < cells.Count; i++)
        {
            for (var j = i + 1; j < cells.Count; j++)
            {
                Assert.False(cells[i].Overlaps(cells[j]), $"{cells[i]} 与 {cells[j]} 叠在一起");
            }
        }
    }

    /// <summary>空格里每一个像素都透明，四边外面那一圈都不透明：图标盖上去正好填满，不露边、不压框。</summary>
    [Theory]
    [InlineData(0, nameof(BattleInfoPanelLayout.Weather))]
    [InlineData(1, nameof(BattleInfoPanelLayout.DayPhase))]
    [InlineData(2, nameof(BattleInfoPanelLayout.Trait))]
    public void 三个图标格正好是图上透明的那三个空格(int index, string which)
    {
        var cell = BattleInfoPanelLayout.IconCells[index];
        var image = Panel();
        var problems = new List<string>();
        for (var y = cell.Y - 1; y <= cell.Bottom; y++)
        {
            for (var x = cell.X - 1; x <= cell.Right; x++)
            {
                var inside = x >= cell.X && x < cell.Right && y >= cell.Y && y < cell.Bottom;
                if ((image.At(x, y).A == 0) != inside)
                {
                    problems.Add($"({x},{y}) {(inside ? "该透明却画了东西" : "该是框却透明")}");
                }
            }
        }

        Assert.True(problems.Count == 0, $"{which} 那一格 {cell}：" + string.Join("；", problems.Take(6)));
    }

    [Fact]
    public void 写第几轮那一格落在一色铺满的羊皮纸上()
    {
        var image = Panel();
        var cell = BattleInfoPanelLayout.Round;
        var paper = image.At(cell.X, cell.Y);
        Assert.Equal(255, paper.A);
        for (var y = cell.Y; y < cell.Bottom; y++)
        {
            for (var x = cell.X; x < cell.Right; x++)
            {
                Assert.True(image.At(x, y) == paper, $"({x},{y}) 不是羊皮纸那一色");
            }
        }
    }
}
