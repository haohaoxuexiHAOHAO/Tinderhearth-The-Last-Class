namespace Tinderhearth.Rules.UI;

/// <summary>
/// 角色信息面板怎么排：一圈说明框的浅色细框，上面一组是小头像与名字、HP 与 MP 一行、会的技能（一个图标加名字，几个一排），
/// 下面一块按整行滚的字写状态、属性与面板上的数，字右边一直留着细滚动条那一列。框摆在屏幕正中。
/// </summary>
/// <remarks>
/// 这是先排的那一版，作者没给参考图，搭法与技能说明框（<see cref="SkillInfoLayout"/>）同一套，间距照设计仓
/// production/界面绘制约定.md 的「排版：间距、行宽、行距与字色」；作者实机看了再改这里的数。
/// 这里的算式与代码仓 src/UI/CharacterInfoDialog.cs 里那几层容器逐项对应：那边改了间距或加了一行，这里要跟着改。
/// </remarks>
public static class CharacterInfoLayout
{
    /// <summary>字那一块一行放几个汉字。面板上一行写两项数，比说明框宽一点。</summary>
    public const int CharsPerLine = 22;

    /// <summary>字那一块多宽。</summary>
    public const int TextWidth = CharsPerLine * UIMetrics.FontSize;

    /// <summary>字那一块连同右边留给细滚动条的那一列多宽；上面那一组也照这个宽排。</summary>
    public const int BodyWidth = TextWidth + LineScroll.BarColumn;

    /// <summary>字那一块看得见几行。</summary>
    public const int VisibleLines = 11;

    /// <summary>字那一块多高：看得见的行数乘一行的高。</summary>
    public const int BodyHeight = VisibleLines * LineScroll.LineStep;

    /// <summary>框边到里面的字多远：框的内边距那一档。</summary>
    public const int Padding = UIMetrics.Grid;

    /// <summary>上面那一组里一行与下一行之间那一档。</summary>
    public const int HeaderRowGap = UIMetrics.Grid;

    /// <summary>图标与后面的名字之间空多少：组内那一档。小头像与技能图标都是一个小图标，直接放在框上、不加框。</summary>
    public const int IconGap = UIMetrics.ItemGap;

    /// <summary>名字那一行多宽：去掉左边的小头像与它后面那一段，照这个宽折行。</summary>
    public const int NameWidth = BodyWidth - UIMetrics.IconSmall - IconGap;

    /// <summary>技能的名字最长几个汉字：每一格照它留宽，于是一排几个、几排是定的。更长的名字由测试拦下。</summary>
    public const int SkillNameChars = 4;

    /// <summary>一个技能那一格多宽：图标、间距与最长的名字。</summary>
    public const int SkillWidth = UIMetrics.IconSmall + IconGap + (SkillNameChars * UIMetrics.FontSize);

    /// <summary>一个技能那一格多高：图标与一行字里高的那个。</summary>
    public const int SkillHeight = UIMetrics.IconSmall > UIMetrics.LineHeight ? UIMetrics.IconSmall : UIMetrics.LineHeight;

    /// <summary>同一排两个技能之间空多少：组里那一档。</summary>
    public const int SkillColumnGap = UIMetrics.Grid;

    /// <summary>两排技能之间空多少：组内那一档。</summary>
    public const int SkillRowGap = UIMetrics.ItemGap;

    /// <summary>上面那一组与下面那一块字之间：两组之间那一档。</summary>
    public const int GroupGap = 2 * UIMetrics.Grid;

    /// <summary>框多宽。</summary>
    public const int FrameWidth = BodyWidth + (2 * Padding);

    /// <summary>一排放几个技能：照那一组的宽能放几格就放几格。</summary>
    public static int SkillColumns => (BodyWidth + SkillColumnGap) / (SkillWidth + SkillColumnGap);

    /// <summary>会 <paramref name="skills"/> 个技能时排几排。</summary>
    public static int SkillRows(int skills)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(skills);
        return (skills + SkillColumns - 1) / SkillColumns;
    }

    /// <summary>会 <paramref name="skills"/> 个技能时框多高：名字一行、HP 与 MP 一行、几排技能，加上那一块字与中间的间距。</summary>
    public static int FrameHeight(int skills)
    {
        var rows = SkillRows(skills);
        var skillBlock = rows == 0 ? 0 : HeaderRowGap + (rows * SkillHeight) + ((rows - 1) * SkillRowGap);
        return (2 * Padding) + UIMetrics.LineHeight + HeaderRowGap + UIMetrics.LineHeight + skillBlock + GroupGap + BodyHeight;
    }

    /// <summary>会 <paramref name="skills"/> 个技能时框放不放得进一屏：四边各留一道安全边距。</summary>
    public static bool Fits(int skills) =>
        FrameWidth <= UIMetrics.BaseWidth - (2 * UIMetrics.SafeMargin)
            && FrameHeight(skills) <= UIMetrics.BaseHeight - (2 * UIMetrics.SafeMargin);
}
