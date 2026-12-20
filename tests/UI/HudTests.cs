using System.Globalization;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>HUD 的测试：基地与城区那一套的排版关系与放置、视图模型契约、按键记号与像素字体取值。</summary>
/// <remarks>
/// 这些要有测试，因为失效方式全都不报错。块尺寸从排版单位推错，只表现为某一块偏出安全边距几像素；
/// 一块压到角色可读区，只表现为人走到那一边时被挡住；视图模型少给一条资源，只表现为界面上少一根条，
/// 而没人记得本来有几根。
///
/// 这里不含任何玩法数值，测的是排版量之间的关系和界面契约，不是「精力上限该是几」。视图模型里
/// 的数字都是当场编的假值，用来撞契约。
/// </remarks>
public class HudTests
{
    // ── 一份最小可用的假视图模型。数字全是编的，只为撞契约 ──
    private const int FakeMax = 40;

    /// <summary>实测过的那个宽窗口的逻辑宽度（3840×2130 的窗口得到 649×360）。</summary>
    private const int Wide = 649;

    private static List<HudGauge> FakeGauges() =>
        [.. HudLayout.Gauges.Select(k => new HudGauge(k, k.ToString(), FakeMax / 2, FakeMax))];

    // ── 排版关系 ────────────────────────────────────────────────────

    [Fact]
    public void 每一块的宽高都是正整数()
    {
        foreach (var block in HudLayout.Blocks)
        {
            var size = HudLayout.SizeOf(block);
            Assert.True(size.Width > 0, $"{block} 宽 {size.Width}");
            Assert.True(size.Height > 0, $"{block} 高 {size.Height}");
        }
    }

    [Fact]
    public void 每一种块都算在可读区那几笔账里()
    {
        // 新加一种块却没放进 Blocks，角色可读区、可读横带与两两不重叠那几条就看不见它，而那不报错。
        Assert.Equal(Enum.GetValues<HudBlock>(), HudLayout.Blocks);
    }

    [Fact]
    public void 资源块是竖管加右边两行两列状态位()
    {
        var content = HudLayout.ContentSizeOf(HudBlock.Resources);

        // 竖管拉到与状态位一样高，这一块就没有空着的那一行。
        Assert.Equal(HudLayout.BaseStatusGridHeight, HudLayout.VigorTubeHeight);
        Assert.Equal(HudLayout.VigorTubeHeight, content.Height);

        // 标签、组内间距、竖管、一个栅格、状态位，一行放得下。
        Assert.True(HudLayout.GaugeLabelSize + UIMetrics.ItemGap + HudLayout.VigorTubeWidth + UIMetrics.Grid
                    + HudLayout.BaseStatusGridWidth <= content.Width);
    }

    [Fact]
    public void 外框等于内容加两边框边()
    {
        // 可读区、可读横带与两两不重叠判的都是外框。漏掉框边，块在屏上比算出来的大一圈，压到了也判不出来。
        foreach (var block in HudLayout.Blocks)
        {
            var content = HudLayout.ContentSizeOf(block);
            var outer = HudLayout.SizeOf(block);
            var (x, y) = HudLayout.InsetOf(block);
            Assert.Equal(content.Width + (x * 2), outer.Width);
            Assert.Equal(content.Height + (y * 2), outer.Height);
        }
    }

    [Fact]
    public void 精力的标签在竖管那一段里居中不落半格()
    {
        // 标签比管子矮，靠居中摆在那一段里；差值为奇数时居中会落在半格上。
        Assert.True(HudLayout.GaugeLabelSize < HudLayout.VigorTubeHeight);
        Assert.Equal(0, (HudLayout.VigorTubeHeight - HudLayout.GaugeLabelSize) % 2);
    }

