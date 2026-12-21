using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Tinderhearth.Rules.Foundation.Config;
using Tinderhearth.Rules.Tests.Combat;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 换上新界面件那份需求的端到端：读工程里的素材清单、磁盘上的件、配置、文本表、素材资源与两个讨伐场景，新件一件不缺、
/// 尺寸都对；基地的抬头显示、背包页、游戏菜单的页签与讨伐那一屏的技能栏、四个角那几块都放得下。失败路径：素材资源空了一格又换错一张、
/// 槽里放填充的那一片挪了或认不出、羊皮纸那一格没填、技能图标缺一份又重一份，各一次全报、点名是哪一处。
/// </summary>
/// <remarks>
/// 只读不写，反证都在内存里改。每一页长得对不对、每一处是不是新件，由作者照设计仓
/// reference/godot/界面件怎么交、怎么换.md 的「跑一遍验收」实机看。
/// </remarks>
public partial class UIKitSwapE2ETests
{
    /// <summary>实测过的那个宽窗口的逻辑宽度（3840×2130 的窗口得到 649×360）。</summary>
    private const int StretchedWidth = 649;

    private static readonly int[] Widths = [UIMetrics.BaseWidth, StretchedWidth];

    private static readonly string UIDirectory = Path.Combine(RepoFiles.Root(), "assets", "self-drawn", "ui");

    private static readonly string[] BattleScenes = ["scenes/battle/battle.tscn", "scenes/battle_areas/placeholder_area.tscn"];

    /// <summary>与讨伐那一屏核技能图标的那一组同名（代码仓 src/World/Combat/BattleStage.cs）。</summary>
    private static readonly PictureSet SkillSet = new("技能", "Skill Icons", "Skill Id", "Icon");

    private static readonly PixelSize Small = new(UIMetrics.IconSmall, UIMetrics.IconSmall);

