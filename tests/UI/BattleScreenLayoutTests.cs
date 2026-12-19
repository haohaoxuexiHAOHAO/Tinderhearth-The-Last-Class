using System.Text.RegularExpressions;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Tests.Combat;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>讨伐那一屏上一直在的那几块：放得进屏幕、两两不重叠，技能栏一排装得下在册角色里会得最多的那一个。</summary>
/// <remarks>
/// 放不下不报错：下面那一排顶出屏幕、压到出手顺序，只在会的技能多的那个人轮到时才看得到。按钮上几个字读工程里那一份文本表，
/// 会几个技能读工程里那几份角色定义，两边改了这里先红。技能多到一排放不下要翻页，归设计仓台账 UI-81。
/// </remarks>
public partial class BattleScreenLayoutTests
{
    private static readonly int[] Widths = [UIMetrics.BaseWidth, 649];

    private static readonly TextCatalog Text = ShippedText();

    private static TextCatalog ShippedText()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        return new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
    }

    private static int Chars(string key) => Text[key].Length;

    /// <summary>战斗区域里那一排：日志，技能栏，撤离与结束回合。讨伐那一间屋没有撤离，比它窄。</summary>
    private static PixelSize BottomRow(int skills) => BattleScreenLayout.BottomRowSize(
        skills, Chars(BattleScreenText.LogKey), [Chars(BattleScreenText.WithdrawKey), Chars(BattleScreenText.EndTurnKey)]);

    /// <summary>在册角色里会的技能最多的那一个会几个：角色定义上写的，加上人人都会的那几个。</summary>
    private static int MostSkills()
    {
        var content = ShippedCombat.Content();
        return content.Characters.Values.Max(c => c.SkillIds.Count) + content.Config.CommonSkills.All.Count;
    }

    [Fact]
    public void 下面那一排装得下会得最多的那个人_放得进屏幕的安全边距里()
    {
        foreach (var width in Widths)
        {
            var row = BattleScreenLayout.BottomRowRect(BottomRow(MostSkills()), width, UIMetrics.BaseHeight);
            // 红在这里多半是会的技能多了：一排放不下要翻页，归设计仓台账 UI-81。
            Assert.True(row.X >= UIMetrics.SafeMargin && row.Right <= width - UIMetrics.SafeMargin,
                $"{width} 宽时下面那一排是 {row}，放不进安全边距里 —— 技能多到一排放不下要翻页");
        }
    }

    [Fact]
    public void 上面两块与下面那一排上下不重叠()
    {
        var row = BattleScreenLayout.BottomRowRect(BottomRow(MostSkills()), UIMetrics.BaseWidth, UIMetrics.BaseHeight);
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
    public void 技能栏一格挨一格_几块底边对齐_高照最高的那一块()
    {
        Assert.Equal(3 * UIMetrics.BarCell, BattleScreenLayout.SkillBarWidth(3));

        var block = BattleScreenLayout.ButtonBlockSize([2]);
        Assert.Equal(BattleScreenLayout.ButtonWidth(2) + (2 * HudLayout.FrameInset), block.Width);
        Assert.Equal(ButtonLayout.Height + (2 * HudLayout.FrameInset), block.Height);
        Assert.Equal(Math.Max(block.Height, UIMetrics.BarCell), BottomRow(3).Height);

        // 块宽一律偶数，横着居中时左右一样宽、不落半格（HudAnchor 的注释）。
        Assert.Equal(0, BottomRow(MostSkills()).Width % 2);
        Assert.Equal(0, BattleScreenLayout.TurnOrderWidth(5) % 2);
    }

    /// <summary>那个场景根上 HeadIcons 那一格配了几份。</summary>
    private static int HeadIconsIn(string scene)
    {
        var text = File.ReadAllText(Path.Combine(RepoFiles.Root(), scene));
        var line = HeadIconsLine().Match(text);
        return line.Success ? ExtResource().Matches(line.Groups["list"].Value).Count : 0;
    }

    [GeneratedRegex(@"^HeadIcons = Array\[[^\]]*\]\(\[(?<list>[^\]]*)\]\)", RegexOptions.Multiline)]
    private static partial Regex HeadIconsLine();

    [GeneratedRegex(@"ExtResource\(")]
    private static partial Regex ExtResource();
}
