using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 寒冷、诅咒、露出破绽换色的对照表：一个颜色一行，四格都要写、名字都在色板里，一个颜色只有一行；
/// 几样一起挂着照露出破绽、寒冷、诅咒的先后；图上用到而表里没有的颜色报出来。
/// 工程里那一张给色板里每一个颜色都写了一行，换出来的也都在色板里。
/// </summary>
public class StatusRecolorTests
{
    private static readonly Dictionary<string, PixelColor> Palette = new(StringComparer.Ordinal)
    {
        ["skin 3"] = new PixelColor(200, 150, 120),
        ["outline 1"] = new PixelColor(10, 10, 10),
        ["ice 4"] = new PixelColor(150, 200, 230),
        ["plum 4"] = new PixelColor(150, 100, 160),
        ["ash 5"] = new PixelColor(133, 133, 143),
    };

    private const string Table = """
        { "rows": [
          { "from": "skin 3", "chill": "ice 4", "cursed": "plum 4", "exposed": "ash 5" },
          { "from": "outline 1", "chill": "outline 1", "cursed": "outline 1", "exposed": "outline 1" }
        ] }
        """;

    [Fact]
    public void 照表换成色板里对应的冷色紫色与灰_描边照旧()
    {
        var recolor = StatusRecolor.Parse(Table, Palette);

        Assert.Equal(Palette["ice 4"], recolor.MapFor(StatusRecolor.Chill)[Palette["skin 3"]]);
        Assert.Equal(Palette["plum 4"], recolor.MapFor(StatusRecolor.Cursed)[Palette["skin 3"]]);
        Assert.Equal(Palette["ash 5"], recolor.MapFor(StatusRecolor.Exposed)[Palette["skin 3"]]);
        Assert.Equal(Palette["outline 1"], recolor.MapFor(StatusRecolor.Exposed)[Palette["outline 1"]]);
    }

    [Theory]
    [InlineData(new[] { "cursed", "chill" }, "chill")]
    [InlineData(new[] { "chill", "exposed", "cursed" }, "exposed")]
    [InlineData(new[] { "burn", "cursed" }, "cursed")]
    [InlineData(new[] { "burn" }, null)]
    public void 几样一起挂着照露出破绽寒冷诅咒的先后_都没挂不换(string[] held, string? expected)
    {
        Assert.Equal(expected, StatusRecolor.Which(held));
    }

    [Fact]
    public void 图上用到而表里没有的颜色报出来_不重复()
    {
        var recolor = StatusRecolor.Parse(Table, Palette);
        var stray = new PixelColor(1, 2, 3);

        Assert.Equal([stray], recolor.Missing([Palette["skin 3"], stray, stray]));
    }

    [Fact]
    public void 名字不在色板里_一格没写_一个颜色写了两行_一次全报()
    {
        const string wrong = """
            { "rows": [
              { "from": "skin 3", "chill": "ice 9", "cursed": "plum 4", "exposed": "ash 5" },
              { "from": "outline 1", "chill": "outline 1", "cursed": "outline 1", "exposed": "outline 1" },
              { "from": "outline 1", "chill": "ice 4", "cursed": "plum 4", "exposed": "ash 5" },
              { "from": "ice 4", "chill": "ice 4", "cursed": "plum 4" }
            ] }
            """;

        var error = Assert.Throws<InvalidDataException>(() => StatusRecolor.Parse(wrong, Palette));

        Assert.Contains("第 1 行写的「ice 9」不在色板里", error.Message, StringComparison.Ordinal);
        Assert.Contains("「outline 1」写了不止一行", error.Message, StringComparison.Ordinal);
        Assert.Contains("第 4 行没写 exposed", error.Message, StringComparison.Ordinal);
    }

    /// <summary>工程里那一张：色板里每一个颜色都有一行，读得进来；色板加了颜色忘了重跑那个入口，这一条就红。</summary>
    [Fact]
    public void 工程里那一张给色板里每一个颜色都写了一行()
    {
        var root = RepoFiles.Root();
        var palette = Tinderhearth.Rules.UI.Palette.Parse(
            File.ReadAllLines(Path.Combine(root, "assets", "self-drawn", "palette.gpl")), "palette.gpl").Entries;
        var json = File.ReadAllText(Path.Combine(root, "data", "config", "status_recolor.json"));

        var recolor = StatusRecolor.Parse(json, palette);

        Assert.Empty(recolor.Missing(palette.Values));
    }
}