    [Fact]
    public void 主路径_新件一件不缺尺寸都对_抬头显示背包页页签与技能栏都放得下()
    {
        // 一、素材清单与磁盘上的件一一对得上、尺寸都对；照清单填好的一份素材资源一条都不报。
        var problems = new List<string>();
        foreach (var piece in UIArtManifest.Pieces)
        {
            var file = Path.Combine(UIDirectory, piece.Group, $"{piece.Name}.png");
            if (!File.Exists(file))
            {
                problems.Add($"{piece.FilePath} 不在磁盘上");
            }
            else if (UIArtTests.PngSize(file) is var size && size != piece.Size)
            {
                problems.Add($"{piece.FilePath}：磁盘上是 {size}，清单里是 {piece.Size}");
            }
        }

        var listed = UIArtManifest.Pieces.Select(p => p.FilePath).Concat(UIArtManifest.AuthorOwned).ToHashSet();
        problems.AddRange(Directory.EnumerateFiles(UIDirectory, "*.png", SearchOption.AllDirectories)
            .Select(f => "ui/" + Path.GetRelativePath(UIDirectory, f).Replace('\\', '/'))
            .Where(rel => !listed.Contains(rel))
            .Select(rel => $"{rel} 不在清单里"));
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
        Assert.Empty(UIArtCheck.Problems(UIArtTests.Filled(UIArtManifest.Pieces)));

        // 二、基地的抬头显示：窄的与撑宽的窗口里，每一块都在屏幕里、留着安全边距，两两不重叠。
        foreach (var width in Widths)
        {
            var rects = HudLayout.RectsOf(width, UIMetrics.BaseHeight);
            Assert.All(rects, r => Assert.True(InsideSafeMargin(r.Rect, width), $"{width} 宽时 {r.Block} 是 {r.Rect}，出了安全边距"));
            for (var i = 0; i < rects.Count; i++)
            {
                for (var j = i + 1; j < rects.Count; j++)
                {
                    Assert.False(rects[i].Rect.Overlaps(rects[j].Rect), $"{width} 宽时 {rects[i].Block} 与 {rects[j].Block} 重叠");
                }
            }
        }

        // 三、背包页照各级里最大的那一级画，连八格随身栏那一排放得进游戏菜单的内容区，右边那一列放得下字；
        //     初级与最高一级都画得出，锁着的正好是这一级还没开的那几格。
        var config = GameConfig.Parse(File.ReadAllText(Path.Combine(RepoFiles.Root(), "data", "config", "game.json")));
        var bounds = config.BackpackGridBounds;
        var columns = BagPageLayout.PageColumns(bounds.Width, CarrySlotBar.SlotCount);
        var rows = BagPageLayout.PageRows(bounds.Height, CarrySlotBar.SlotCount);
        var needed = BagPageLayout.FrameHeightNeeded(rows, BagPageLayout.CarryRows(CarrySlotBar.SlotCount));
        Assert.True(needed <= BagPageLayout.BodyHeight, $"背包 {bounds} 连随身栏那一排要 {needed} 高，内容区只有 {BagPageLayout.BodyHeight}");
        Assert.True(BagPageLayout.DetailBodyWidth(columns) >= UIMetrics.FontSize, $"背包 {bounds} 的右边那一列一个字都放不下");
        foreach (var level in (GridSize[])[config.BackpackGridByLevel[0], config.BackpackGridByLevel[^1]])
        {
            Assert.Equal(
                (columns * bounds.Height) - (level.Width * level.Height),
                BagPageLayout.LockedCells(columns, rows, CarrySlotBar.SlotCount, level).Count);
        }

        // 四、游戏菜单那一排顶层页签放得进外壳，两头都让开外框那个角；页签底与画好的那张一样大。
        var tabs = GameMenu.Tabs.Count;
        var tabRow = GameMenuLayout.TabRowInsetX + (tabs * GameMenuLayout.TabWidth) + ((tabs - 1) * GameMenuLayout.TabGap);
        Assert.True(tabRow + GameMenuLayout.TabRowInsetX <= GameMenuLayout.ShellWidth, $"{tabs} 个页签一排要 {tabRow} 宽，外壳只有 {GameMenuLayout.ShellWidth}");
        Assert.All(
            UIArtManifest.Pieces.Where(p => p.Group == "kit" && p.Name.StartsWith("tab_", StringComparison.Ordinal)),
            p => Assert.Equal(new PixelSize(GameMenuLayout.TabWidth, GameMenuLayout.TabHeight), p.Size));

        // 五、讨伐那一屏：会得最多的那个人上场，居中的技能栏碰不到左下角的开关与日志、右下角的撤离、移动重置与结束回合，
        //     按钮宽照文本表里的字数算，窄的与撑宽的窗口里那几块都放得进安全边距。
        var text = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json"))).RootElement;
        int Chars(string key) => text.GetProperty(key).GetString()!.Length;
        var logChars = Chars(BattleScreenText.LogKey);
        int[] actionChars = [Chars(BattleScreenText.WithdrawKey), Chars(BattleScreenText.ResetMoveKey), Chars(BattleScreenText.EndTurnKey)];
        foreach (var width in Widths)
        {
            var most = BattleScreenLayout.MaxSkillsInRow(logChars, actionChars, width, UIMetrics.BaseHeight);
            Assert.True(ShippedCombat.MostSkillsOnTheBar() <= most, $"{width} 宽时技能栏一排只放得下 {most} 格 —— 技能多到一排放不下要翻页");
            Assert.True(InsideSafeMargin(BattleScreenLayout.ViewsRect(logChars, UIMetrics.BaseHeight), width));
            Assert.True(InsideSafeMargin(BattleScreenLayout.ActionsRect(actionChars, width, UIMetrics.BaseHeight), width));
            Assert.True(InsideSafeMargin(BattleScreenLayout.ObjectiveRect(width), width));
        }

        // 六、两个讨伐场景配的技能图标齐了：在册的每一个技能一份，没有重的、册外的，框出来的都是一个小图标那么大。
        var known = SkillIds();
        foreach (var scene in BattleScenes)
        {
            var found = PictureSetCheck.Problems(SkillSet, SkillIconsIn(scene), known, known, Small);
            Assert.True(found.Count == 0, $"{scene}：{string.Join(Environment.NewLine, found)}");
        }
    }

