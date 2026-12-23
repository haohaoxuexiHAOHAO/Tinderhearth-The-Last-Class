namespace Tinderhearth.Rules.UI;

/// <summary>
/// 分几种颜色画的那几个记号：按游戏像素一格一格画好，着色器照着画（代码仓 src/World/Combat/StatusParticles.cs）。
/// 一格一个字：「.」不画，「a」「b」「c」是那一份 Colors 的第一、二、三个。
/// </summary>
/// <remarks>
/// 画法照作者画的同一类图：星星照眩晕图标上那几颗小星，中间一点亮；
/// 小闪电照麻痹的触发图，亮的一边、暗的一边，两像素宽，一级一级往下折；气泡照讨伐时头顶说话的那个气泡，
/// 边与羊皮纸的底，叉用沉默图标的红；裂开的盾照露出破绽的图标，裂成两半，右边那半往下错一格。
/// 漩涡与框角是算出来的，不在这里画。
/// </remarks>
public static class StatusGlyphs
{
    /// <summary>星星，转到前面那一半时画它：锚点在正中。</summary>
    public static StatusGlyph Star { get; } = new(2, 2, ["..a..", ".aba.", "abbba", ".aba.", "..a.."]);

    /// <summary>星星转到后面那一半时画这一颗小的，像离得远：锚点在正中。</summary>
    public static StatusGlyph StarBack { get; } = new(1, 1, [".a.", "aba", ".a."]);

    /// <summary>小闪电：锚点在正中。</summary>
    public static StatusGlyph Bolt { get; } = new(2, 3, ["...ab", "..ab.", ".ab..", "..aab", "...ab", "..ab.", ".ab.."]);

    /// <summary>说话的气泡，里面一个叉，尾巴在左下朝着他的头：锚点在左上角。</summary>
    public static StatusGlyph Bubble { get; } = new(0, 0,
    [
        ".aaaaaaa.",
        "abbbbbbba",
        "abcbbbcba",
        "abbcbcbba",
        "abbbcbbba",
        "abbcbcbba",
        "abcbbbcba",
        "abaaaaaa.",
        "aa.......",
    ]);

    /// <summary>裂成两半的盾：锚点在上沿正中那一道缝上。</summary>
    public static StatusGlyph BrokenShield { get; } = new(4, 0,
    [
        "aaaa.....",
        "acba.aaaa",
        "abba.acba",
        "abba.abba",
        ".aba.abba",
        "..aa.aba.",
        "...a.aa..",
        ".....a...",
    ]);

    /// <summary>画好了的那几个，着色器照这个先后生成。</summary>
    public static IReadOnlyList<(string Name, StatusGlyph Glyph)> All { get; } =
    [
        ("star", Star), ("star_back", StarBack), ("bolt", Bolt), ("bubble", Bubble), ("broken_shield", BrokenShield),
    ];

    /// <summary>
    /// 分几种颜色画的那几样各要哪几个颜色，照 Colors 里的先后；别的形状一颗一个颜色、照它的动法换，是 <c>null</c>。
    /// </summary>
    public static IReadOnlyList<string>? ColorsOf(StatusShape shape) => shape switch
    {
        StatusShape.Brackets or StatusShape.BigBrackets => ["外沿", "里面"],
        StatusShape.Bubble => ["边", "底", "叉"],
        StatusShape.Vortex => ["外圈", "里圈"],
        StatusShape.BrokenShield => ["边", "底", "亮的那一点"],
        StatusShape.Star => ["身子", "亮心"],
        StatusShape.Bolt => ["亮的那一边", "暗的那一边"],
        _ => null,
    };
}

/// <summary>一个画好的记号：锚点（摆的那一点落在第几列、第几行）与一行一行的格子，每行一样长、最多 15 格。</summary>
public sealed class StatusGlyph
{
    // 着色器里一行存一个整数，一格两位：15 格是 30 位，不碰符号位。
    private const int MaxWidth = 15;

    /// <param name="anchorX">摆的那一点落在第几列，从 0 数。</param>
    /// <param name="anchorY">落在第几行。</param>
    /// <param name="rows">一行一个字符串：「.」不画，「a」「b」「c」是第几个颜色。</param>
    public StatusGlyph(int anchorX, int anchorY, IReadOnlyList<string> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0 || rows[0].Length is 0 or > MaxWidth || rows.Any(row => row.Length != rows[0].Length))
        {
            throw new ArgumentException($"记号要至少一行，每行一样长、1 到 {MaxWidth} 格", nameof(rows));
        }

        var stray = rows.SelectMany(row => row).Where(ch => ch is not ('.' or 'a' or 'b' or 'c')).Distinct().ToList();
        if (stray.Count > 0)
        {
            throw new ArgumentException($"记号里只许写 . a b c，写了「{string.Join("」「", stray)}」", nameof(rows));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(anchorX);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(anchorX, rows[0].Length);
        ArgumentOutOfRangeException.ThrowIfNegative(anchorY);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(anchorY, rows.Count);
        (AnchorX, AnchorY, Rows) = (anchorX, anchorY, [.. rows]);
    }

    /// <summary>摆的那一点落在第几列。</summary>
    public int AnchorX { get; }

    /// <summary>摆的那一点落在第几行。</summary>
    public int AnchorY { get; }

    /// <summary>一行一行的格子。</summary>
    public IReadOnlyList<string> Rows { get; }

    /// <summary>几格宽。</summary>
    public int Width => Rows[0].Length;

    /// <summary>几行高。</summary>
    public int Height => Rows.Count;

    /// <summary>用到第几个颜色为止：1 是只用第一个。</summary>
    public int ColorsUsed => Rows.SelectMany(row => row).Max(Code);

    /// <summary>着色器里一行存成一个整数：第 x 格在第 2x、2x+1 两位，0 不画，1 起是第几个颜色。</summary>
    public IReadOnlyList<int> Encoded() => [.. Rows.Select(row => row.Select((ch, x) => Code(ch) << (2 * x)).Sum())];

    private static int Code(char ch) => ch switch
    {
        'a' => 1,
        'b' => 2,
        'c' => 3,
        _ => 0,
    };
}