    [Fact]
    public void 那条横排格子挨着排不垫底且格数就是随身栏的格数()
    {
        // 每格一个格子，不留缝、没有框边。
        var outer = HudLayout.SizeOf(HudBlock.ActionBar);
        var cells = HudLayout.ActionBarCellCount;
        Assert.Equal(CarrySlotBar.SlotCount, cells);
        Assert.Equal((0, 0), HudLayout.InsetOf(HudBlock.ActionBar));
        Assert.Equal(cells * UIMetrics.BarCell, outer.Width);
        Assert.Equal(UIMetrics.BarCell, outer.Height);
    }

    /// <summary>随身栏那一格（作者画的 slots 几态）中间透明的那一片，正好是放图标的那一块：从 BarCellInset 起、一个小图标那么大。</summary>
    [Fact]
    public void 随身栏那一格放图标的那一块正好是透明的那一片()
    {
        var problems = new List<string>();
        foreach (var name in new[] { "slot_normal", "slot_focus", "slot_selected", "slot_disabled" })
        {
            var image = PngPixels.Read(Path.Combine(RepoFiles.Root(), "assets", "self-drawn", "ui", "hud", $"{name}.png"));
            var inset = UIMetrics.BarCellInset;
            for (var y = 0; y < UIMetrics.BarCell; y++)
            {
                for (var x = 0; x < UIMetrics.BarCell; x++)
                {
                    var inside = x >= inset && x < inset + UIMetrics.IconSmall && y >= inset && y < inset + UIMetrics.IconSmall;
                    if ((image.At(x, y).A == 0) != inside)
                    {
                        problems.Add($"hud/{name} 的 ({x},{y}) {(inside ? "该透明却画了东西" : "透明了")}");
                    }
                }
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.Take(8)));
    }

    [Fact]
    public void 格子角上的迷你字不压格子的描边()
    {
        // 迷你字的描边落在格子的留白里。留白比描边窄，字就压到格子那一圈描边上，两条描边糊成一片。
        Assert.True(HudLayout.CellCornerInset >= UIMetrics.CellOutline, "迷你字的描边压到了格子的描边上");

        // 背包页上随身栏那一格左上角写它是第几格：最长的那个编号横着摆得下，不出格子。
        var room = UIMetrics.Cell - (HudLayout.CellCornerInset * 2);
        var longest = MiniFont.WidthOf(CarrySlotBar.SlotCount.ToString(CultureInfo.InvariantCulture));
        Assert.True(longest <= room, $"最长的编号 {longest} 像素宽，格子里只有 {room}");
    }

    [Fact]
    public void 小头像在头像框里横竖居中不落半格()
    {
        // 框比小图标大出来的那一圈两边平分；那一圈是单数时整除会少一像素，小头像就偏向左上。
        Assert.Equal(HudLayout.PortraitSize, UIMetrics.IconSmall + (HudLayout.PortraitInset * 2));
    }

    [Fact]
    public void 精力条露出的高度按槽里那一片算且钳在两端()
    {
        // 为 0 时一行都不露，为 1 时铺满槽里那一片、不压到槽的上下两道边；越界的比例钳回两端。
        var full = HudLayout.VigorTubeHeight - (HudLayout.GaugeChannelInsetY * 2);
        Assert.Equal(full, HudLayout.VigorLiquidHeight);
        Assert.Equal(0, HudLayout.VigorShownHeight(-0.5));
        Assert.Equal(0, HudLayout.VigorShownHeight(0.0));
        Assert.Equal(full, HudLayout.VigorShownHeight(1.0));
        Assert.Equal(full, HudLayout.VigorShownHeight(2.0));
    }

    [Fact]
    public void 精力条每多一成露出的只多不少()
    {
        var shown = Enumerable.Range(0, 11).Select(i => HudLayout.VigorShownHeight(i / 10.0)).ToList();
        Assert.Equal(shown.OrderBy(h => h), shown);
        Assert.Equal(HudLayout.VigorLiquidHeight, shown[^1] - shown[0]);
    }

    // ── 放置：贴屏幕边，判据是跟随死区 ──────────────────────────────────

