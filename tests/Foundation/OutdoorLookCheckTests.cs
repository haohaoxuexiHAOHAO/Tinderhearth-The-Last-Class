using Tinderhearth.Rules.Foundation.Terrain;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Foundation;

/// <summary>显示层的四份材质：放齐、颜色都在色板里、底色与图块表上的整块一样就不报。</summary>
/// <remarks>色板与图块表用拼出来的：几种颜色当色板，地面那张每一块整块平涂一种颜色。</remarks>
public class OutdoorLookCheckTests
{
    private const int Unit = UIMetrics.BaseUnit;

    private static readonly PixelColor Grass = new(120, 138, 84);
    private static readonly PixelColor Dirt = new(186, 158, 113);
    private static readonly PixelColor Shallow = new(111, 151, 162);
    private static readonly PixelColor Deep = new(40, 66, 81);
    private static readonly PixelColor Accent = new(200, 228, 231);
    private static readonly PixelColor OffPalette = new(1, 2, 3);

    private static readonly IReadOnlySet<PixelColor> Palette = new HashSet<PixelColor> { Grass, Dirt, Shallow, Deep, Accent };

    private static PixelColor BlockColour(OutdoorTerrain terrain) => terrain switch
    {
        OutdoorTerrain.Grass => Grass,
        OutdoorTerrain.Dirt => Dirt,
        OutdoorTerrain.Shallow => Shallow,
        _ => Deep,
    };

    /// <summary>地面那张：每一块整块平涂那种地形的颜色，别处透明。</summary>
    private static SheetImage Ground()
    {
        var (width, height) = (OutdoorSheetLayout.WidthCells * Unit, OutdoorSheetLayout.GroundRows * Unit);
        var pixels = new PixelColor?[width * height];
        foreach (var terrain in OutdoorSheetLayout.Terrains)
        {
            foreach (var cell in terrain.Block.Cells)
            {
                for (var j = 0; j < Unit; j++)
                {
                    for (var i = 0; i < Unit; i++)
                    {
                        pixels[(((cell.Row * Unit) + j) * width) + (cell.Column * Unit) + i] = BlockColour(terrain.Terrain);
                    }
                }
            }
        }

        return new SheetImage(width, height, pixels);
    }

    /// <summary>一份放齐了的材质：底色照整块填，另外一个颜色参数填色板里的一种。</summary>
    private static WiredLook Ready(OutdoorLook look)
    {
        var colours = OutdoorLookCheck.BasesOf(look).ToDictionary(b => b.Uniform, b => (PixelColor?)BlockColour(b.Terrain));
        colours["highlight"] = Accent;
        return new WiredLook(look, $"{look}Look", LookState.Ready, colours);
    }

    private static List<WiredLook> Good() => [.. Enum.GetValues<OutdoorLook>().Select(Ready)];

    private static List<WiredLook> With(OutdoorLook look, Func<WiredLook, WiredLook> change) =>
        [.. Good().Select(l => l.Look == look ? change(l) : l)];

    private static WiredLook Recolour(WiredLook look, string name, PixelColor? colour) =>
        look with { Colours = new Dictionary<string, PixelColor?>(look.Colours) { [name] = colour } };

    [Fact]
    public void 放齐了不报()
    {
        Assert.Empty(OutdoorLookCheck.Problems(Good(), Ground(), Palette));
    }

    [Theory]
    [InlineData(LookState.Missing, "DeepLook 没放材质")]
    [InlineData(LookState.NotShader, "DeepLook 放的不是着色器材质")]
    public void 没放或不是着色器材质(LookState state, string expected)
    {
        var looks = With(OutdoorLook.Deep, l => l with { State = state, Colours = new Dictionary<string, PixelColor?>() });

        Assert.Contains(expected, Assert.Single(OutdoorLookCheck.Problems(looks, Ground(), Palette)));
    }

    /// <summary>着色器里没有代码要核的那个底色参数：多半是放错了着色器，报出它该用哪一份。</summary>
    [Fact]
    public void 着色器里没有底色参数()
    {
        var looks = With(OutdoorLook.Ground, l => l with
        {
            Colours = l.Colours.Where(pair => pair.Key != "dirt_base").ToDictionary(pair => pair.Key, pair => pair.Value),
        });

        Assert.Contains("没有 dirt_base：草与土要用 src/World/Terrain/outdoor_ground.gdshader",
            Assert.Single(OutdoorLookCheck.Problems(looks, Ground(), Palette)));
    }

    [Fact]
    public void 颜色没填或不在色板里()
    {
        var looks = With(OutdoorLook.Shoreline, l => Recolour(Recolour(l, "highlight", null), "foam", OffPalette));
        var problems = OutdoorLookCheck.Problems(looks, Ground(), Palette);

        Assert.Equal(2, problems.Count);
        Assert.Contains("ShorelineLook 的 foam 是 #010203，不在色板里", problems[0]);
        Assert.Contains("ShorelineLook 的 highlight 没填颜色", problems[1]);
    }

    /// <summary>浅水的底色填成了深水的：浅水那块整块的每个像素都不是它，报一行，点到那一块。</summary>
    [Fact]
    public void 底色与整块不一样()
    {
        var looks = With(OutdoorLook.Shallow, l => Recolour(l, "base_color", Deep));
        var block = OutdoorSheetLayout.TerrainOf(OutdoorTerrain.Shallow).Block;

        var line = Assert.Single(OutdoorLookCheck.Problems(looks, Ground(), Palette));
        Assert.Contains($"浅水那块整块有 {block.Width * block.Height * Unit * Unit} 个像素不是这个颜色", line);
    }

    /// <summary>深水不铺图块，整块只画数据层的标记瓦片：对不上时说的是两处颜色不一样，不是着色器认不出。</summary>
    [Fact]
    public void 深水的底色与整块不一样()
    {
        var looks = With(OutdoorLook.Deep, l => Recolour(l, "base_color", Shallow));

        var line = Assert.Single(OutdoorLookCheck.Problems(looks, Ground(), Palette));
        Assert.Contains("游戏里的深水照材质里这一格画", line);
        Assert.DoesNotContain("着色器才认得出", line);
    }

    /// <summary>图块表没放或大小不对时不拿整块核，免得把那一处再报一遍。</summary>
    [Fact]
    public void 没有图块表时不核底色()
    {
        var looks = With(OutdoorLook.Shallow, l => Recolour(l, "base_color", Deep));

        Assert.Empty(OutdoorLookCheck.Problems(looks, ground: null, Palette));
    }
}
