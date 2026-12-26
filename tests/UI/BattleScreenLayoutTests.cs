using System.Globalization;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Tests.Combat;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 讨伐那一屏上一直在的那几块：四个角各一块、技能栏居中，都在屏幕的安全边距里、两两不重叠；出手顺序那一队最多七个人；
/// 技能栏一排装得下在册角色里会得最多的那一个，状态那一行最多放九样；左上角那一块写得下每一个特性，左下角那个开关与作者画的那三张一样大。
/// </summary>
/// <remarks>
/// 放不下不报错：技能栏碰到右下角那几个按钮，只在会的技能多的那个人上场时才看得到。会几个技能读工程里那几份角色定义，那边改了这里先红。
/// 技能多到一排放不下要翻页，归设计仓台账 UI-81。
/// </remarks>
public class BattleScreenLayoutTests
{
    private static readonly int[] Widths = [UIMetrics.BaseWidth, 649];

    /// <summary>日志按钮上几个字。</summary>
    private const int LogChars = 2;

    /// <summary>讨伐那一间屋右下角那一组每个按钮几个字：重置、结束回合。</summary>
    private static readonly int[] RoomActions = [2, 4];

    /// <summary>战斗区域里右下角那一组每个按钮几个字：撤离、重置、结束回合。比讨伐那一间屋宽。</summary>
    private static readonly int[] AreaActions = [2, 2, 4];

    private static readonly int[][] BothActions = [RoomActions, AreaActions];

    private const int Height = UIMetrics.BaseHeight;

    /// <summary>在册角色里会的技能最多的那一个上场时技能栏上有几个。</summary>
    private static int MostSkills() => ShippedCombat.MostSkillsOnTheBar();

    [Fact]
    public void 技能栏一排装得下会得最多的那个人_不碰左下右下那两组()
    {
        foreach (var width in Widths)
        {
            foreach (var actions in BothActions)
            {
                var most = BattleScreenLayout.MaxSkillsInRow(LogChars, actions, width, Height);
                // 红在这里多半是会的技能多了：一排放不下要翻页，归设计仓台账 UI-81。
                Assert.True(MostSkills() <= most, $"{width} 宽、右下角 {actions.Length} 个按钮时一排只放得下 {most} 格，会得最多的那个人有 {MostSkills()} 个技能");
            }
        }
    }

    [Fact]
    public void 一排放得下的那几格两边离左下右下各至少空一道_再多一格就碰上()
    {
        foreach (var width in Widths)
        {
            foreach (var actions in BothActions)
            {
                var most = BattleScreenLayout.MaxSkillsInRow(LogChars, actions, width, Height);
                var views = BattleScreenLayout.ViewsRect(LogChars, Height);
                var right = BattleScreenLayout.ActionsRect(actions, width, Height);
                var bar = BattleScreenLayout.SkillBarRect(most, width, Height);
                Assert.True(bar.X - views.Right >= BattleScreenLayout.BottomGap && right.X - bar.Right >= BattleScreenLayout.BottomGap);
                var more = BattleScreenLayout.SkillBarRect(most + 1, width, Height);
                Assert.True(more.X - views.Right < BattleScreenLayout.BottomGap || right.X - more.Right < BattleScreenLayout.BottomGap);
            }
        }

        // 640 宽、战斗区域里三个按钮时一排放得下 11 格，一页照旧 9 格：跟作者讲排法时给的那个数，排法一变这里先红，那个数也要跟着告诉他。
        Assert.Equal(11, BattleScreenLayout.MaxSkillsInRow(LogChars, AreaActions, UIMetrics.BaseWidth, Height));
        Assert.True(BattleScreenLayout.SkillsPerPage <= BattleScreenLayout.MaxSkillsInRow(LogChars, AreaActions, UIMetrics.BaseWidth, Height));
    }

