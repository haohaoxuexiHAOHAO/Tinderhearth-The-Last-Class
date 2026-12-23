using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Combat;
using Tinderhearth.Rules.Tests.Foundation;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 属性子页怎么排：左右两栏正好是内容区的宽；左边那一栏放得进内容区的高，一项属性那一行、经验条与它上面弹的小窗、换人与确认那两排
/// 都放得进左边的宽；右边是整数行，工程里面板那几行一行放得下。
/// </summary>
/// <remarks>
/// 放不下不报错：左边那一栏顶出内容区，最下面那一排按钮就看不到了；右边一行写不下就折成两行，那一项读起来像两项。所以照工程里的字判一次。
/// 一个字按 12 宽、数字与半角符号按一半算，与结算那一屏同一套宽松算法。
/// </remarks>
public class AttributesPageLayoutTests
{
    [Fact]
    public void 左右两栏连同中间那一段正好是内容区的宽()
    {
        Assert.Equal(
            GameMenuLayout.ContentWidth,
            AttributesPageLayout.LeftWidth + AttributesPageLayout.ColumnGap + AttributesPageLayout.PanelWidth);
    }

    [Fact]
    public void 左边那一栏放得进内容区的高()
    {
        Assert.True(
            AttributesPageLayout.LeftHeight <= GameMenuLayout.ContentHeight,
            $"左边那一栏要 {AttributesPageLayout.LeftHeight} 高，内容区只有 {GameMenuLayout.ContentHeight}");
    }

    [Fact]
    public void 右边是整数行_放得进内容区的高()
    {
        Assert.True(AttributesPageLayout.PanelLines >= 1);
        Assert.True(AttributesPageLayout.PanelLines * LineScroll.LineStep <= GameMenuLayout.ContentHeight);
    }

    /// <summary>一项属性那一行：字那一段放得下「体质 999（+99）」，后面那个按钮也在左边那一栏里。</summary>
    [Fact]
    public void 一项属性那一行放得下最长的写法与后面那个按钮()
    {
        Assert.True(AttributesPageLayout.AttributeLabelWidth >= Width("体质 999（+99）"));
        Assert.True(
            AttributesPageLayout.AttributeLabelWidth + AttributesPageLayout.ButtonGap + AttributesPageLayout.AddButtonWidth
                <= AttributesPageLayout.LeftWidth);
    }

    /// <summary>换人那一排与最下面那一排：两个按钮连同中间那一段放得进左边那一栏。</summary>
    [Fact]
    public void 换人与确认那两排放得进左边的宽()
    {
        Assert.True(2 * AttributesPageLayout.ButtonWidthFor(3) + AttributesPageLayout.ButtonGap <= AttributesPageLayout.LeftWidth);
        Assert.True(
            AttributesPageLayout.ButtonWidthFor(2) + AttributesPageLayout.ButtonGap + AttributesPageLayout.ButtonWidthFor(4)
                <= AttributesPageLayout.LeftWidth);
    }

    /// <summary>经验条在左边那一栏里，填充有长度可露。</summary>
    [Fact]
    public void 经验条放得进左边的宽()
    {
        Assert.True(AttributesPageLayout.ExperienceBarWidth <= AttributesPageLayout.LeftWidth);
        Assert.True(HudLayout.GaugeFillMaxLength(AttributesPageLayout.ExperienceBarWidth) > 0);
    }

    /// <summary>
    /// 照工程里的文本表与角色拼出来的左边那几行放得进左边的宽，经验条上弹的那一句连同小窗的内边距也是；右边面板那几行一行放得下。
    /// 都升到最高一级、每一项都加到上限也一样。
    /// </summary>
    [Fact]
    public void 工程里拼出来的每一行都放得下()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var text = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
        var combat = ShippedCombat.Content();
        var config = combat.Config.Growth;

        foreach (var who in combat.Characters.Values)
        {
            var top = CharacterGrowth.Start(who).Gain(int.MaxValue / 2, config).After;
            string[] left =
            [
                AttributesPage.TitleLine(who, top, text),
                AttributesPage.PointsLine(top with { UnspentAttributePoints = 999, UnspentCombatTalentPoints = 99 }, text),
            ];
            Assert.All(left, line => Assert.True(Width(line) <= AttributesPageLayout.LeftWidth, $"左边这一行写不下：{line}"));

            // 数最长的那一句：差一点升到最高一级。
            var almost = top with { Level = config.MaxLevel - 1, Experience = config.ExperienceToNext[^1] - 1 };
            string[] tips = [AttributesPage.ExperienceTip(almost, config, text), AttributesPage.ExperienceTip(top, config, text)];
            Assert.All(tips, tip => Assert.True(
                Width(tip) + (2 * GameMenuLayout.TabNamePadding) <= AttributesPageLayout.LeftWidth, $"经验条上的小窗比左边那一栏宽：{tip}"));

            var maxed = new CharacterAttributes
            {
                Strength = config.AttributeMax,
                Agility = config.AttributeMax,
                Constitution = config.AttributeMax,
                Intellect = config.AttributeMax,
            };
            Assert.All(
                AttributesPage.PanelLines(who, maxed, combat, text),
                line => Assert.True(Width(line) <= AttributesPageLayout.PanelTextWidth, $"右边这一行一行写不下：{line}"));
        }
    }

    /// <summary>宽松地估一行多宽：汉字与全角符号按一个字宽，数字、字母与半角符号按半个字宽。</summary>
    private static int Width(string line) => line.Sum(c => c < 0x80 ? UIMetrics.FontSize / 2 : UIMetrics.FontSize);
}
