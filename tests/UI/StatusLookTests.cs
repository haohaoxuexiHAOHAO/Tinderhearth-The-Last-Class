using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 状态在身上的样子：同时挂几种时一次只冒一种、到点换下一种、新挂上的先插进来；几层冒几颗；撒的那一块跟着他那张图走，
/// 贴着画了的那一块与每一行画到哪，头顶的记号在蓝条下面；分几种颜色画的记号颜色要够、框角与火苗、毒泡、血珠各配各的动法，
/// 11 层起换大一号；样子那几份配错的一次全报。
/// </summary>
public class StatusLookTests
{
    private static readonly StatusLookSettings Settings = new(
        RotateSeconds: 2, BurstSeconds: 0.4, SideMargin: 5, TopMargin: 10, BottomMargin: 2, HeadDrop: 3);

    private static readonly Dictionary<string, PixelColor> Palette = new(StringComparer.Ordinal)
    {
        ["flame 3"] = new PixelColor(200, 90, 40),
        ["ash 6"] = new PixelColor(180, 180, 180),
    };

    [Fact]
    public void 只挂一种时一直冒它()
    {
        var rotation = new StatusLookRotation(2);

        rotation.Update(["burn"], 0);
        var turn = rotation.Update(["burn"], 9);

        Assert.Equal(("burn", 0.0, (string?)null), (turn.Current, turn.CurrentSince, turn.Previous));
    }

    /// <summary>挂着灼烧与中毒：每 2 秒换一种，换下去的那一种记下它在第几秒停止新冒。</summary>
    [Fact]
    public void 挂几种时到点换下一种_换下去的那种记下何时停止新冒()
    {
        var rotation = new StatusLookRotation(2);
        rotation.Update(["burn", "poison"], 0);
        Assert.Equal("poison", rotation.Update(["burn", "poison"], 1.9).Current);

        var turn = rotation.Update(["burn", "poison"], 2);

        Assert.Equal(new StatusLookTurn("burn", 2, "poison", 2), turn);
        Assert.Equal("poison", rotation.Update(["burn", "poison"], 4).Current);
    }

    /// <summary>冒着灼烧时新挂上流血：当场换成流血冒一轮，之后接着照原来的先后轮。</summary>
    [Fact]
    public void 新挂上的那种先插进来冒一轮()
    {
        var rotation = new StatusLookRotation(2);
        rotation.Update(["burn", "poison"], 0);
        rotation.Update(["burn", "poison"], 2);

        var turn = rotation.Update(["burn", "poison", "bleed"], 3);

        Assert.Equal(new StatusLookTurn("bleed", 3, "burn", 3), turn);
        Assert.Equal("poison", rotation.Update(["burn", "poison", "bleed"], 5).Current);
    }

    /// <summary>
    /// 一起挂上的几种，最后挂上的先冒（这里是中毒）。正在冒的那一种解除了：换成还挂着的下一种；全解除了就一种都不冒，
    /// 冒出来的那一种记作换下去。
    /// </summary>
    [Fact]
    public void 正在冒的解除了就换_全解除了不冒()
    {
        var rotation = new StatusLookRotation(2);
        rotation.Update(["burn", "poison"], 0);

        Assert.Equal("burn", rotation.Update(["burn"], 1).Current);
        var turn = rotation.Update([], 1.5);

        Assert.Equal(new StatusLookTurn(null, 1.5, "burn", 1.5), turn);
    }

    [Fact]
    public void 倒下了全收()
    {
        var rotation = new StatusLookRotation(2);
        rotation.Update(["burn", "poison"], 0);

        rotation.Clear();

        Assert.Equal(default, rotation.Update([], 1));
    }

    /// <summary>一层 4 颗、每多一层多 0.5 颗、最多 16 颗：1 层 4 颗，5 层 6 颗，99 层也只有 16 颗。</summary>
    [Theory]
    [InlineData(1, 4)]
    [InlineData(2, 4)]
    [InlineData(5, 6)]
    [InlineData(99, 16)]
    public void 层数越多冒得越密_到最多为止(int layers, int count)
    {
        Assert.Equal(count, StatusLookMath.CountOf(Look(), layers));
    }