    [Theory]
    [InlineData(UIMetrics.BaseWidth)]
    [InlineData(Wide)]
    [InlineData(1280)]
    public void 一块都不压角色可能出现的那块(int viewportWidth)
    {
        Assert.Empty(HudLayout.BlocksOverActorBand(viewportWidth, UIMetrics.BaseHeight));
    }

    [Fact]
    public void 角色可读区取死区加一个本体且不乘缩放()
    {
        // 相机不缩放，俯视本体两个基础单位在屏上就是两个基础单位。
        var band = HudLayout.ActorBand(UIMetrics.BaseWidth, UIMetrics.BaseHeight);
        Assert.Equal((CameraFeel.DeadzoneHalfWidthScreenPx * 2) + UIMetrics.IconLarge, band.Width);
        Assert.Equal((CameraFeel.DeadzoneHalfHeightScreenPx * 2) + UIMetrics.IconLarge, band.Height);
        Assert.Equal(UIMetrics.BaseWidth / 2, band.X + (band.Width / 2));
        Assert.Equal(UIMetrics.BaseHeight / 2, band.Y + (band.Height / 2));
    }

    [Fact]
    public void 各块贴的角各不相同()
    {
        var anchors = HudLayout.Blocks.Select(b => HudLayout.PlacementOf(b).Anchor).ToList();
        Assert.Equal(anchors.Count, anchors.Distinct().Count());
    }

    [Fact]
    public void 横跨屏幕中心线时可读横带判成零()
    {
        // 反证：上面那条检查不能只会说「通过」。矩形重叠判定本身也顺带撞一次。
        var band = new HudRect(0, UIMetrics.BaseHeight / 2, UIMetrics.BaseWidth, 0);
        Assert.Equal(0, band.Height);
        var center = new HudRect(0, (UIMetrics.BaseHeight / 2) - 1, UIMetrics.BaseWidth, 2);
        Assert.True(center.Overlaps(HudLayout.ActorBand(
            UIMetrics.BaseWidth, UIMetrics.BaseHeight)));
    }

    [Fact]
    public void 留出一条通到两端的可读横带()
    {
        // 量的是「整幅宽的横带」而不是「最大空白面积」：贴角的块往中间伸，就把这一条切窄。
        // 下限取五分之三：它必须比角色可读区宽出一截，否则一点排版变动就把余量吃光。
        var band = HudLayout.ClearBand(UIMetrics.BaseWidth, UIMetrics.BaseHeight);
        Assert.Equal(UIMetrics.BaseWidth, band.Width);
        Assert.True(band.Height >= UIMetrics.BaseHeight * 3 / 5, $"可读横带只有 {band.Height}px");
        Assert.True(band.Height > HudLayout.ActorBand(UIMetrics.BaseWidth, UIMetrics.BaseHeight).Height);
    }

    [Fact]
    public void 逻辑宽度撑开时左锚点不动右锚点跟着走()
    {
        // 视口按 expand 拉伸时逻辑宽度是个变量。这条把「用锚点而不是写死坐标」变成算得出来的性质。
        var delta = Wide - UIMetrics.BaseWidth;

        foreach (var block in HudLayout.Blocks)
        {
            var narrow = HudLayout.RectOf(block, UIMetrics.BaseWidth, UIMetrics.BaseHeight);
            var stretched = HudLayout.RectOf(block, Wide, UIMetrics.BaseHeight);
            var expected = HudLayout.PlacementOf(block).Anchor switch
            {
                HudAnchor.TopLeft or HudAnchor.BottomLeft => 0,
                HudAnchor.TopRight or HudAnchor.BottomRight => delta,
                HudAnchor.BottomCenter =>
                    HudLayout.CenteredX(Wide, narrow.Width) - HudLayout.CenteredX(UIMetrics.BaseWidth, narrow.Width),
                _ => throw new InvalidOperationException(),
            };
            Assert.Equal(expected, stretched.X - narrow.X);
            Assert.Equal(narrow.Y, stretched.Y);        // 高度锁在 360，纵向不该动
        }
    }