    /// <summary>战斗区域里日志右边多一个背包：左下角那一组宽一个按钮，一页 9 格照样放得下，两边照旧各空一道。</summary>
    [Fact]
    public void 战斗区域里左下角多一个背包_一页九格照样放得下_不碰左下那一组()
    {
        const int bagChars = 2;
        var text = ShippedText();
        Assert.True(text[BattleScreenText.BagKey].Length <= bagChars, "背包按钮的字多了");

        foreach (var width in Widths)
        {
            var most = BattleScreenLayout.MaxSkillsInRow(LogChars, AreaActions, width, Height, bagChars);
            var views = BattleScreenLayout.ViewsRect(LogChars, Height, bagChars);
            var bar = BattleScreenLayout.SkillBarRect(most, width, Height);
            Assert.True(MostSkills() <= most);
            Assert.True(bar.X - views.Right >= BattleScreenLayout.BottomGap);
            Assert.Equal(
                BattleScreenLayout.ViewGroupWidth(LogChars) + BattleScreenLayout.ButtonGap + BattleScreenLayout.ButtonWidth(bagChars),
                views.Width);
        }

        Assert.Equal(11, BattleScreenLayout.MaxSkillsInRow(LogChars, AreaActions, UIMetrics.BaseWidth, Height, bagChars));
    }

    [Fact]
    public void 状态那一行最多放九样_多了前八个画图标第九格写加几_挂满也放得进屏幕_不压下面那两组()
    {
        Assert.Equal(9, BattleScreenLayout.MaxStatusesShown);
        Assert.Equal((0, 0), BattleScreenLayout.StatusLineSplit(0));
        Assert.Equal((9, 0), BattleScreenLayout.StatusLineSplit(9));
        Assert.Equal((8, 2), BattleScreenLayout.StatusLineSplit(10));
        Assert.Equal(BattleScreenLayout.StatusesWidth(10), BattleScreenLayout.StatusesWidth(ManyStatuses));
        foreach (var width in Widths)
        {
            // 技能越少技能栏越窄、越靠右，状态那一行也跟着越往右：最少的一格与最多的那几格都判。行动力那一句按最宽的写法算。
            foreach (var skills in (int[])[1, MostSkills()])
            {
                var line = BattleScreenLayout.StatusLineRect(skills, ManyStatuses, WidestActionPoints(), width, Height);
                Assert.True(line.Right <= width - UIMetrics.SafeMargin, $"{width} 宽、{skills} 格技能时状态那一行是 {line}，伸出了屏幕");
                Assert.False(line.Overlaps(BattleScreenLayout.ViewsRect(LogChars, Height)));
                Assert.False(line.Overlaps(BattleScreenLayout.ActionsRect(AreaActions, width, Height)));
            }
        }
    }

    [Fact]
    public void 第九格写得下加两位数_那一格不比一个小图标窄()
    {
        var text = ShippedText();
        var more = string.Format(CultureInfo.InvariantCulture, text[BattleScreenText.StatusMoreKey], 99);
        Assert.True(WidthOf(more) <= BattleScreenLayout.StatusMoreWidth, $"「{more}」{WidthOf(more)} 像素宽，那一格只有 {BattleScreenLayout.StatusMoreWidth}");
        Assert.True(BattleScreenLayout.StatusMoreWidth >= UIMetrics.IconSmall);
        Assert.Equal(
            (8 * UIMetrics.IconSmall) + BattleScreenLayout.StatusMoreWidth + (8 * BattleScreenLayout.StatusGap),
            BattleScreenLayout.StatusesWidth(10));
    }

    [Fact]
    public void 状态那一行不画轮到的是谁_最左边写行动力_没挂状态时只有那一句()
    {
        const int actionPoints = 60;
        Assert.Equal(0, BattleScreenLayout.StatusesWidth(0));
        Assert.Equal(UIMetrics.IconSmall, BattleScreenLayout.StatusesWidth(1));
        Assert.Equal(actionPoints, BattleScreenLayout.StatusLineWidth(0, actionPoints));
        Assert.Equal(actionPoints + BattleScreenLayout.StatusGap + UIMetrics.IconSmall, BattleScreenLayout.StatusLineWidth(1, actionPoints));
        Assert.Throws<ArgumentOutOfRangeException>(() => BattleScreenLayout.StatusLineWidth(1, -1));
    }

