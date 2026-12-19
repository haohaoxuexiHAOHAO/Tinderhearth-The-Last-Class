namespace Tinderhearth.Rules.UI;

/// <summary>羊皮纸那一张的像素：规则层不引用 Godot，引擎层把贴图读成这个交过来。</summary>
/// <param name="Width">宽，像素。</param>
/// <param name="Height">高，像素。</param>
/// <param name="Rgba">逐行从左到右，一个像素一个 <c>0xRRGGBBAA</c>，个数是宽乘高。</param>
public sealed record ParchmentImage(int Width, int Height, IReadOnlyList<uint> Rgba)
{
    /// <summary>取一个像素。全透明的一律记成 0：透明处原来存的是什么颜色看不见，不算数。</summary>
    public uint At(int x, int y)
    {
        var pixel = Rgba[(y * Width) + x];
        return (pixel & 0xFF) == 0 ? 0u : pixel;
    }
}

/// <summary>羊皮纸的四条边。</summary>
public enum ParchmentSide
{
    /// <summary>上边。</summary>
    Top,

    /// <summary>右边。</summary>
    Right,

    /// <summary>下边。</summary>
    Bottom,

    /// <summary>左边。</summary>
    Left,
}

/// <summary>边上的一段是哪一种。</summary>
public enum ParchmentRunKind
{
    /// <summary>平的那一段：把几处装饰连起来。</summary>
    Flat,

    /// <summary>缺口：那一条横截面里有透明的像素。</summary>
    Notch,

    /// <summary>深浅条：不透明，跟平的那一段不一样。</summary>
    Strip,
}

/// <summary>源图上的一段：从第 <paramref name="Source"/> 条横截面起，一样的 <paramref name="Length"/> 条。</summary>
/// <param name="Source">上下两边是第几列，左右两边是第几行，都是源图里的坐标。</param>
/// <param name="Length">源图上有几条，像素。</param>
/// <param name="Kind">哪一种。</param>
public readonly record struct ParchmentRun(int Source, int Length, ParchmentRunKind Kind);

/// <summary>边上的一处装饰：挨着的几段，整处搬，不拆开、不切半。</summary>
public sealed record ParchmentFeature(IReadOnlyList<ParchmentRun> Runs);

/// <summary>一条边：平的那一段取源图哪一条横截面，边上认出了哪几处装饰（可以一处都没有）。</summary>
public sealed record ParchmentEdge(ParchmentSide Side, int Flat, IReadOnlyList<ParchmentFeature> Features);

/// <summary>认出来的一整张：四个角多大，四条边各是什么样。中间那一块一色，从源图 (角, 角) 那一点取。</summary>
public sealed record ParchmentModel(int Corner, IReadOnlyList<ParchmentEdge> Edges)
{
    /// <summary>取一条边。</summary>
    public ParchmentEdge Of(ParchmentSide side) => Edges.First(e => e.Side == side);
}

/// <summary>认的结果：认得出就有 <see cref="Model"/>，认不出就是 <c>null</c>，原因在 <see cref="Problems"/>。</summary>
public sealed record ParchmentReading(ParchmentModel? Model, IReadOnlyList<string> Problems);

/// <summary>一段长短的范围，像素，两头都含。</summary>
public readonly record struct LengthRange(int Min, int Max);

/// <summary>羊皮纸边上每一段长短的范围：作者在检查器里填，素材资源里羊皮纸那一格。</summary>
/// <param name="Notch">缺口里每一段。</param>
/// <param name="Strip">深浅条里每一段。</param>
/// <param name="Gap">两处装饰之间平的那一段，也是角与挨着它的那一处装饰之间那一段。</param>
public sealed record ParchmentRanges(LengthRange Notch, LengthRange Strip, LengthRange Gap)
{
    /// <summary>哪几项没填或填反了，一项一条；全对是空的。</summary>
    public IReadOnlyList<string> Problems()
    {
        // 名字跟检查器里那几组的名字一样（代码仓 src/UI/ParchmentPiece.cs 的 ExportGroup），每组两格 Min、Max。
        var problems = new List<string>();
        Check("缺口每一段", Notch, problems);
        Check("深浅条每一段", Strip, problems);
        Check("两处之间平的那一段", Gap, problems);
        return problems;
    }

    /// <summary>一种段取哪一个范围。</summary>
    public LengthRange Of(ParchmentRunKind kind) => kind switch
    {
        ParchmentRunKind.Notch => Notch,
        ParchmentRunKind.Strip => Strip,
        _ => Gap,
    };

    private static void Check(string name, LengthRange range, List<string> problems)
    {
        if (range.Min < 1 || range.Max < 1)
        {
            problems.Add($"{name}没填：Min 与 Max 都要至少 1 像素，现在是 {range.Min} 与 {range.Max}");
        }
        else if (range.Min > range.Max)
        {
            problems.Add($"{name}填反了：Min {range.Min} 比 Max {range.Max} 还大");
        }
    }
}