    [Fact]
    public void 失败路径_素材资源空了一格又换错一张尺寸_载入时一次全报_点名哪一件该多大()
    {
        var entries = UIArtTests.Filled(UIArtManifest.Pieces);
        var parchment = entries.FindIndex(e => (e.Group, e.Name) == ("kit", "parchment"));
        var track = entries.FindIndex(e => (e.Group, e.Name) == ("hud", "bar_track"));
        entries[parchment] = entries[parchment] with { Size = null };
        entries[track] = entries[track] with { Size = new PixelSize(64, 12) };

        var problems = UIArtCheck.Problems(entries);

        Assert.Equal(2, problems.Count);
        Assert.Contains(problems, p => p.StartsWith("缺 ui/kit/parchment.png（32×32", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.StartsWith("ui/hud/bar_track.png 是 64×12，应当是 64×10", StringComparison.Ordinal));
    }

    [Fact]
    public void 失败路径_槽里放填充的那一片挪了或认不出_当场点名是哪一张槽()
    {
        var image = PngPixels.Read(Path.Combine(UIDirectory, "hud", "bar_track.png"));
        var channel = HudPalette.GaugeChannel.Color;
        bool IsChannel(int x, int y) =>
            x >= 0 && x < image.Width && image.At(x, y) is var (r, g, b, a) && a == 255 && (r, g, b) == (channel.R, channel.G, channel.B);

        Assert.Null(GaugeChannelCheck.ProblemOf("hud/bar_track", image.Width, image.Height, IsChannel));

        // 重画时那一片往右挪了一列：照旧那两个边距摆的填充会压到槽的边上。
        var moved = GaugeChannelCheck.ProblemOf("hud/bar_track", image.Width, image.Height, (x, y) => IsChannel(x - 1, y));
        Assert.NotNull(moved);
        Assert.Contains("hud/bar_track", moved);
        Assert.Contains($"({HudLayout.GaugeChannelInsetX + 1},{HudLayout.GaugeChannelInsetY}) 起", moved);

        // 那一片换了一档颜色：一格都认不出。
        var none = GaugeChannelCheck.ProblemOf("hud/bar_track", image.Width, image.Height, (_, _) => false);
        Assert.NotNull(none);
        Assert.Contains("认不出", none);
        Assert.Contains(HudPalette.GaugeChannel.Name, none);
    }

    [Fact]
    public void 失败路径_羊皮纸那一格没填_载入就报是哪几项()
    {
        var (corner, ranges) = ShippedParchment();
        var image = ParchmentImageOf(Path.Combine(UIDirectory, "kit", "parchment.png"));

        // 工程里那一份填好了：范围不报，那一张照填的角认得出。
        Assert.Empty(ranges.Problems());
        Assert.Empty(ParchmentArt.Read(image, corner).Problems);

        // 检查器里那几格全清空：三组范围各报一行，角没填也报。
        var empty = new ParchmentRanges(new(0, 0), new(0, 0), new(0, 0));
        Assert.Equal(
            ["缺口每一段没填", "深浅条每一段没填", "两处之间平的那一段没填"],
            empty.Problems().Select(p => p[..p.IndexOf('：', StringComparison.Ordinal)]));
        Assert.Contains(ParchmentArt.Read(image, 0).Problems, p => p.StartsWith("Corner（四个角多大）没填", StringComparison.Ordinal));
    }

    [Fact]
    public void 失败路径_技能图标缺一份又重一份_进讨伐一次全报()
    {
        var known = SkillIds();
        var icons = SkillIconsIn(BattleScenes[0]);
        Assert.Empty(PictureSetCheck.Problems(SkillSet, icons, known, known, Small));

        // 拿掉第一份，再把第二份多配一次。
        var gone = icons[0]!.Id;
        var twice = icons[1]!.Id;
        List<PictureEntry?> broken = [.. icons.Skip(1), icons[1]];

        var problems = PictureSetCheck.Problems(SkillSet, broken, known, known, Small);

        Assert.Equal(2, problems.Count);
        Assert.Contains($"技能「{gone}」没有图 —— 在 Skill Icons 里给它配一份", problems);
        Assert.Contains(problems, p => p.Contains($"都配给了技能「{twice}」", StringComparison.Ordinal));
    }

    private static bool InsideSafeMargin(HudRect rect, int viewportWidth) =>
        rect.X >= UIMetrics.SafeMargin && rect.Y >= UIMetrics.SafeMargin
        && rect.Right <= viewportWidth - UIMetrics.SafeMargin && rect.Bottom <= UIMetrics.BaseHeight - UIMetrics.SafeMargin;

    /// <summary>在册的技能：工程里 data/skills/ 下那几份。</summary>
    private static List<string> SkillIds() => [.. ShippedCombat.Content().Skills.Keys];

    /// <summary>那个讨伐场景根上 SkillIcons 那一格配的每一份，照场景里写的先后。</summary>
    private static List<PictureEntry?> SkillIconsIn(string scene)
    {
        var text = File.ReadAllText(Path.Combine(RepoFiles.Root(), scene));
        var paths = ExtResourceLine().Matches(text).ToDictionary(m => m.Groups["id"].Value, m => m.Groups["path"].Value);
        var line = SkillIconsLine().Match(text);
        Assert.True(line.Success, $"{scene} 里没认出 SkillIcons 那一格");
        return [.. ExtResourceRef().Matches(line.Groups["list"].Value).Select(m => IconEntry(paths[m.Groups["id"].Value]))];
    }

    /// <summary>一份技能图标资源：写的是哪个技能，框出来的那一格多大，或者勾着暂无。没框出一格的当成没配图。</summary>
    private static PictureEntry IconEntry(string resPath)
    {
        var text = File.ReadAllText(Path.Combine(RepoFiles.Root(), resPath["res://".Length..]));
        var id = SkillIdLine().Match(text).Groups["id"].Value;
        if (NotDrawnYetLine().IsMatch(text))
        {
            return new(id, null, true);
        }

        var region = RegionLine().Match(text);
        return new(id, region.Success ? new PixelSize(Whole(region.Groups["w"].Value), Whole(region.Groups["h"].Value)) : null, false);
    }

    /// <summary>素材资源里羊皮纸那一格填的角与三组范围。</summary>
    private static (int Corner, ParchmentRanges Ranges) ShippedParchment()
    {
        var text = File.ReadAllText(Path.Combine(UIDirectory, "ui_art.tres"));
        var block = ParchmentBlock().Match(text);
        Assert.True(block.Success, "ui_art.tres 里没认出羊皮纸那一格");
        int Field(string name)
        {
            var value = Regex.Match(block.Groups["body"].Value, $@"^{name} = (?<v>\d+)\r?$", RegexOptions.Multiline);
            return value.Success ? int.Parse(value.Groups["v"].Value, CultureInfo.InvariantCulture) : 0;
        }

        return (Field("Corner"), new ParchmentRanges(
            new(Field("NotchMin"), Field("NotchMax")), new(Field("StripMin"), Field("StripMax")), new(Field("GapMin"), Field("GapMax"))));
    }

    /// <summary>一张图的像素，照认羊皮纸那一侧要的写法：每个像素一个 RRGGBBAA。</summary>
    private static ParchmentImage ParchmentImageOf(string file)
    {
        var image = PngPixels.Read(file);
        var rgba = new uint[image.Width * image.Height];
        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                var (r, g, b, a) = image.At(x, y);
                rgba[(y * image.Width) + x] = ((uint)r << 24) | ((uint)g << 16) | ((uint)b << 8) | a;
            }
        }

