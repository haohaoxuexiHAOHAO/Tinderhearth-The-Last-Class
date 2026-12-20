using System.Text.RegularExpressions;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Tests.Combat;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>讨伐那一屏上一直在的那几块：放得进屏幕、两两不重叠，技能栏一排装得下在册角色里会得最多的那一个。</summary>
/// <remarks>
/// 放不下不报错：下面那一排顶出屏幕、压到出手顺序，只在会的技能多的那个人轮到时才看得到。会几个技能读工程里那几份角色定义，
/// 那边改了这里先红。技能多到一排放不下要翻页，归设计仓台账 UI-81。
/// </remarks>
public partial class BattleScreenLayoutTests
{
    private static readonly int[] Widths = [UIMetrics.BaseWidth, 649];

    /// <summary>日志按钮上几个字。</summary>
    private const int LogChars = 2;

    /// <summary>战斗区域里右边那一组每个按钮几个字：撤离、移动重置、结束回合。讨伐那一间屋没有撤离，比它窄。</summary>
    private static readonly int[] ActionChars = [2, 4, 4];

    /// <summary>在册角色里会的技能最多的那一个上场时技能栏上有几个。</summary>
    private static int MostSkills() => ShippedCombat.MostSkillsOnTheBar();

    private static PixelSize WidestRow() => BattleScreenLayout.BottomRowSize(MostSkills(), LogChars, ActionChars);

    [Fact]
    public void 下面那一排装得下会得最多的那个人_放得进屏幕的安全边距里()
    {
        foreach (var width in Widths)
        {
            var row = BattleScreenLayout.BottomRowRect(WidestRow(), width, UIMetrics.BaseHeight);
            // 红在这里多半是会的技能多了：一排放不下要翻页，归设计仓台账 UI-81。
            Assert.True(row.X >= UIMetrics.SafeMargin && row.Right <= width - UIMetrics.SafeMargin,
                $"{width} 宽时下面那一排是 {row}，放不进安全边距里 —— 技能多到一排放不下要翻页");
        }
    }

    [Fact]
    public void 状态那一行挂满在册的每一种状态也放得进屏幕()
    {
        foreach (var width in Widths)
        {
            var line = BattleScreenLayout.StatusLineRect(WidestRow(), LogChars, CombatStatusIds.Known.Count, width, UIMetrics.BaseHeight);
            Assert.True(line.Right <= width - UIMetrics.SafeMargin, $"{width} 宽时状态那一行是 {line}，伸出了屏幕");
        }
    }

    [Fact]
    public void 状态那一行贴着技能栏的左边_在格子上面空一个组内间距()
    {
        var row = BattleScreenLayout.BottomRowSize(3, LogChars, [4, 4]);
        var bottom = BattleScreenLayout.BottomRowRect(row, UIMetrics.BaseWidth, UIMetrics.BaseHeight);
        var line = BattleScreenLayout.StatusLineRect(row, LogChars, 1, UIMetrics.BaseWidth, UIMetrics.BaseHeight);

        Assert.Equal(bottom.X + BattleScreenLayout.ButtonWidth(LogChars) + BattleScreenLayout.BottomGap, line.X);
        Assert.Equal(bottom.Y, line.Y);
        Assert.Equal(bottom.Bottom - UIMetrics.BarCell - BattleScreenLayout.StatusLineGap, line.Bottom);
    }

    [Fact]
    public void 上面两块与下面那一排上下不重叠()
    {
        var row = BattleScreenLayout.BottomRowRect(WidestRow(), UIMetrics.BaseWidth, UIMetrics.BaseHeight);
        var top = Math.Max(BattleScreenLayout.TurnOrderRect(1, UIMetrics.BaseWidth).Bottom, BattleScreenLayout.ObjectiveRect.Bottom);
        Assert.True(top <= row.Y, $"上面那两块到 {top}，下面那一排从 {row.Y} 起");
    }

