using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 羊皮纸：认得出每条边上平的那一段与几处装饰，认不出就说清是哪一处；每条边排出来不重不漏、装饰整处放下、
/// 碰不到角，同一块板每次一样；范围没填或填反就报。
/// </summary>
/// <remarks>
/// 认图那几条用一张 12×11、角为 3 的小图（下面 <see cref="Sample"/>）：上边夹在两个角之间那一截有一处两段的深浅条，
/// 左边有一处两格的缺口，右边与下边是平的。作者那一张由载入核对（代码仓 <c>src/UI/UIArtGuard.cs</c>）认，认不出启动就报。
/// </remarks>
public class ParchmentTests
{
    private const int Corner = 3;

    private static readonly ParchmentRanges Ranges = new(new(2, 4), new(1, 5), new(6, 20));

    /// <summary>上边一处深浅条（第 5、6 列一样，第 7 列另一种）、左边一处缺口（第 4、5 行，透明处存的颜色不一样）。</summary>
    private static readonly string[] Sample =
    [
        "oooooooooooo",
        "olllldddlllo",
        "olcccccdcclo",
        "olcccccccclo",
        ".occcccccclo",
        ",occcccccclo",
        "olcccccccclo",
        "olcccccccclo",
        "olcccccccclo",
        "ollllllllllo",
        "oooooooooooo",
    ];

    [Fact]
    public void 认得出每条边平的那一段与几处装饰()
    {
        var reading = ParchmentArt.Read(Image(Sample), Corner);

        Assert.Empty(reading.Problems);
        var model = reading.Model!;
        var top = model.Of(ParchmentSide.Top);
        Assert.Equal(3, top.Flat);
        var strip = Assert.Single(top.Features);
        Assert.Equal(
            new[] { new ParchmentRun(5, 2, ParchmentRunKind.Strip), new ParchmentRun(7, 1, ParchmentRunKind.Strip) },
            strip.Runs);

        var left = model.Of(ParchmentSide.Left);
        var notch = Assert.Single(left.Features);
        Assert.Equal(new[] { new ParchmentRun(4, 2, ParchmentRunKind.Notch) }, notch.Runs);

        Assert.Empty(model.Of(ParchmentSide.Right).Features);
        Assert.Empty(model.Of(ParchmentSide.Bottom).Features);
    }

    [Fact]
    public void 中间那一块不是一色就报()
    {
        var rows = (string[])Sample.Clone();
        rows[5] = ",occcdcccclo";

        var reading = ParchmentArt.Read(Image(rows), Corner);

        Assert.Null(reading.Model);
        Assert.Contains(reading.Problems, p => p.Contains("中间那一块不是一色", StringComparison.Ordinal));
    }