    /// <summary>
    /// 一张 32×32、左边在脚底往左 16 的图：撒的那一块左右各宽 5、头顶往上高 10、脚底往下 2，所以 42×44，左上角在 (-21, -42)；
    /// 他在这一块里第 5 列起、第 10 行是头顶。一张 64 宽的大体型撒得宽一倍多。
    /// </summary>
    [Fact]
    public void 撒的那一块跟着他那张图多大走()
    {
        var rect = StatusLookMath.RectOf(-16, 32, 32, Settings);
        var big = StatusLookMath.RectOf(-32, 64, 48, Settings);

        Assert.Equal(new StatusLookRect(-21, -42, 42, 44, 5, 10, 32, 32), rect);
        Assert.Equal(42, rect.Feet);
        Assert.Equal(74, big.Width);
    }

    /// <summary>头顶的记号上沿在蓝条下沿往下 HeadDrop 像素：头顶是第 10 行，蓝条下沿在头顶往上 4，HeadDrop 3，于是第 9 行。</summary>
    [Fact]
    public void 头顶的记号上沿在蓝条下面()
    {
        var rect = StatusLookMath.RectOf(-16, 32, 32, Settings);

        Assert.Equal(10 - WorldUILayout.BarsGapAboveHead + 3, StatusLookMath.MarkTop(rect, Settings));
        Assert.Equal(
            -(32 + WorldUILayout.BarsGapAboveHead),
            WorldUILayout.ManaBarTopY(WorldUIAnchor.Of("x", 32, BodyTier.Medium)) + WorldUILayout.ManaBarHeight);
    }

    /// <summary>
    /// 一张 32×32 的图只画了中间 11 列、从第 0 行到底：撒的那一块左边让 5，所以画了的那一块在第 14 列起、11 宽。
    /// 图的上边在脚底往上 33（比头顶高 1），撒的那一块上边在脚底往上 42，所以画了的那一块从第 9 行起、32 高。一笔没画的照整张图。
    /// </summary>
    [Fact]
    public void 小点贴着他那张图画了的那一块撒()
    {
        var rect = StatusLookMath.RectOf(-16, 32, 32, Settings);
        var drawn = new bool[32 * 32];
        for (var y = 0; y < 32; y++)
        {
            for (var x = 9; x < 20; x++)
            {
                drawn[(y * 32) + x] = true;
            }
        }

        Assert.Equal(new StatusFigure(14, 9, 11, 32), StatusLookMath.FigureIn(rect, -33, new PixelMask(32, 32, drawn)));
        Assert.Equal(new StatusFigure(5, 9, 32, 32), StatusLookMath.FigureIn(rect, -33, new PixelMask(32, 32, new bool[32 * 32])));
    }

    [Fact]
    public void 配对了没有一处不对()
    {
        var looks = StatusLookCheck.ParticleStatuses.Select(id => (StatusLookSpec?)Look(id)).ToList();

        Assert.Empty(StatusLookCheck.Problems(looks, Look(""), Look(""), Settings, Palette));
    }

    /// <summary>
    /// 分几种颜色画的记号要正好那么多个颜色（框角是外沿加里面暗、中、亮三档）；框角只配 Frame，Frame 只配框角：配错的写清要几个、各是什么。
    /// </summary>
    [Fact]
    public void 分几种颜色的记号颜色要够_框角只配Frame()
    {
        List<StatusLookSpec?> looks =
        [
            Look("silence") with { Motion = StatusMotion.Still, Area = StatusArea.Head, Shape = StatusShape.Bubble },
            Look("marked") with { Motion = StatusMotion.Still, Shape = StatusShape.Brackets, Colors = ["flame 3", "ash 6"] },
            Look("death_mark") with { Motion = StatusMotion.Frame, Shape = StatusShape.Dot },
            Look("stun") with { Motion = StatusMotion.Orbit, Area = StatusArea.Head, Shape = StatusShape.Star, Colors = ["flame 3", "ash 6"] },
            Look("plague") with { Motion = StatusMotion.Frame, Shape = StatusShape.BigBrackets, Colors = ["flame 3", "ash 6"] },
        ];

        var problems = StatusLookCheck.Problems(looks, Look(""), Look(""), Settings, Palette);

        Assert.Contains("「silence」那一份的 Shape 选了 Bubble，Colors 要正好 3 个：边、底、叉；现在 1 个", problems);
        Assert.Contains(
            "「plague」那一份的 Shape 选了 BigBrackets，Colors 要正好 4 个：外沿、里面暗的那一档、里面中间那一档、里面亮的那一档；现在 2 个",
            problems);
        Assert.Contains("「marked」那一份的 Motion 选了 Still、Shape 选了 Brackets —— 框角（Brackets、Big Brackets）与 Frame 只能配在一起", problems);
        Assert.Contains("「death_mark」那一份的 Motion 选了 Frame、Shape 选了 Dot —— 框角（Brackets、Big Brackets）与 Frame 只能配在一起", problems);
        Assert.DoesNotContain(problems, p => p.StartsWith("「stun」", StringComparison.Ordinal));
    }

