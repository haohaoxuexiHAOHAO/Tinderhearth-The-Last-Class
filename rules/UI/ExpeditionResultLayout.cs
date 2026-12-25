namespace Tinderhearth.Rules.UI;

/// <summary>
/// 结算那一屏怎么排：外框与委托板那一页一样大；页顶一张画好的结局小图，右边两行字；中间一块按整行滚的行，一行一样，
/// 左边一列写是什么、右边写多少，几组之间空一行；去了的人一人一块，一排几块；右下角一个按钮。
/// </summary>
/// <remarks>
/// 这是先排的那一版，作者没给参考图：照设计仓 design/界面系统.md 的「出征结束那一屏」一节里的先后排，作者实机看了再改这里的数。
/// 三组之间空一行、不加小标题：付了什么（时间、精力），拿到了什么与冒险评级，没成的才有丢了什么。
/// 经验与精力那一行一样一人一块、一排几块，同一个人在同一列；这一趟升了级的那一块多一行写升到几级。名册里有学生没出战时，
/// 经验下面再一行写他们补了多少，也是一人一块。
///
/// 中间那一块看得见几行是定的（<see cref="BodyLines"/>），行多了按整行往下滚（<see cref="LineScroll"/>，规则在设计仓
/// reference/godot/文字与文本框.md 的「字放不下：对话框分页，别处按整行滚」）：带的人多、都升了级又没成的那一趟也读得全，框不跟着变大。
/// 每一行一样高（<see cref="LineScroll.LineStep"/>），一共几行照这一趟的账算（<see cref="LinesOf"/>），不量像素。
/// 这里的算式与代码仓 <c>src/UI/ExpeditionResultPanel.cs</c> 里那几层容器逐项对应：那边改了间距或加了一行，这里要跟着改。
/// </remarks>
public static class ExpeditionResultLayout
{
    /// <summary>外框多宽，与委托板那一页一样：出征那几页看着是同一种面板。</summary>
    public const int FrameWidth = CommissionBoardLayout.FrameWidth;

    /// <summary>外框多高。</summary>
    public const int FrameHeight = CommissionBoardLayout.FrameHeight;

    /// <summary>浅底里放得下多宽。</summary>
    public const int ContentWidth = CommissionBoardLayout.ContentWidth;

    /// <summary>浅底里放得下多高。</summary>
    public const int ContentHeight = CommissionBoardLayout.ContentHeight;

    /// <summary>页顶多高：那张结局小图，右边两行字正好一样高。</summary>
    public const int HeaderHeight = UIMetrics.IconLarge;

    /// <summary>结局小图与右边那两行之间。</summary>
    public const int MarkGap = UIMetrics.Grid;

    /// <summary>页顶、中间那一块与最下面那个按钮之间：两组之间那一档。</summary>
    public const int GroupGap = 2 * UIMetrics.Grid;

    /// <summary>左边那一列多宽：放得下四个字（「钱与物品」「冒险评级」）。</summary>
    public const int LabelColumnWidth = 6 * UIMetrics.Grid;

    /// <summary>左边那一列与右边之间。</summary>
    public const int ColumnGap = UIMetrics.Grid;

    /// <summary>中间那一块一行多宽：浅底的宽减去右边一直留着的细滚动条那一列。</summary>
    public static int RowWidth => LineScroll.TextWidth(ContentWidth);

    /// <summary>右边多宽。</summary>
    public static int ValueColumnWidth => RowWidth - LabelColumnWidth - ColumnGap;

    /// <summary>精力与经验那几行一排几人。</summary>
    public const int MemberColumns = 4;

    /// <summary>一人与下一人之间：两样之间那一档，看得出哪个数是谁的。</summary>
    public const int MemberGap = 2 * UIMetrics.Grid;

    /// <summary>一人那一块多宽：一排几块加上块间距正好不超过右边的宽。</summary>
    public static int MemberWidth => (ValueColumnWidth - ((MemberColumns - 1) * MemberGap)) / MemberColumns;

    /// <summary>最下面那个按钮多高。</summary>
    public const int ButtonHeight = BagPageLayout.ButtonHeight;

    /// <summary>中间那一块看得见几行：浅底的高去掉页顶、按钮与它们之间的两段，能放几整行就放几行。</summary>
    public const int BodyLines = (ContentHeight - HeaderHeight - (2 * GroupGap) - ButtonHeight) / LineScroll.LineStep;

    /// <summary>中间那一块多高：看得见的行数乘一行多高，滚到底时最上面那一行也完整。</summary>
    public const int BodyHeight = BodyLines * LineScroll.LineStep;

    /// <summary><paramref name="members"/> 个人在精力那一行排成几排。</summary>
    public static int MemberRows(int members)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(members, 1);
        return (members + MemberColumns - 1) / MemberColumns;
    }

    /// <summary>经验那种一人一块的几排一共几行：照先后一排几块，一排里有人升了级就占两行。一个人都没有是 0。</summary>
    /// <param name="leveledUp">每个人这一趟升没升级，照块的先后。</param>
    public static int GridLines(IReadOnlyList<bool> leveledUp)
    {
        ArgumentNullException.ThrowIfNull(leveledUp);
        return leveledUp.Chunk(MemberColumns).Sum(row => row.Any(up => up) ? 2 : 1);
    }

    /// <summary>
    /// 中间那一块一共几行：付了什么（时间一行、精力几排），空一行，拿到了什么（钱与物品、它下面每个人拿到的那几行、经验几排、名册里有学生没出战时他们那几排、
    /// 押金、冒险评级），没成的再空一行写丢了什么。
    /// </summary>
    /// <param name="members">去了几个人，主角算在内。</param>
    /// <param name="leveledUp">去了的每个人这一趟升没升级，照精力那一行的先后，正好 <paramref name="members"/> 项。</param>
    /// <param name="homeLeveledUp">没出战的每个学生升没升级；一个都没有就没有那一行。</param>
    /// <param name="lost">有没有丢了什么那一行：委托完成没有。</param>
    /// <param name="lootLines">钱与物品下面那几块一共折成几行（<see cref="Combat.ExpeditionResultPage.LootLines"/>）。</param>
    public static int LinesOf(int members, IReadOnlyList<bool> leveledUp, IReadOnlyList<bool> homeLeveledUp, bool lost, int lootLines = 0)
    {
        ArgumentNullException.ThrowIfNull(leveledUp);
        ArgumentNullException.ThrowIfNull(homeLeveledUp);
        ArgumentOutOfRangeException.ThrowIfNegative(lootLines);
        if (leveledUp.Count != members)
        {
            throw new ArgumentException($"去了 {members} 个人，经验却给了 {leveledUp.Count} 块", nameof(leveledUp));
        }

        var paid = 1 + MemberRows(members);
        var gained = 1 + lootLines + GridLines(leveledUp) + GridLines(homeLeveledUp) + 1 + 1;
        return paid + 1 + gained + (lost ? 2 : 0);
    }

    /// <summary>钱与物品下面那几块一行最多几个字：右边那一列多宽，一个字照一个全角字算，宁可早折不出界。</summary>
    public static int LootCharsPerLine => ValueColumnWidth / UIMetrics.FontSize;
}