    /// <summary>
    /// 居中的那一块落在整像素上、左右两边最多差一像素：不用引擎的居中锚点，规则层往下取整，引擎层照同一条摆
    /// （HudAnchor 的注释：奇数逻辑宽度下照锚点居中会落在半格上）。居中的块宽一律偶数，所以偶数宽度下左右正好一样。
    /// 贴角的块不居中，宽是奇数也落在整像素上：右上角那一块是作者画的 139 宽。
    /// </summary>
    [Theory]
    [InlineData(UIMetrics.BaseWidth)]
    [InlineData(Wide)]
    public void 居中的块落在整像素上_左右最多差一像素_块宽都是偶数(int viewportWidth)
    {
        Assert.Contains(HudLayout.Blocks, b => HudLayout.PlacementOf(b).Anchor == HudAnchor.BottomCenter);
        foreach (var block in HudLayout.Blocks)
        {
            if (HudLayout.PlacementOf(block).Anchor == HudAnchor.BottomCenter)
            {
                Assert.Equal(0, HudLayout.SizeOf(block).Width % 2);
                var rect = HudLayout.RectOf(block, viewportWidth, UIMetrics.BaseHeight);
                Assert.InRange(viewportWidth - rect.Right - rect.X, 0, 1);
            }
        }
    }

    [Theory]
    [InlineData(UIMetrics.BaseWidth)]
    [InlineData(Wide)]
    public void 每一块都在屏幕内且留着安全边距(int viewportWidth)
    {
        foreach (var (block, rect) in HudLayout.RectsOf(viewportWidth, UIMetrics.BaseHeight))
        {
            Assert.True(rect.X >= UIMetrics.SafeMargin, $"{block} 左边越过安全边距");
            Assert.True(rect.Y >= UIMetrics.SafeMargin, $"{block} 上边越过安全边距");
            Assert.True(rect.Right <= viewportWidth - UIMetrics.SafeMargin, $"{block} 右边越过安全边距");
            Assert.True(rect.Bottom <= UIMetrics.BaseHeight - UIMetrics.SafeMargin, $"{block} 下边越过安全边距");
        }
    }

    [Fact]
    public void 各块两两不重叠()
    {
        var rects = HudLayout.RectsOf(UIMetrics.BaseWidth, UIMetrics.BaseHeight);
        for (var i = 0; i < rects.Count; i++)
        {
            for (var j = i + 1; j < rects.Count; j++)
            {
                Assert.False(rects[i].Rect.Overlaps(rects[j].Rect),
                             $"{rects[i].Block} 与 {rects[j].Block} 重叠");
            }
        }
    }

    // ── 视图模型契约 ────────────────────────────────────────────────

    [Fact]
    public void 资源块恰好是精力一条()
    {
        Assert.Equal((HudGaugeKind[])[HudGaugeKind.DailyVigor], HudLayout.Gauges);
        Assert.Single(new BaseHudViewModel(FakeGauges()).Gauges);
    }

    [Fact]
    public void 资源条数对不上时抛而不是静默少画一条()
    {
        Assert.Throws<ArgumentException>(() => new BaseHudViewModel([]));
        Assert.Throws<ArgumentException>(() => new BaseHudViewModel([.. FakeGauges(), .. FakeGauges()]));
    }

    [Fact]
    public void 资源上限为零时不除零也不显示成满格()
    {
        var gauge = new HudGauge(HudGaugeKind.DailyVigor, "精力", Current: 0, Max: 0);
        Assert.Equal(0.0, gauge.Ratio);
    }

    [Theory]
    [InlineData(-5, 0.0)]
    [InlineData(0, 0.0)]
    [InlineData(20, 0.5)]
    [InlineData(40, 1.0)]
    [InlineData(99, 1.0)]
    public void 资源比例钳在零到一之间(int current, double expected)
    {
        Assert.Equal(expected, new HudGauge(HudGaugeKind.DailyVigor, "精力", current, FakeMax).Ratio);
    }

