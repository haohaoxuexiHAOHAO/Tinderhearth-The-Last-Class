using Tinderhearth.Rules.UI;

namespace Tinderhearth.Rules.Foundation.Terrain;

/// <summary>显示层用的四份材质：着色器在代码里，颜色、快慢与长短填在材质里，作者在检查器里调。</summary>
public enum OutdoorLook
{
    /// <summary>草与土：陆地那几层都用它，往草、土那两种底色上加大斑、草芽与土坑。</summary>
    Ground,

    /// <summary>浅水：往浅水的底色上加水纹与闪光。</summary>
    Shallow,

    /// <summary>深水：照代码算好的交界画过渡色，里头是深水的底色加水纹。</summary>
    Deep,

    /// <summary>岸边：亮线、崖脚的白浪与倒影。</summary>
    Shoreline,
}

/// <summary>检查器里那一格放的材质是什么样。</summary>
public enum LookState
{
    /// <summary>没放。</summary>
    Missing,

    /// <summary>放了，但不是着色器材质，或者它没有着色器。</summary>
    NotShader,

    /// <summary>着色器材质，有着色器。</summary>
    Ready,
}

/// <summary>检查器里放的一份材质，由引擎层读出来。</summary>
/// <param name="Look">哪一份。</param>
/// <param name="Field">那一格叫什么，报错时照它说。</param>
/// <param name="State">放了没有、是不是着色器材质。</param>
/// <param name="Colours">着色器里每个颜色参数：名字 → 材质里填的颜色；没填是 <c>null</c>。不是 <see cref="LookState.Ready"/> 时是空的。</param>
public sealed record WiredLook(OutdoorLook Look, string Field, LookState State, IReadOnlyDictionary<string, PixelColor?> Colours);

/// <summary>四份材质对不对：载入时核一次，几处不对一次全报。</summary>
/// <remarks>
/// 草、裸土与浅水的着色器只认整块那一种底色，所以材质里的底色与图块表上的整块不一样时，那种地形上什么花纹都不加，而这不报错；
/// 深水不铺图块，颜色全从材质来，整块只画数据层的深水标记瓦片，两边不一样时刷数据层看到的与游戏里的不是一种颜色。
/// 填了色板以外的颜色，画面上就多出一种色板外的颜色。这几样在 Godot 里看不出是哪一格填错了，所以在这里核。
/// 快慢、密度与长短不核：填 0 是关掉那一样，看得见。
/// </remarks>
public static class OutdoorLookCheck
{
    /// <summary>一份材质里哪个颜色参数要等于地面图块表上哪一种地形的整块。名字照着色器里的写法。</summary>
    public static IReadOnlyList<(string Uniform, OutdoorTerrain Terrain)> BasesOf(OutdoorLook look) => look switch
    {
        OutdoorLook.Ground => [("grass_base", OutdoorTerrain.Grass), ("dirt_base", OutdoorTerrain.Dirt)],
        OutdoorLook.Shallow => [("base_color", OutdoorTerrain.Shallow)],
        OutdoorLook.Deep => [("base_color", OutdoorTerrain.Deep)],
        _ => [],
    };

    /// <summary>核四份材质。全对返回空表。</summary>
    /// <param name="looks">检查器里放的那几份。</param>
    /// <param name="ground">地面那张图块表；没放、或者大小不对时是 <c>null</c>，那时不拿整块核底色。</param>
    /// <param name="palette">色板里的每一种颜色。</param>
    public static IReadOnlyList<string> Problems(IReadOnlyList<WiredLook> looks, SheetImage? ground, IReadOnlySet<PixelColor> palette)
    {
        ArgumentNullException.ThrowIfNull(looks);
        ArgumentNullException.ThrowIfNull(palette);

        var problems = new List<string>();
        foreach (var look in looks)
        {
            if (look.State == LookState.Missing)
            {
                problems.Add($"{look.Field} 没放材质：要放{Label(look.Look)}那一份（assets/self-drawn/tiles/ 下的 .tres）");
                continue;
            }

            if (look.State == LookState.NotShader)
            {
                problems.Add($"{look.Field} 放的不是着色器材质（ShaderMaterial），或者它没有着色器");
                continue;
            }

            foreach (var (uniform, _) in BasesOf(look.Look).Where(b => !look.Colours.ContainsKey(b.Uniform)))
            {
                problems.Add($"{look.Field} 的着色器里没有 {uniform}：{Label(look.Look)}要用 src/World/Terrain/{ShaderOf(look.Look)}");
            }

            foreach (var (name, colour) in look.Colours.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                if (colour is not { } set)
                {
                    problems.Add($"{look.Field} 的 {name} 没填颜色");
                }
                else if (!palette.Contains(set))
                {
                    problems.Add($"{look.Field} 的 {name} 是 {set}，不在色板里");
                }
            }

            if (ground is not null)
            {
                BaseProblems(look, ground, problems);
            }
        }

        return problems;
    }

    /// <summary>底色与图块表上的整块一样不一样：数整块里有几个像素不是那个颜色。</summary>
    private static void BaseProblems(WiredLook look, SheetImage ground, List<string> problems)
    {
        var unit = UIMetrics.BaseUnit;
        foreach (var (uniform, terrain) in BasesOf(look.Look))
        {
            if (look.Colours.GetValueOrDefault(uniform) is not { } colour)
            {
                continue;
            }

            var block = OutdoorSheetLayout.TerrainOf(terrain).Block;
            var off = Enumerable.Range(block.Row * unit, block.Height * unit)
                .SelectMany(y => Enumerable.Range(block.Column * unit, block.Width * unit).Select(x => ground.At(x, y)))
                .Count(pixel => pixel != colour);
            if (off > 0)
            {
                var why = terrain == OutdoorTerrain.Deep
                    ? "两边要一样：游戏里的深水照材质里这一格画，刷数据层时看到的是整块"
                    : $"两边要一样，着色器才认得出{Terrain(terrain)}";
                problems.Add($"{look.Field} 的 {uniform} 是 {colour}，地面图块表上{Terrain(terrain)}那块整块有 {off} 个像素不是这个颜色：{why}");
            }
        }
    }

    private static string Label(OutdoorLook look) => look switch
    {
        OutdoorLook.Ground => "草与土",
        OutdoorLook.Shallow => "浅水",
        OutdoorLook.Deep => "深水",
        _ => "岸边亮线、白浪与倒影",
    };

    private static string ShaderOf(OutdoorLook look) => look switch
    {
        OutdoorLook.Ground => "outdoor_ground.gdshader",
        OutdoorLook.Shallow => "outdoor_water.gdshader",
        OutdoorLook.Deep => "outdoor_deep.gdshader",
        _ => "outdoor_shoreline.gdshader",
    };

    private static string Terrain(OutdoorTerrain terrain) => terrain switch
    {
        OutdoorTerrain.Dirt => "裸土",
        OutdoorTerrain.Grass => "草",
        OutdoorTerrain.Shallow => "浅水",
        _ => "深水",
    };
}