    /// <summary>
    /// 那一句照 desc 的写法：「行动力 3/5」，剩下几点在前、回满到几点在后（工作区根 desc/文本展示规则.md 的「讨伐那一屏上的字」）。
    /// 12 像素的字里它 60 宽：三个汉字各 12，空格、两个数字与斜杠各 6（实测）。
    /// </summary>
    [Fact]
    public void 行动力那一句写剩下几点与回满到几点_照字算宽()
    {
        var line = string.Format(CultureInfo.InvariantCulture, ShippedText()[BattleScreenText.ActionPointsKey], 3, 5);
        Assert.Equal("行动力 3/5", line);
        Assert.Equal(60, WidthOf(line));
        Assert.Equal(72, WidestActionPoints());
    }

    [Fact]
    public void 状态那一行贴着技能栏的左边_在格子上面空一个组内间距()
    {
        var bar = BattleScreenLayout.SkillBarRect(5, UIMetrics.BaseWidth, Height);
        var line = BattleScreenLayout.StatusLineRect(5, 2, WidestActionPoints(), UIMetrics.BaseWidth, Height);
        Assert.Equal(bar.X, line.X);
        Assert.Equal(bar.Y - BattleScreenLayout.StatusLineGap, line.Bottom);
        Assert.Equal(UIMetrics.IconSmall, line.Height);
    }

    [Fact]
    public void 下面三组底边对齐_四个角的块贴着各自那两条边的安全边距()
    {
        foreach (var width in Widths)
        {
            var bottom = Height - UIMetrics.SafeMargin;
            var right = width - UIMetrics.SafeMargin;
            Assert.Equal(bottom, BattleScreenLayout.SkillBarRect(MostSkills(), width, Height).Bottom);
            Assert.Equal((BattleScreenLayout.ViewsRect(LogChars, Height).X, BattleScreenLayout.ViewsRect(LogChars, Height).Bottom), (UIMetrics.SafeMargin, bottom));
            Assert.Equal((BattleScreenLayout.ActionsRect(AreaActions, width, Height).Right, BattleScreenLayout.ActionsRect(AreaActions, width, Height).Bottom), (right, bottom));
            Assert.Equal((BattleScreenLayout.InfoRect.X, BattleScreenLayout.InfoRect.Y), (UIMetrics.SafeMargin, UIMetrics.SafeMargin));
            Assert.Equal((BattleScreenLayout.ObjectiveRect(width).Right, BattleScreenLayout.ObjectiveRect(width).Y), (right, UIMetrics.SafeMargin));
        }
    }

    [Fact]
    public void 四个角的块_出手顺序与技能栏两两不重叠_都在安全边距里()
    {
        foreach (var width in Widths)
        {
            (string Name, HudRect Rect)[] blocks =
            [
                ("出手顺序", BattleScreenLayout.TurnOrderRect(BattleScreenLayout.TurnOrderCapacity, width)),
                ("左上角那一块", BattleScreenLayout.InfoRect),
                ("右上角那一块", BattleScreenLayout.ObjectiveRect(width)),
                ("状态那一行", BattleScreenLayout.StatusLineRect(MostSkills(), ManyStatuses, WidestActionPoints(), width, Height)),
                ("技能栏", BattleScreenLayout.SkillBarRect(MostSkills(), width, Height)),
                ("左下角那一组", BattleScreenLayout.ViewsRect(LogChars, Height)),
                ("右下角那一组", BattleScreenLayout.ActionsRect(AreaActions, width, Height)),
            ];
            foreach (var (name, rect) in blocks)
            {
                Assert.True(
                    rect.X >= UIMetrics.SafeMargin && rect.Y >= UIMetrics.SafeMargin
                        && rect.Right <= width - UIMetrics.SafeMargin && rect.Bottom <= Height - UIMetrics.SafeMargin,
                    $"{width} 宽时{name}是 {rect}，出了安全边距");
            }

            for (var i = 0; i < blocks.Length; i++)
            {
                for (var j = i + 1; j < blocks.Length; j++)
                {
                    Assert.False(blocks[i].Rect.Overlaps(blocks[j].Rect), $"{width} 宽时{blocks[i].Name}与{blocks[j].Name}重叠");
                }
            }
        }
    }