    /// <summary>画好的那几个记号：用到的颜色正好是那个形状要的那么多；一行存成一个整数，每格两位，读回来与原样一致。</summary>
    [Fact]
    public void 画好的记号颜色数对得上_存成整数读得回来()
    {
        Assert.Equal(2, StatusGlyphs.StarBack.ColorsUsed);
        Assert.Equal(StatusGlyphs.ColorsOf(StatusShape.Star)!.Count, StatusGlyphs.Star.ColorsUsed);
        Assert.Equal(StatusGlyphs.ColorsOf(StatusShape.Bolt)!.Count, StatusGlyphs.Bolt.ColorsUsed);
        Assert.Equal(StatusGlyphs.ColorsOf(StatusShape.Bubble)!.Count, StatusGlyphs.Bubble.ColorsUsed);
        Assert.Equal(StatusGlyphs.ColorsOf(StatusShape.BrokenShield)!.Count, StatusGlyphs.BrokenShield.ColorsUsed);
        Assert.All(
            new[] { StatusGlyphs.FlameTiny, StatusGlyphs.FlameMidA, StatusGlyphs.FlameMidB, StatusGlyphs.FlameBigA, StatusGlyphs.FlameBigB },
            flame => Assert.Equal(StatusGlyphs.ColorsOf(StatusShape.Flame)!.Count, flame.ColorsUsed));
        Assert.All(
            new[] { StatusGlyphs.BlobSmall, StatusGlyphs.BlobMid, StatusGlyphs.BlobBig },
            blob => Assert.Equal(StatusGlyphs.ColorsOf(StatusShape.Blob)!.Count, blob.ColorsUsed));
        Assert.All(
            new[] { StatusGlyphs.DropSmall, StatusGlyphs.DropBig },
            drop => Assert.Equal(StatusGlyphs.ColorsOf(StatusShape.Drop)!.Count, drop.ColorsUsed));
        Assert.Equal(StatusGlyphs.All.Count, StatusGlyphs.All.Select(g => g.Name).Distinct().Count());

        // 毒泡小、中、大三颗照作者的模板：外沿是像素圆（四个角缺一格或斜一格），外沿那一圈正好是外沿色，别处没有外沿色。
        Assert.Equal(new[] { ".aa.", "a..a", "a..a", ".aa." }, Outline(StatusGlyphs.BlobSmall));
        Assert.Equal(new[] { "..aa..", ".a..a.", "a....a", "a....a", ".a..a.", "..aa.." }, Outline(StatusGlyphs.BlobMid));
        Assert.Equal(
            new[] { "..aaaa..", ".a....a.", "a......a", "a......a", "a......a", "a......a", ".a....a.", "..aaaa.." },
            Outline(StatusGlyphs.BlobBig));
        Assert.All(
            new[] { StatusGlyphs.BlobSmall, StatusGlyphs.BlobMid, StatusGlyphs.BlobBig },
            blob => Assert.Equal(Outline(blob), blob.Rows.Select(row => string.Concat(row.Select(ch => ch == 'a' ? 'a' : '.')))));

        // 摆在第 0 列的旁边：左边那颗最右一列落在 -1，右边那颗最左一列落在 1，都挨着、不盖上。
        Assert.All(
            StatusGlyphs.All.Select(g => g.Glyph),
            glyph =>
            {
                Assert.Equal(-1, -glyph.BesideOffset(left: true) - glyph.AnchorX + glyph.Width - 1);
                Assert.Equal(1, glyph.BesideOffset(left: false) - glyph.AnchorX);
            });

        foreach (var (_, glyph) in StatusGlyphs.All)
        {
            var encoded = glyph.Encoded();
            for (var y = 0; y < glyph.Height; y++)
            {
                var decoded = string.Concat(Enumerable.Range(0, glyph.Width)
                    .Select(x => StatusGlyph.Codes[(encoded[y] >> (StatusGlyph.BitsPerCell * x)) & 7]));
                Assert.Equal(glyph.Rows[y], decoded);
            }
        }
    }