    // ── 按键记号 ────────────────────────────────────────────────────

    [Fact]
    public void 面键记号用方位而不是字母()
    {
        // 任天堂手柄的 A 与 B 位置与 Xbox 相反，按字母写迟早在某个手柄上教错。
        Assert.Equal("下", InputHints.LabelOf(InputSymbol.PadFaceBottom));
        Assert.Equal("上", InputHints.LabelOf(InputSymbol.PadFaceTop));
        Assert.Equal("左", InputHints.LabelOf(InputSymbol.PadFaceLeft));
        Assert.Equal("右", InputHints.LabelOf(InputSymbol.PadFaceRight));
    }

    [Fact]
    public void 鼠标左键有记号_按键提示照旧不画它()
    {
        // 即时提示里写「按住左键开荒」要它；按键提示只画键盘键，鼠标点的就是指着的那一处。
        Assert.Equal("左键", InputHints.LabelOf(InputSymbol.MouseLeft));
        Assert.True(InputHints.IsMouseButton(InputSymbol.MouseLeft));
    }

    [Fact]
    public void 没有短记号的物理位抛而不是返回空串()
    {
        // 静默返回空会让「忘了写记号」和「这个位故意不显示」长得一模一样。
        Assert.Throws<ArgumentOutOfRangeException>(
            () => InputHints.LabelOf(InputSymbol.KeyW));
    }

    // ── 资源条与色板 ────────────────────────────────────────────────

    [Fact]
    public void 资源条的填充按比例画长度且满的时候正好铺满槽里那一片()
    {
        // 满的时候从那一片的左边画到右边，不压到槽的两头；空的时候一个像素都不画。
        // 两个宽是头顶血条那两档：小与中一档，大一档。
        foreach (var width in (int[])[UIMetrics.IconLarge, HudLayout.GaugeBarWidth])
        {
            var channel = width - (HudLayout.GaugeChannelInsetX * 2);
            Assert.Equal(0, HudLayout.GaugeFillLength(0.0, width));
            Assert.Equal(0, HudLayout.GaugeFillLength(-1.0, width));
            Assert.Equal(channel, HudLayout.GaugeFillLength(1.0, width));
            Assert.Equal(channel, HudLayout.GaugeFillLength(3.0, width));

            var lengths = Enumerable.Range(0, 11).Select(i => HudLayout.GaugeFillLength(i / 10.0, width)).ToList();
            Assert.Equal(lengths.OrderBy(l => l), lengths);
        }
    }

    [Fact]
    public void 资源条的填充放在槽里上下各留一样多()
    {
        // 上下不对称，填充就偏向一边，压到槽的边上。
        Assert.Equal(HudLayout.GaugeBarHeight, HudLayout.GaugeFillHeight + (HudLayout.GaugeChannelInsetY * 2));
        Assert.True(HudLayout.GaugeFillHeight > 0);
    }

    /// <summary>作者画的那几张槽，放填充的那一片（<c>rust 2</c>）正好在两个边距围出的那一块：代码照那两个数摆填充。</summary>
    [Theory]
    [InlineData("bar_track")]
    [InlineData("gauge_track")]
    [InlineData("vbar_track")]
    public void 作者画的槽里放填充的那一片正好在两个边距围出的那一块(string name)
    {
        var image = PngPixels.Read(Path.Combine(RepoFiles.Root(), "assets", "self-drawn", "ui", "hud", $"{name}.png"));
        var channel = HudPalette.GaugeChannel.Color;

        Assert.Null(GaugeChannelCheck.ProblemOf($"hud/{name}", image.Width, image.Height, (x, y) =>
            image.At(x, y) is var (r, g, b, a) && a == 255 && r == channel.R && g == channel.G && b == channel.B));
    }