    [Fact]
    public void 那一队一轮里的宽照这一轮开始时的人数_最多七个人那么宽()
    {
        Assert.Equal(1, BattleScreenLayout.TurnOrderSlots(1));
        Assert.Equal(4, BattleScreenLayout.TurnOrderSlots(4));
        Assert.Equal(7, BattleScreenLayout.TurnOrderSlots(7));
        Assert.Equal(7, BattleScreenLayout.TurnOrderSlots(12));
        Assert.Throws<ArgumentOutOfRangeException>(() => BattleScreenLayout.TurnOrderSlots(0));
    }

    [Fact]
    public void 出手顺序那一队最多七个人_站满也不压到左上角与右上角那两块()
    {
        // 人再多那一队也只站这么多个（规则层 Battle.ToActThisRound），所以按站满判，不用数场景里上得来几个人。
        Assert.Equal(7, BattleScreenLayout.TurnOrderCapacity);
        foreach (var width in Widths)
        {
            var order = BattleScreenLayout.TurnOrderRect(BattleScreenLayout.TurnOrderCapacity, width);
            Assert.False(order.Overlaps(BattleScreenLayout.InfoRect), $"{width} 宽时那一队站满压到左上角那一块");
            Assert.False(order.Overlaps(BattleScreenLayout.ObjectiveRect(width)), $"{width} 宽时那一队站满压到右上角那一块");
        }
    }

    [Fact]
    public void 技能格一格挨一格_按钮宽照字数算_组里空一个组内间距()
    {
        Assert.Equal(3 * UIMetrics.BarCell, BattleScreenLayout.SlotsWidth(3));
        Assert.Equal((4 * UIMetrics.FontSize) + (2 * ButtonLayout.PaddingX), BattleScreenLayout.ButtonWidth(4));
        Assert.Equal(BattleScreenLayout.ButtonWidth(4) + BattleScreenLayout.ButtonGap + BattleScreenLayout.ButtonWidth(2), BattleScreenLayout.ButtonGroupWidth([4, 2]));
        Assert.Equal(
            BattleScreenLayout.ToggleSide + BattleScreenLayout.ButtonGap + BattleScreenLayout.SpeedSide + BattleScreenLayout.ButtonGap
                + BattleScreenLayout.ButtonWidth(LogChars),
            BattleScreenLayout.ViewGroupWidth(LogChars));
        Assert.Equal((2 * UIMetrics.IconSmall) + BattleScreenLayout.StatusGap, BattleScreenLayout.StatusesWidth(2));

        // 块宽一律偶数，横着居中时左右一样宽、不落半格（HudAnchor 的注释）。
        Assert.Equal(0, BattleScreenLayout.SlotsWidth(MostSkills()) % 2);
        Assert.Equal(0, BattleScreenLayout.TurnOrderWidth(5) % 2);
    }

    [Fact]
    public void 左下角那个开关与作者画的那三张一样大_与带字按钮一样高()
    {
        foreach (var state in (string[])["normal", "focus", "pressed"])
        {
            Assert.Equal(
                new PixelSize(BattleScreenLayout.ToggleSide, BattleScreenLayout.ToggleSide),
                UIArtManifest.Find("hud", $"bars_toggle_{state}").Size);
        }

        Assert.Equal(ButtonLayout.Height, BattleScreenLayout.ToggleSide);
    }

    [Fact]
    public void 左上角那一块就是作者画的那一张_羊皮纸那一格写得下三位数的轮()
    {
        Assert.Equal(new PixelSize(BattleInfoPanelLayout.Width, BattleInfoPanelLayout.Height), UIArtManifest.Find("hud", "battle_info_panel").Size);
        Assert.Equal(new PixelSize(BattleInfoPanelLayout.Width, BattleInfoPanelLayout.Height), new PixelSize(BattleScreenLayout.InfoRect.Width, BattleScreenLayout.InfoRect.Height));

        var round = string.Format(CultureInfo.InvariantCulture, ShippedText()[BattleLogText.RoundKey], 999);
        Assert.True(WidthOf(round) <= BattleInfoPanelLayout.Round.Width, $"「{round}」{WidthOf(round)} 像素宽，那一格只有 {BattleInfoPanelLayout.Round.Width}");
    }