    /// <summary>火苗只配 Lick、毒泡只配 Bubble Up、血珠只配 Drip，反过来也一样；三样都要三个颜色；一簇火苗带两点火星，最多 10 簇。</summary>
    [Fact]
    public void 火苗毒泡血珠各配各的动法_颜色三个_火苗最多十簇()
    {
        List<StatusLookSpec?> looks =
        [
            Look("burn") with { Motion = StatusMotion.Lick, Shape = StatusShape.Dot },
            Look("poison") with { Motion = StatusMotion.Rise, Shape = StatusShape.Blob, Colors = ["flame 3", "ash 6", "flame 3"] },
            Look("bleed") with { Motion = StatusMotion.Drip, Shape = StatusShape.Drop, Colors = ["flame 3", "ash 6"] },
            Look("chill") with
            {
                Motion = StatusMotion.Lick, Shape = StatusShape.Flame, Colors = ["flame 3", "ash 6", "flame 3"], CountMax = 11,
            },
            Look("frenzy") with
            {
                Motion = StatusMotion.BubbleUp, Shape = StatusShape.Blob, Colors = ["flame 3", "ash 6", "flame 3", "ash 6", "flame 3"], CountMax = 6,
            },
        ];

        var problems = StatusLookCheck.Problems(looks, Look(""), Look(""), Settings, Palette);

        Assert.Contains("「burn」那一份的 Motion 选了 Lick、Shape 选了 Dot —— 火苗（Flame）与 Lick 只能配在一起", problems);
        Assert.Contains("「poison」那一份的 Motion 选了 Rise、Shape 选了 Blob —— 毒泡（Blob）与 BubbleUp 只能配在一起", problems);
        Assert.Contains("「bleed」那一份的 Shape 选了 Drop，Colors 要正好 3 个：外沿、身子、亮的那一点；现在 2 个", problems);
        Assert.Contains("「chill」那一份的 Count Max 是 11：一簇火苗带两点火星，最多 10 簇", problems);
        Assert.DoesNotContain(problems, p => p.StartsWith("「frenzy」", StringComparison.Ordinal));
    }

    /// <summary>火苗、毒泡、血珠从生效那一下重的那两档起换大一号：1–10 层不换，11 层起换。</summary>
    [Theory]
    [InlineData(1, false)]
    [InlineData(10, false)]
    [InlineData(11, true)]
    [InlineData(16, true)]
    [InlineData(999, true)]
    public void 十一层起大一号(int layers, bool big)
    {
        Assert.Equal(big, StatusLookMath.BigAt(layers));
        Assert.Throws<ArgumentOutOfRangeException>(() => StatusLookMath.BigAt(0));
    }

