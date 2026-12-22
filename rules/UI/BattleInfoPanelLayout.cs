namespace Tinderhearth.Rules.UI;

/// <summary>
/// 讨伐那一屏左上角那一块：作者画的一整张（素材资源里 <c>hud/battle_info_panel</c>），131×32 原样用、不拉；代码在前面三个空格里
/// 放天气、白天黑夜与这一条委托的特性的图标，在后面那一块羊皮纸上写第几轮。几格在哪照那张图量出来，坐标从那张图的左上角数起。
/// 不画特性时（平常，讨伐那一间屋没有委托）换成第三个空格填上了的那一张（<c>hud/battle_info_panel_no_trait</c>），别的格子在同一处。
/// </summary>
/// <remarks>
/// 空格在那张图上是透明的，小图标盖上去正好填满；羊皮纸那一块是一色铺满的。有测试拿那两张逐像素对这几格，作者换图时这里的数跟着量一遍。
/// 每一格放什么写在设计仓 design/界面系统.md 的「抬头显示」。
/// </remarks>
public static class BattleInfoPanelLayout
{
    /// <summary>那一张多宽。</summary>
    public const int Width = 131;

    /// <summary>那一张多高。</summary>
    public const int Height = 32;

    /// <summary>天气格：这一场的天气图标盖在这里，小图标那么大。</summary>
    public static HudRect Weather { get; } = new(7, 9, UIMetrics.IconSmall, UIMetrics.IconSmall);

    /// <summary>白天黑夜那一格，小图标那么大。</summary>
    public static HudRect DayPhase { get; } = new(26, 9, UIMetrics.IconSmall, UIMetrics.IconSmall);

    /// <summary>委托特性那一格，小图标那么大：画这一趟那一条委托的特性；不画特性时那一张上这一格是填满的，什么都不放。</summary>
    public static HudRect Trait { get; } = new(45, 9, UIMetrics.IconSmall, UIMetrics.IconSmall);

    /// <summary>羊皮纸那一块里写第几轮，字居中。「第 999 轮」墨宽 54，放得下。</summary>
    public static HudRect Round { get; } = new(65, 9, 58, UIMetrics.LineHeight);

    /// <summary>盖图标的那三格，照从左往右。</summary>
    public static IReadOnlyList<HudRect> IconCells { get; } = [Weather, DayPhase, Trait];

    /// <summary>代码盖图、写字的那几格，给测试核放不放得进那一张、两两重不重叠。</summary>
    public static IReadOnlyList<HudRect> Cells { get; } = [.. IconCells, Round];
}