    /// <summary>
    /// 右上角那块羊皮纸：每一条委托的任务目标带上两位数的进度，折成的行数不超过 <see cref="BattleScreenLayout.ObjectiveGoalLines"/>，
    /// 那一块照这几行那么高。特性不写在这里，画在左上角那一块。
    /// 折行按一个字一个字往下排算，每一行先让出一个全宽字：引擎不让句末的标点打头，会把前一个字一起挪下去。
    /// </summary>
    [Fact]
    public void 右上角那块羊皮纸写得下每一条委托的目标()
    {
        var text = ShippedText();
        var commissions = ShippedCommissions.Content();
        var room = BattleScreenLayout.ObjectiveTextWidth - UIMetrics.FontSize;
        foreach (var template in commissions.Templates.Values)
        {
            var goal = string.Format(CultureInfo.InvariantCulture, text[BattleScreenText.ObjectiveKey], text[template.ObjectiveKey], 99, 99);
            Assert.True(LinesAt(goal, room) <= BattleScreenLayout.ObjectiveGoalLines, $"「{goal}」折成 {LinesAt(goal, room)} 行");
        }

        Assert.Equal(
            new PixelSize(
                (2 * BattleScreenLayout.ObjectivePadding) + BattleScreenLayout.ObjectiveTextWidth,
                (2 * BattleScreenLayout.ObjectivePadding) + (BattleScreenLayout.ObjectiveGoalLines * UIMetrics.LineHeight)),
            BattleScreenLayout.ObjectiveSize);
    }

    /// <summary>上面那一排的高照最高的那一块：镜头的中间那一块从它下面算起，三块都在它以内。</summary>
    [Fact]
    public void 上面那一排的高照最高的那一块()
    {
        var tallest = Math.Max(BattleScreenLayout.TurnOrderHeight, Math.Max(BattleScreenLayout.InfoRect.Height, BattleScreenLayout.ObjectiveSize.Height));
        Assert.Equal(UIMetrics.SafeMargin + tallest, BattleScreenLayout.HudTopBand);
    }

    [Fact]
    public void 按钮上的字数不超过排版里算的那几个()
    {
        // 字多了，那一组按钮会比这里算的宽，技能栏还放得下几格就不准了；红在这里就把上面几个数跟着改。
        var text = ShippedText();
        Assert.True(text[BattleScreenText.LogKey].Length <= LogChars, "日志按钮的字多了");
        Assert.True(text[BattleScreenText.WithdrawKey].Length <= AreaActions[0], "撤离按钮的字多了");
        Assert.True(text[BattleScreenText.ResetMoveKey].Length <= AreaActions[1], "重置按钮的字多了");
        Assert.True(text[BattleScreenText.EndTurnKey].Length <= AreaActions[2], "结束回合按钮的字多了");
    }

    /// <summary>挂得比认得的状态还多：第九格写「+N」时那一行最宽，再多也不加长。</summary>
    private static int ManyStatuses => CombatStatusIds.Known.Count + 20;

    /// <summary>
    /// 行动力那一句最宽多宽：剩下几点与回满到几点都按两位数算。回满到的是面板行动力，起步一位数；剩下的加上天赋留下来的，
    /// desc 写着最多 12 点（工作区根 desc/各类公式计算.md 的「行动力」），两位数兜得住。
    /// </summary>
    private static int WidestActionPoints() =>
        WidthOf(string.Format(CultureInfo.InvariantCulture, ShippedText()[BattleScreenText.ActionPointsKey], 99, 99));

    /// <summary>
    /// 一行字多宽：12 像素的字，汉字与全角标点 12 宽，数字、空格这类半角的 6 宽（设计仓 production/界面绘制约定.md 的「12 像素字落在哪几行」）。
    /// 西文大写有宽到 10 的，这几句里没有。
    /// </summary>
    private static int WidthOf(string line) => line.Sum(c => c <= 0x7F ? UIMetrics.FontSize / 2 : UIMetrics.FontSize);

    /// <summary>一句话一个字一个字往下排，一行 <paramref name="width"/> 那么宽，排成几行。字宽照 <see cref="WidthOf"/>。</summary>
    private static int LinesAt(string line, int width)
    {
        var (lines, used) = (1, 0);
        foreach (var w in line.Select(c => WidthOf(c.ToString())))
        {
            if (used + w > width)
            {
                (lines, used) = (lines + 1, 0);
            }

            used += w;
        }

        return lines;
    }

    private static TextCatalog ShippedText()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        return new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
    }
}