    /// <summary>
    /// 一张 32×32 的图：第 0 行画了第 12–15 列，第 1 行空着，第 2 行画了第 9 与第 20 列（中间空着也照最左、最右算）。
    /// 撒的那一块左边让 5，图的上边在脚底往上 33、那一块上边在往上 42，所以图的第 0 行是那一块第 9 行。太高的那一块当场抛。
    /// </summary>
    [Fact]
    public void 轮廓照撒的那一块的行与列_每一行画到哪()
    {
        var rect = StatusLookMath.RectOf(-16, 32, 32, Settings);
        var drawn = new bool[32 * 32];
        foreach (var x in new[] { 12, 13, 14, 15 })
        {
            drawn[x] = true;
        }

        drawn[(2 * 32) + 9] = true;
        drawn[(2 * 32) + 20] = true;

        var rows = StatusLookMath.OutlineIn(rect, -33, new PixelMask(32, 32, drawn));

        Assert.Equal(rect.Height, rows.Count);
        Assert.Equal((17, 20), rows[9]);
        Assert.Null(rows[10]);
        Assert.Equal((14, 25), rows[11]);
        Assert.Null(rows[8]);
        Assert.Throws<ArgumentException>(() => StatusLookMath.OutlineIn(
            StatusLookMath.RectOf(-16, 32, StatusLookMath.MaxRows, Settings), -33, new PixelMask(32, 32, drawn)));
    }

    [Fact]
    public void 记号的格子写错了当场抛()
    {
        Assert.Throws<ArgumentException>(() => new StatusGlyph(0, 0, ["ab", "a"]));
        Assert.Throws<ArgumentException>(() => new StatusGlyph(0, 0, ["ax"]));
        Assert.Throws<ArgumentException>(() => new StatusGlyph(0, 0, [new string('a', 16)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StatusGlyph(3, 0, ["abc"]));
    }

    /// <summary>少了几种、重复了一种、配了不冒粒子的、颜色不在色板里、几格没选或填错、共用那几格填错：一次全报。</summary>
    [Fact]
    public void 配错的一次全报()
    {
        List<StatusLookSpec?> looks =
        [
            null,
            Look("burn"),
            Look("burn"),
            Look("block"),
            Look("poison") with { Motion = StatusMotion.NotSet, Colors = ["flame 3", "gold 9"], CountMax = 40, Size = 0 },
        ];

        var problems = StatusLookCheck.Problems(looks, null, Look(""), Settings with { RotateSeconds = 0 }, Palette);

        Assert.Contains("Looks 第 0 项（从 0 数）是空的", problems);
        Assert.Contains("Looks 第 1 项与第 2 项都配给了「burn」 —— 复制出来的那一份多半没改 Status Id", problems);
        Assert.Contains(problems, p => p.StartsWith("Looks 第 3 项配的「block」不冒粒子", StringComparison.Ordinal));
        Assert.Contains("「poison」那一份的 Motion（怎么动）没选", problems);
        Assert.Contains("「poison」那一份的 Colors 里「gold 9」不在色板里 —— 写色板里那一项的名字，例如 flame 3", problems);
        Assert.Contains("「poison」那一份的 Count Max 要在 1 到 32 之间，现在是 40", problems);
        Assert.Contains("「poison」那一份的 Size 要在 1 到 3 之间，现在是 0", problems);
        Assert.Contains("「bleed」没有样子 —— 在 Looks 里给它配一份", problems);
        Assert.Contains("Hp Regen 没配 —— 回 HP 那一阵的样子", problems);
        Assert.Contains("Rotate Seconds（隔几秒换下一种）要为正", problems);
    }

    // 一个记号只留外沿那一圈（画的格子挨着没画的格子或出了边），其余当没画：看外沿画得圆不圆。
    private static string[] Outline(StatusGlyph glyph) =>
    [
        .. Enumerable.Range(0, glyph.Height).Select(y => string.Concat(Enumerable.Range(0, glyph.Width).Select(x =>
        {
            bool Drawn(int cx, int cy) => cx >= 0 && cy >= 0 && cx < glyph.Width && cy < glyph.Height && glyph.Rows[cy][cx] != '.';
            var edge = Drawn(x, y) && (!Drawn(x - 1, y) || !Drawn(x + 1, y) || !Drawn(x, y - 1) || !Drawn(x, y + 1));
            return edge ? 'a' : '.';
        }))),
    ];

    private static StatusLookSpec Look(string id = "burn") => new(
        id,
        StatusMotion.Rise,
        StatusArea.Body,
        StatusShape.Dot,
        EffectLayer.Behind,
        ["flame 3"],
        CountAtOneLayer: 4,
        CountPerLayer: 0.5,
        CountMax: 16,
        LifetimeSeconds: 0.9,
        Speed: 14,
        Size: 1);
}
