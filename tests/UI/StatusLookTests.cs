using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 状态在身上的样子：同时挂几种时一次只冒一种、到点换下一种、新挂上的先插进来；几层冒几颗；撒的那一块跟着他那张图走；
/// 样子那几份配错的一次全报。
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

    [Fact]
    public void 配对了没有一处不对()
    {
        var looks = StatusLookCheck.ParticleStatuses.Select(id => (StatusLookSpec?)Look(id)).ToList();

        Assert.Empty(StatusLookCheck.Problems(looks, Look(""), Look(""), Settings, Palette));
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