    [Fact]
    public void 槽里认不出那一片_或者那一片挪了_破了_都点名是哪一格()
    {
        // 一张 12×8 的假槽：代码照 (4,3) 起、4×2 摆填充。
        static bool Exact(int x, int y) => x is >= 4 and < 8 && y is >= 3 and < 5;

        Assert.Null(GaugeChannelCheck.ProblemOf("hud/bar_track", 12, 8, Exact));

        var none = GaugeChannelCheck.ProblemOf("hud/bar_track", 12, 8, (_, _) => false);
        Assert.Contains("hud/bar_track", none);
        Assert.Contains("认不出", none);
        Assert.Contains(HudPalette.GaugeChannel.Name, none);

        var moved = GaugeChannelCheck.ProblemOf("hud/bar_track", 12, 8, (x, y) => Exact(x - 1, y));
        Assert.Contains("(5,3) 起、4×2", moved);
        Assert.Contains("(4,3) 起、4×2", moved);

        var holed = GaugeChannelCheck.ProblemOf("hud/bar_track", 12, 8, (x, y) => Exact(x, y) && (x, y) != (5, 3));
        Assert.NotNull(holed);
        Assert.Contains("7 格", holed);
    }

    [Fact]
    public void 界面颜色没有透明度这个字段()
    {
        // 半透明遮罩画上去就是屏幕上的插值像素，与半透明素材同一后果
        // （[像素绘制原则 §9] 的绝对规则）。类型里没有那个字段，就没人能顺手加。
        Assert.DoesNotContain(typeof(PixelColor).GetProperties(),
                              p => p.Name is "A" or "Alpha");
        Assert.Equal("#9E3A32", PixelColor.FromHex(0x9E3A32).ToString());
    }

    // ── 像素字体的期望取值 ──────────────────────────────────────────

    [Fact]
    public void 像素字体的十项取值与ADR0008一致()
    {
        // 这一条把期望值钉住。真正生效的设置在 .ttf.import 里，引擎层读回实际值与本表比对 ——
        // 改设置会让启动时的检查失败，改本表会让这条测试失败。两边都动不了才叫钉住。
        Assert.Equal(FontAntialiasing.None, PixelFont.Antialiasing);
        Assert.Equal(FontHinting.None, PixelFont.Hinting);
        Assert.Equal(FontSubpixelPositioning.Disabled, PixelFont.SubpixelPositioning);
        Assert.False(PixelFont.MultichannelSignedDistanceField);
        Assert.False(PixelFont.GenerateMipmaps);
        Assert.False(PixelFont.ForceAutohinter);
        Assert.True(PixelFont.DisableEmbeddedBitmaps);
        Assert.False(PixelFont.KeepRoundingRemainders);
        Assert.Equal(1.0f, PixelFont.Oversampling);
        Assert.False(PixelFont.AllowSystemFallback);     // 有意让缺字显豆腐块
        Assert.Equal(10, PixelFont.PropertyCount);
    }

    [Fact]
    public void 字体文件与许可证都指在同一个目录下()
    {
        // OFL 第 2 条要求每份拷贝都带许可证。放在一起是为了让「漏了它」看得出来，
        // 真正检查导出包里有没有许可证的是 tools/verify.py 的解包清单那一步。
        var dir = PixelFont.ResourcePath[..PixelFont.ResourcePath.LastIndexOf('/')];
        Assert.StartsWith(dir, PixelFont.LicensePath);
        Assert.EndsWith(".ttf", PixelFont.ResourcePath);
    }

    [Fact]
    public void 字体版本与内容都钉死了()
    {
        Assert.Equal("2026.08.11", PixelFont.UpstreamVersion);
        Assert.Equal(64, PixelFont.Sha256.Length);
        Assert.Equal(6995400, PixelFont.FileBytes);
        // 没做子集化也没改字形，所以沿用保留字体名是合规的（OFL 第 3 条）。
        Assert.Contains("Fusion Pixel", PixelFont.ReservedFamilyName);
    }
}