/// <summary>
/// 认羊皮纸那一张：四个角原样不动；每条边夹在两个角之间那一截，按横截面（垂直于边、一个角那么深的一条像素）
/// 切成一段段，最多的那一种是平的，挨着的其余几段合成一处装饰。
/// </summary>
/// <remarks>
/// 有透明像素的横截面是缺口，别的是深浅条。中间那一块要一色：画的时候整块按一色铺满。
/// 怎么画一张认得出的、检查器里那几格填什么，在设计仓 reference/godot/界面件怎么交、怎么换.md 的「调羊皮纸边上的装饰」。
/// </remarks>
public static class ParchmentArt
{
    private static readonly ParchmentSide[] Sides =
        [ParchmentSide.Top, ParchmentSide.Right, ParchmentSide.Bottom, ParchmentSide.Left];

    /// <summary>认一张。有一处认不出，<see cref="ParchmentReading.Model"/> 就是 <c>null</c>，每一处的原因都列出来。</summary>
    /// <param name="image">那一张的像素。</param>
    /// <param name="corner">四个角各多大，像素。</param>
    public static ParchmentReading Read(ParchmentImage image, int corner)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (image.Rgba.Count != image.Width * image.Height)
        {
            throw new ArgumentException($"像素 {image.Rgba.Count} 个，{image.Width}×{image.Height} 应当是 {image.Width * image.Height} 个", nameof(image));
        }

        if (corner < 1)
        {
            return new(null, [$"Corner（四个角多大）没填：要至少 1 像素，现在是 {corner}"]);
        }

        if (image.Width <= 2 * corner || image.Height <= 2 * corner)
        {
            return new(null, [$"图 {image.Width}×{image.Height} 放不下两个 {corner}×{corner} 的角再加一段边：Corner 填小一点"]);
        }

        var problems = new List<string>();
        CheckCentre(image, corner, problems);
        var edges = Sides.Select(side => ReadEdge(image, corner, side, problems)).ToList();
        return problems.Count > 0 ? new(null, problems) : new(new ParchmentModel(corner, edges), problems);
    }

    /// <summary>一条边的名字，报错用。</summary>
    public static string NameOf(ParchmentSide side) => side switch
    {
        ParchmentSide.Top => "上边",
        ParchmentSide.Right => "右边",
        ParchmentSide.Bottom => "下边",
        _ => "左边",
    };

    private static void CheckCentre(ParchmentImage image, int corner, List<string> problems)
    {
        var centre = image.At(corner, corner);
        for (var y = corner; y < image.Height - corner; y++)
        {
            for (var x = corner; x < image.Width - corner; x++)
            {
                if (image.At(x, y) != centre)
                {
                    problems.Add($"中间那一块不是一色：({x},{y}) 跟 ({corner},{corner}) 不一样，中间是按一色铺满的");
                    return;
                }
            }
        }
    }

    private static ParchmentEdge ReadEdge(ParchmentImage image, int corner, ParchmentSide side, List<string> problems)
    {
        var along = side is ParchmentSide.Top or ParchmentSide.Bottom ? image.Width : image.Height;
        var runs = new List<(int Source, int Length, uint[] Pixels)>();
        for (var i = corner; i < along - corner; i++)
        {
            var pixels = Slice(image, corner, side, i);
            if (runs.Count > 0 && runs[^1].Pixels.AsSpan().SequenceEqual(pixels))
            {
                runs[^1] = (runs[^1].Source, runs[^1].Length + 1, runs[^1].Pixels);
            }
            else
            {
                runs.Add((i, 1, pixels));
            }
        }

        var kinds = runs
            .GroupBy(r => string.Join(",", r.Pixels))
            .Select(g => (Key: g.Key, Count: g.Sum(r => r.Length), Source: g.First().Source))
            .OrderByDescending(k => k.Count)
            .ToList();
        if (kinds.Count > 1 && kinds[0].Count == kinds[1].Count)
        {
            var tied = kinds.Count(k => k.Count == kinds[0].Count);
            problems.Add($"{NameOf(side)}认不出平的那一段：有 {tied} 种横截面一样多（各 {kinds[0].Count} 条），"
                + "平的那一种要比别的哪一种都多");
        }

        var flat = kinds[0];
        var features = new List<ParchmentFeature>();
        var current = new List<ParchmentRun>();
        foreach (var run in runs)
        {
            if (string.Join(",", run.Pixels) == flat.Key)
            {
                if (current.Count > 0)
                {
                    features.Add(new ParchmentFeature(current));
                    current = [];
                }

                continue;
            }

            var kind = run.Pixels.Any(p => p == 0) ? ParchmentRunKind.Notch : ParchmentRunKind.Strip;
            current.Add(new ParchmentRun(run.Source, run.Length, kind));
        }

        if (current.Count > 0)
        {
            features.Add(new ParchmentFeature(current));
        }

        return new ParchmentEdge(side, flat.Source, features);
    }

    /// <summary>第 <paramref name="index"/> 条横截面：从外边往里一个角那么深。</summary>
    private static uint[] Slice(ParchmentImage image, int corner, ParchmentSide side, int index)
    {
        var pixels = new uint[corner];
        for (var depth = 0; depth < corner; depth++)
        {
            pixels[depth] = side switch
            {
                ParchmentSide.Top => image.At(index, depth),
                ParchmentSide.Bottom => image.At(index, image.Height - 1 - depth),
                ParchmentSide.Left => image.At(depth, index),
                _ => image.At(image.Width - 1 - depth, index),
            };
        }

        return pixels;
    }
}