    [Fact]
    public void 出手顺序站得下讨伐场景里配了小头像的每一个人_不压到左上角那一块()
    {
        // 配了小头像的就是这一场可能站上来的人：讨伐那一间屋站着的那几个，战斗区域里的敌人加上带得去的每一个。
        foreach (var scene in (string[])["scenes/battle/battle.tscn", "scenes/battle_areas/placeholder_area.tscn"])
        {
            var people = HeadIconsIn(scene);
            Assert.True(people > 0, $"{scene} 里没认出 HeadIcons 那一格");
            foreach (var width in Widths)
            {
                var order = BattleScreenLayout.TurnOrderRect(people, width);
                Assert.False(order.Overlaps(BattleScreenLayout.ObjectiveRect), $"{scene} 的 {people} 个人在 {width} 宽时压到左上角那一块");
                Assert.True(order.X >= UIMetrics.SafeMargin && order.Right <= width - UIMetrics.SafeMargin);
            }
        }
    }

    [Fact]
    public void 技能格一格挨一格_按钮宽照字数算_组与组之间空一道_高是一格加状态那一行()
    {
        Assert.Equal(3 * UIMetrics.BarCell, BattleScreenLayout.SlotsWidth(3));
        Assert.Equal((4 * UIMetrics.FontSize) + (2 * ButtonLayout.PaddingX), BattleScreenLayout.ButtonWidth(4));
        Assert.Equal(BattleScreenLayout.ButtonWidth(4) + BattleScreenLayout.ButtonGap + BattleScreenLayout.ButtonWidth(2), BattleScreenLayout.ButtonGroupWidth([4, 2]));
        var row = BattleScreenLayout.BottomRowSize(3, LogChars, [4, 4]);
        Assert.Equal(
            BattleScreenLayout.ButtonWidth(LogChars) + (3 * UIMetrics.BarCell) + BattleScreenLayout.ButtonGroupWidth([4, 4]) + (2 * BattleScreenLayout.BottomGap),
            row.Width);
        Assert.Equal(UIMetrics.BarCell + BattleScreenLayout.StatusLineGap + UIMetrics.IconSmall, row.Height);
        Assert.Equal(UIMetrics.IconSmall + (2 * (BattleScreenLayout.StatusGap + UIMetrics.IconSmall)), BattleScreenLayout.StatusLineWidth(2));

        // 块宽一律偶数，横着居中时左右一样宽、不落半格（HudAnchor 的注释）。
        Assert.Equal(0, WidestRow().Width % 2);
        Assert.Equal(0, BattleScreenLayout.TurnOrderWidth(5) % 2);
    }

    [Fact]
    public void 按钮上的字数不超过排版里算的那几个()
    {
        // 字多了，那一组按钮会比这里算的宽，下面那一排放不放得进屏幕就不准了；红在这里就把上面两个数跟着改。
        var text = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoFiles.Root(), "data/text/zh-CN.json"))).RootElement;
        int Chars(string key) => text.GetProperty(key).GetString()!.Length;
        Assert.True(Chars(BattleScreenText.LogKey) <= LogChars, "日志按钮的字多了");
        Assert.True(Chars(BattleScreenText.WithdrawKey) <= ActionChars[0], "撤离按钮的字多了");
        Assert.True(Chars(BattleScreenText.ResetMoveKey) <= ActionChars[1], "移动重置按钮的字多了");
        Assert.True(Chars(BattleScreenText.EndTurnKey) <= ActionChars[2], "结束回合按钮的字多了");
    }

    /// <summary>那个场景根上 HeadIcons 那一格配了几份。</summary>
    private static int HeadIconsIn(string scene)
    {
        var text = File.ReadAllText(Path.Combine(RepoFiles.Root(), scene));
        var line = HeadIconsLine().Match(text);
        return line.Success ? ExtResource().Matches(line.Groups["list"].Value).Count : 0;
    }

    /// <summary>
    /// 那一格的两种写法都认：带类型的 <c>HeadIcons = Array[ExtResource(..)]([..])</c>，与 Godot 4.7 编辑器存盘时写的 <c>HeadIcons = [..]</c>。
    /// </summary>
    [GeneratedRegex(@"^HeadIcons = (?:Array\[[^\]]*\]\()?\[(?<list>[^\]]*)\]", RegexOptions.Multiline)]
    private static partial Regex HeadIconsLine();

    [GeneratedRegex(@"ExtResource\(")]
    private static partial Regex ExtResource();
}
