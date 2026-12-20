namespace Tinderhearth.Rules.UI;

/// <summary>
/// 右上角那一块：作者画的一整张（素材资源里 <c>hud/day_panel</c>），139×52 原样用、不拉；代码在图上几格里盖这一季的图标、
/// 写第几天与时刻、写金银铜三个数。几格在哪照那张图量出来，坐标从那张图的左上角数起。
/// </summary>
/// <remarks>
/// 每一格放什么写在设计仓 design/界面系统.md 的「抬头显示」。天气格现在不盖：
/// 天气还没有时画晴，作者那张图上那一格画的正是晴（与天气图标表上晴那一格逐像素一样，实测）；天气那一套落地时照这一格盖。
/// 钱袋与三枚币画在图上，数照币左边那一段右对齐、贴着那枚币。作者换图时这里的数跟着量一遍。
/// </remarks>
public static class DayPanelLayout
{
    /// <summary>那一张多宽。</summary>
    public const int Width = 139;

    /// <summary>那一张多高。</summary>
    public const int Height = 52;

    /// <summary>金币那一格写到几：四位数正好放满那一格，再多写这个数。准数看背包页。</summary>
    public const int GoldShownMax = 9999;

    /// <summary>季节格：这一季的图标盖在这里，小图标那么大。</summary>
    public static HudRect Season { get; } = new(7, 9, UIMetrics.IconSmall, UIMetrics.IconSmall);

    /// <summary>天气格：作者那张图上画着晴。天气那一套落地之前不盖。</summary>
    public static HudRect Weather { get; } = new(26, 9, UIMetrics.IconSmall, UIMetrics.IconSmall);

    /// <summary>上面那条字条里写第几天与时刻的那一块，字居中。「第 30 天 23:50」墨宽 81，放得下。</summary>
    public static HudRect DayLine { get; } = new(46, 9, 85, UIMetrics.LineHeight);

    /// <summary>
    /// 下面那条字条里金币左边那一段，数右对齐、贴着金币。四位数墨宽 23，正好放满金币前面那 23 列。
    /// </summary>
    /// <remarks>
    /// 这三段都比币前面那一截多一列，压在币最左边那一列上：右对齐排的是字的步宽，每个数字右边带一列空，那一列落在币上、不画东西，
    /// 墨就正好贴着币。不多这一列的话，四位数的第一列被截掉（实测）。
    /// </remarks>
    public static HudRect Gold { get; } = new(24, 29, 24, UIMetrics.LineHeight);

    /// <summary>银币左边那一段，数右对齐、贴着银币。最多两位，墨宽 11。多一列的理由同 <see cref="Gold"/>。</summary>
    public static HudRect Silver { get; } = new(61, 29, 21, UIMetrics.LineHeight);

    /// <summary>铜币左边那一段，数右对齐、贴着铜币。最多两位，墨宽 11。多一列的理由同 <see cref="Gold"/>。</summary>
    public static HudRect Copper { get; } = new(95, 29, 22, UIMetrics.LineHeight);

    /// <summary>代码盖图、写字的那几格，给测试核放不放得进那一张、两两重不重叠。</summary>
    public static IReadOnlyList<HudRect> Cells { get; } = [Season, Weather, DayLine, Gold, Silver, Copper];
}
