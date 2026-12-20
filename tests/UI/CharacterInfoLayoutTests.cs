using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Tests.Combat;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 角色信息面板怎么排：字一行不超过 40 个汉字，那一块高是行距的整数倍，右边留着细滚动条那一列；会得最多的那个人的框也放得进一屏；
/// 每个技能的名字都放得进那一格。几个数是先排的那一版，这里只核它们守着的规矩。
/// </summary>
/// <remarks>放不下不报错：框顶出屏幕、名字被截一截，只在那个人被右键时才看得到。会几个技能、叫什么读工程里的数据。</remarks>
public class CharacterInfoLayoutTests
{
    [Fact]
    public void 字一行不超过40个汉字_宽照字数算_右边留着细滚动条那一列()
    {
        Assert.InRange(CharacterInfoLayout.CharsPerLine, 1, 40);
        Assert.Equal(CharacterInfoLayout.CharsPerLine * UIMetrics.FontSize, CharacterInfoLayout.TextWidth);
        Assert.Equal(0, CharacterInfoLayout.BodyHeight % LineScroll.LineStep);
        Assert.Equal(CharacterInfoLayout.TextWidth, LineScroll.TextWidth(CharacterInfoLayout.BodyWidth));
    }

    [Fact]
    public void 会得最多的那个人的框也放得进一屏()
    {
        var content = ShippedCombat.Content();
        var most = content.Characters.Values.Max(c => c.SkillIds.Count) + content.Config.CommonSkills.All.Count;

        Assert.True(
            CharacterInfoLayout.Fits(most),
            $"会 {most} 个技能时框 {CharacterInfoLayout.FrameWidth} × {CharacterInfoLayout.FrameHeight(most)}，一屏 {UIMetrics.BaseWidth} × {UIMetrics.BaseHeight}");
    }

    [Fact]
    public void 技能一排几个照宽算_多一排高一排加一道间距()
    {
        Assert.True(CharacterInfoLayout.SkillColumns >= 1);
        Assert.True(
            (CharacterInfoLayout.SkillColumns * CharacterInfoLayout.SkillWidth)
                + ((CharacterInfoLayout.SkillColumns - 1) * CharacterInfoLayout.SkillColumnGap)
            <= CharacterInfoLayout.BodyWidth);
        var columns = CharacterInfoLayout.SkillColumns;
        Assert.Equal(1, CharacterInfoLayout.SkillRows(columns));
        Assert.Equal(2, CharacterInfoLayout.SkillRows(columns + 1));
        Assert.Equal(
            CharacterInfoLayout.FrameHeight(columns) + CharacterInfoLayout.SkillHeight + CharacterInfoLayout.SkillRowGap,
            CharacterInfoLayout.FrameHeight(columns + 1));
    }

    [Fact]
    public void 每个技能的名字与未知都放得进那一格()
    {
        // 红在这里就是有个名字比那一格留的宽长了：加宽 SkillNameChars，再看框还放不放得进一屏。
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var text = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
        List<string> names =
        [
            .. ShippedCombat.Content().Skills.Values.Select(s => text[s.NameKey]),
            text[CharacterInfoBox.UnknownSkillKey],
        ];

        Assert.All(names, name => Assert.True(name.Length <= CharacterInfoLayout.SkillNameChars, $"「{name}」比那一格长"));
    }
}