    [Fact]
    public void 平的那一段跟别的一样多就报是哪条边()
    {
        var rows = (string[])Sample.Clone();
        rows[6] = "odcccccccclo";

        var reading = ParchmentArt.Read(Image(rows), Corner);

        Assert.Null(reading.Model);
        var problem = Assert.Single(reading.Problems);
        Assert.StartsWith("左边认不出平的那一段", problem, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0, "Corner（四个角多大）没填")]
    [InlineData(6, "放不下两个 6×6 的角")]
    public void 角没填或图太小就报(int corner, string expected)
    {
        var reading = ParchmentArt.Read(Image(Sample), corner);

        Assert.Null(reading.Model);
        Assert.Contains(reading.Problems, p => p.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void 每条边从头铺到尾_不重不漏()
    {
        foreach (var length in new[] { 1, 10, 57, 400 })
        {
            for (var seed = 0; seed < 200; seed++)
            {
                var placed = ParchmentLayout.Lay(Edge(), length, Ranges, seed);

                var position = 0;
                foreach (var piece in placed)
                {
                    Assert.Equal(position, piece.Start);
                    Assert.True(piece.Length >= 1, $"长 {length}、种子 {seed}：有一截长 {piece.Length}");
                    position += piece.Length;
                }

                Assert.Equal(length, position);
            }
        }
    }

    [Fact]
    public void 装饰整处放下_每一段在范围里_碰不到角()
    {
        var edge = Edge();
        for (var seed = 0; seed < 200; seed++)
        {
            var placed = ParchmentLayout.Lay(edge, 400, Ranges, seed);

            Assert.True(placed.Count > 1, $"种子 {seed}：400 长的一条边一处装饰都没放");
            Assert.Equal(edge.Flat, placed[0].Source);
            Assert.InRange(placed[0].Length, Ranges.Gap.Min, Ranges.Gap.Max);
            Assert.Equal(edge.Flat, placed[^1].Source);
            Assert.True(placed[^1].Length >= Ranges.Gap.Min, $"种子 {seed}：最后那一截平的只有 {placed[^1].Length}");

            var i = 1;
            while (i < placed.Count - 1)
            {
                var feature = edge.Features.Single(f => f.Runs[0].Source == placed[i].Source);
                foreach (var run in feature.Runs)
                {
                    Assert.Equal(run.Source, placed[i].Source);
                    var range = Ranges.Of(run.Kind);
                    Assert.InRange(placed[i].Length, range.Min, range.Max);
                    i++;
                }

                Assert.Equal(edge.Flat, placed[i].Source);
                if (i < placed.Count - 1)
                {
                    Assert.InRange(placed[i].Length, Ranges.Gap.Min, Ranges.Gap.Max);
                }

                i++;
            }
        }
    }

    [Fact]
    public void 同一块板每次一样_换一块板不一样()
    {
        var edge = Edge();
        var seed = ParchmentLayout.SeedOf("game_menu/bag", ParchmentSide.Top);

        Assert.Equal(ParchmentLayout.Lay(edge, 400, Ranges, seed), ParchmentLayout.Lay(edge, 400, Ranges, seed));

        var boards = new[]
        {
            "game_menu/bag", "game_menu/order", "game_menu/debt", "/root/Base/UIRoot/CargoBox/Frame/Inset",
            "/root/Base/UIRoot/Sell/Frame/Inset",
        };
        var layouts = boards
            .Select(b => ParchmentLayout.Lay(edge, 400, Ranges, ParchmentLayout.SeedOf(b, ParchmentSide.Top)))
            .Select(l => string.Join(" ", l))
            .Distinct()
            .Count();
        Assert.True(layouts > 1, "五块不同的板排出来一模一样");
    }

    /// <summary>
    /// 种子不能每次启动换一个值：<see cref="string.GetHashCode()"/> 就是那样，换成它这一条就红。
    /// 下面这个数是照 <see cref="ParchmentLayout.SeedOf"/> 的算法算出来的。
    /// </summary>
    [Fact]
    public void 种子跟着板的名字走_不随启动变()
    {
        Assert.Equal(339410722, ParchmentLayout.SeedOf("game_menu/bag", ParchmentSide.Top));
        Assert.NotEqual(
            ParchmentLayout.SeedOf("game_menu/bag", ParchmentSide.Top),
            ParchmentLayout.SeedOf("game_menu/bag", ParchmentSide.Bottom));
    }

    [Fact]
    public void 边上没有装饰就整条是平的()
    {
        var plain = new ParchmentEdge(ParchmentSide.Right, 3, []);

        var piece = Assert.Single(ParchmentLayout.Lay(plain, 50, Ranges, 7));

        Assert.Equal(new ParchmentPlaced(3, 0, 50), piece);
    }

    [Fact]
    public void 范围没填或填反就报是哪一项()
    {
        var ranges = new ParchmentRanges(new(0, 0), new(5, 3), new(6, 20));

        var problems = ranges.Problems();

        Assert.Equal(2, problems.Count);
        Assert.StartsWith("缺口每一段没填", problems[0], StringComparison.Ordinal);
        Assert.StartsWith("深浅条每一段填反了", problems[1], StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => ParchmentLayout.Lay(Edge(), 100, ranges, 1));
        Assert.Empty(Ranges.Problems());
    }

    /// <summary>两种装饰的一条边：一处两段的深浅条、一处一段的缺口。</summary>
    private static ParchmentEdge Edge() => new(
        ParchmentSide.Top,
        3,
        [
            new([new(5, 2, ParchmentRunKind.Strip), new(7, 1, ParchmentRunKind.Strip)]),
            new([new(4, 2, ParchmentRunKind.Notch)]),
        ]);

    private static ParchmentImage Image(string[] rows) =>
        new(rows[0].Length, rows.Length, [.. rows.SelectMany(row => row.Select(Colour))]);

    /// <summary>几种颜色；透明的两种存的颜色不一样，认图时要当成同一色。</summary>
    private static uint Colour(char key) => key switch
    {
        'o' => 0x3D1714FFu,
        'l' => 0xDCC68FFFu,
        'd' => 0x8F7A50FFu,
        'c' => 0xF0E0B0FFu,
        '.' => 0x12345600u,
        ',' => 0xABCDEF00u,
        _ => throw new ArgumentOutOfRangeException(nameof(key), key, "图里只用 o l d c . , 这几种"),
    };
}