/// <summary>画出来的一截：源图上第 <paramref name="Source"/> 条横截面，铺在这一边从 <paramref name="Start"/> 起的 <paramref name="Length"/> 格。</summary>
/// <param name="Source">同 <see cref="ParchmentRun.Source"/>。</param>
/// <param name="Start">从这一边起头那个角的里侧量起，像素。</param>
/// <param name="Length">铺几格，像素。</param>
public readonly record struct ParchmentPlaced(int Source, int Start, int Length);

/// <summary>
/// 一块板的一条边怎么排：从起头那个角起，平的一段、一处装饰、平的一段……排到放不下为止，剩下的都是平的。
/// </summary>
/// <remarks>
/// 每一处装饰从这条边认出来的那几处里随机挑，里面每一段的长短在它那一种的范围里随机；两处之间、角与装饰之间
/// 平的那一段也在范围里随机，所以装饰碰不到角。装饰整处放下，放不下就不放，不会切掉半处。
/// 随机的种子由那一块板定（<see cref="SeedOf"/>）：同一块板每次排出来都一样。
/// </remarks>
public static class ParchmentLayout
{
    /// <summary>排一条边，交回从头到尾一截接一截、不重不漏的那几截。</summary>
    /// <param name="edge">这条边认出来是什么样。</param>
    /// <param name="length">两个角之间那一截有多长，像素；不到 1 就什么都不排。</param>
    /// <param name="ranges">每一段长短的范围，要先核过（<see cref="ParchmentRanges.Problems"/> 是空的）。</param>
    /// <param name="seed">这一块板这一条边的种子。</param>
    public static IReadOnlyList<ParchmentPlaced> Lay(ParchmentEdge edge, int length, ParchmentRanges ranges, int seed)
    {
        ArgumentNullException.ThrowIfNull(edge);
        ArgumentNullException.ThrowIfNull(ranges);
        if (ranges.Problems() is { Count: > 0 } problems)
        {
            throw new ArgumentException("羊皮纸的范围没核过：" + string.Join("；", problems), nameof(ranges));
        }

        var placed = new List<ParchmentPlaced>();
        if (length < 1)
        {
            return placed;
        }

        var random = new Random(seed);
        var position = 0;
        while (edge.Features.Count > 0)
        {
            var gap = Pick(random, ranges.Gap);
            var feature = edge.Features[random.Next(edge.Features.Count)];
            var runs = feature.Runs.Select(run => run with { Length = Pick(random, ranges.Of(run.Kind)) }).ToList();
            if (position + gap + runs.Sum(r => r.Length) + ranges.Gap.Min > length)
            {
                break;
            }

            placed.Add(new ParchmentPlaced(edge.Flat, position, gap));
            position += gap;
            foreach (var run in runs)
            {
                placed.Add(new ParchmentPlaced(run.Source, position, run.Length));
                position += run.Length;
            }
        }

        placed.Add(new ParchmentPlaced(edge.Flat, position, length - position));
        return placed;
    }

    /// <summary>
    /// 一块板一条边的种子：板的名字（引擎层给节点路径，游戏菜单再加上是哪一页）过一遍 FNV-1a，再跟边混一次。
    /// </summary>
    /// <remarks>不用 <see cref="string.GetHashCode()"/>：它每次启动都换一个值，同一块板下次打开就不一样了。</remarks>
    public static int SeedOf(string board, ParchmentSide side)
    {
        ArgumentNullException.ThrowIfNull(board);
        var hash = 2166136261u;
        foreach (var ch in board)
        {
            hash = unchecked((hash ^ ch) * 16777619u);
        }

        var mixed = unchecked(((ulong)hash << 32) | (uint)side);
        mixed = unchecked((mixed ^ (mixed >> 30)) * 0xBF58476D1CE4E5B9UL);
        mixed = unchecked((mixed ^ (mixed >> 27)) * 0x94D049BB133111EBUL);
        return unchecked((int)(mixed ^ (mixed >> 31)));
    }

    private static int Pick(Random random, LengthRange range) => random.Next(range.Min, range.Max + 1);
}