        return new ParchmentImage(image.Width, image.Height, rgba);
    }

    private static int Whole(string number) => (int)double.Parse(number, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^\[ext_resource [^\]]*?path=""(?<path>[^""]+)"" id=""(?<id>[^""]+)""\]", RegexOptions.Multiline)]
    private static partial Regex ExtResourceLine();

    /// <summary>那一格的两种写法都认：带类型的 <c>SkillIcons = Array[..]([..])</c>，与 Godot 4.7 编辑器存盘时写的 <c>SkillIcons = [..]</c>。</summary>
    [GeneratedRegex(@"^SkillIcons = (?:Array\[[^\]]*\]\()?\[(?<list>[^\]]*)\]", RegexOptions.Multiline)]
    private static partial Regex SkillIconsLine();

    [GeneratedRegex(@"ExtResource\(""(?<id>[^""]+)""\)")]
    private static partial Regex ExtResourceRef();

    [GeneratedRegex(@"^SkillId = ""(?<id>[^""]*)""", RegexOptions.Multiline)]
    private static partial Regex SkillIdLine();

    [GeneratedRegex(@"^NotDrawnYet = true", RegexOptions.Multiline)]
    private static partial Regex NotDrawnYetLine();

    [GeneratedRegex(@"region = Rect2\([^,]+, [^,]+, (?<w>[\d.]+), (?<h>[\d.]+)\)")]
    private static partial Regex RegionLine();

    /// <summary>羊皮纸那一格：表头那一行之后，到空行或下一块为止。</summary>
    [GeneratedRegex(@"^\[sub_resource type=""Resource"" id=""parchment_kit_parchment""\]\r?\n(?<body>(?:^[^\[\r\n].*\r?\n)*)", RegexOptions.Multiline)]
    private static partial Regex ParchmentBlock();
}
