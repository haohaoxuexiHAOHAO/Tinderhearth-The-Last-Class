using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 讨伐那一屏左上角那一块：作者画的两张，画委托特性的那一张与不画的那一张。几格都在那一张里、两两不重叠；天气、白天黑夜与
/// 委托特性那三格正好是图上透明的空格，不画特性的那一张第三格是填满的；写第几轮那一格落在一色铺满的羊皮纸上；两张只差第三格。
/// 拿生成器拷进来的那两张逐像素对，作者换了图这里先红。
/// </summary>
public class BattleInfoPanelTests
{
    private const string WithTrait = "battle_info_panel.png";
    private const string NoTrait = "battle_info_panel_no_trait.png";

    private static PngPixels Panel(string file) =>
        PngPixels.Read(Path.Combine(RepoFiles.Root(), "assets", "self-drawn", "ui", "hud", file));

    [Theory]
    [InlineData(WithTrait)]
    [InlineData(NoTrait)]
    public void 几格都在那一张里_两两不重叠(string file)
    {
        var image = Panel(file);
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
    [InlineData(WithTrait, 0, nameof(BattleInfoPanelLayout.Weather))]
    [InlineData(WithTrait, 1, nameof(BattleInfoPanelLayout.DayPhase))]
    [InlineData(WithTrait, 2, nameof(BattleInfoPanelLayout.Trait))]
    [InlineData(NoTrait, 0, nameof(BattleInfoPanelLayout.Weather))]
    [InlineData(NoTrait, 1, nameof(BattleInfoPanelLayout.DayPhase))]
    public void 图标格正好是图上透明的空格(string file, int index, string which)
    {
        var cell = BattleInfoPanelLayout.IconCells[index];
        var image = Panel(file);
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

        Assert.True(problems.Count == 0, $"{file} 的 {which} 那一格 {cell}：" + string.Join("；", problems.Take(6)));
    }

    [Fact]
    public void 不画特性的那一张第三格是填满的()
    {
        var image = Panel(NoTrait);
        var cell = BattleInfoPanelLayout.Trait;
        for (var y = cell.Y; y < cell.Bottom; y++)
        {
            for (var x = cell.X; x < cell.Right; x++)
            {
                Assert.True(image.At(x, y).A == 255, $"({x},{y}) 是透明的：不画特性时那一格要填满，不露出底下的画面");
            }
        }
    }

    [Fact]
    public void 两张只差第三格()
    {
        var with = Panel(WithTrait);
        var without = Panel(NoTrait);
        var cell = BattleInfoPanelLayout.Trait;
        for (var y = 0; y < with.Height; y++)
        {
            for (var x = 0; x < with.Width; x++)
            {
                var inTrait = x >= cell.X && x < cell.Right && y >= cell.Y && y < cell.Bottom;
                if (!inTrait)
                {
                    Assert.True(with.At(x, y) == without.At(x, y), $"({x},{y}) 两张不一样：格子要在同一处，换张时别的格子不挪");
                }
            }
        }
    }

    [Theory]
    [InlineData(WithTrait)]
    [InlineData(NoTrait)]
    public void 写第几轮那一格落在一色铺满的羊皮纸上(string file)
    {
        var image = Panel(file);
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
