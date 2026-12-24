namespace Tinderhearth.Rules.UI;

/// <summary>
/// 分几种颜色画的那几个记号：按游戏像素一格一格画好，着色器照着画（代码仓 src/World/Combat/StatusParticles.cs）。
/// 一格一个字：「.」不画，「a」到「e」是那一份 Colors 的第一到第五个。
/// </summary>
/// <remarks>
/// 画法照作者画的同一类图：星星照眩晕图标上那几颗小星，中间一点亮；
/// 小闪电照麻痹的触发图，亮的一边、暗的一边，两像素宽，一级一级往下折；气泡照讨伐时头顶说话的那个气泡，
/// 边与羊皮纸的底，叉用沉默图标的红；裂开的盾照露出破绽的图标，裂成两半，右边那半往下错一格。
/// 火苗照灼烧第 1 档触发图：小的照两边那两簇，大的照中间那一簇，红的外沿、橙的身子、黄的芯在底下，尖往一边歪。
/// 毒泡小、中、大三颗照作者交的三张模板逐格抄（工作区根 art-source/self-material/status-fx/poison-bubble/ 的 template1–3）：
/// 外沿最暗，左下暗一面，右上亮一面，大的那颗身子亮一档；他改了模板就照着重抄。血珠照流血触发图里那几颗，亮的那一点在左上。
/// 破开的小点与溅开的外圈用身子的颜色，深色的地上也看得见。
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

    /// <summary>火苗刚长出来、快缩没了时的那一小簇：锚点在底边，尖往右歪，在左边时左右翻过来。</summary>
    public static StatusGlyph FlameTiny { get; } = new(1, 3, ["..a", ".aa", "aba", "bca"]);

    /// <summary>火苗烧着时，与 <see cref="FlameMidB"/> 轮着换，看着在晃：锚点在底边正中。</summary>
    public static StatusGlyph FlameMidA { get; } = new(2, 5, ["...a.", "..aa.", ".aba.", "abba.", "abcba", "abcca"]);

    /// <summary>火苗烧着时的另一张：尖挪了一格。</summary>
    public static StatusGlyph FlameMidB { get; } = new(2, 5, ["....a", "...a.", "..aa.", ".abba", "abcba", "abcca"]);

    /// <summary>重的那两档烧着时的大火苗，与 <see cref="FlameBigB"/> 轮着换：锚点在底边。</summary>
    public static StatusGlyph FlameBigA { get; } = new(3, 7,
        [".....aa", "...aaa.", "..aaba.", ".aabba.", ".abba..", "abbca..", "abcca..", "abcccca"]);

    /// <summary>大火苗的另一张。</summary>
    public static StatusGlyph FlameBigB { get; } = new(3, 7,
        ["....a..", "...aa..", "..aaba.", ".aabba.", ".abbba.", "abbcba.", "abccca.", "abcccca"]);

    /// <summary>毒泡刚冒出来时的小一颗，4×4，照作者的模板 template1 逐格抄。锚点在正中偏左上。</summary>
    public static StatusGlyph BlobSmall { get; } = new(1, 1, [".aa.", "acea", "abba", ".aa."]);

    /// <summary>毒泡飘起来之后，6×6，照作者的模板 template2 逐格抄。锚点在正中偏左上。</summary>
    public static StatusGlyph BlobMid { get; } = new(2, 2,
        ["..aa..", ".acea.", "acccea", "abccea", ".abba.", "..aa.."]);

    /// <summary>重的那两档的大毒泡，8×8，照作者的模板 template3 逐格抄：身子比小的、中的亮一档。锚点在正中偏左上。</summary>
    public static StatusGlyph BlobBig { get; } = new(3, 3,
        ["..aaaa..", ".adeeea.", "abddeeea", "abddddea", "abddddea", "adbbddda", ".addbba.", "..aaaa.."]);

    /// <summary>毒泡刚破开：四个小点。锚点在正中。</summary>
    public static StatusGlyph PopNear { get; } = new(2, 2, ["c...c", ".....", ".....", ".....", "c...c"]);

    /// <summary>破开的四个小点散远一格：锚点在正中。</summary>
    public static StatusGlyph PopFar { get; } = new(3, 3,
        ["c.....c", ".......", ".......", ".......", ".......", ".......", "c.....c"]);

    /// <summary>往下掉的血珠：锚点在正中。</summary>
    public static StatusGlyph DropSmall { get; } = new(1, 2, [".a.", ".a.", "aca", "aba", ".a."]);

    /// <summary>重的那两档的大血珠：锚点在正中。</summary>
    public static StatusGlyph DropBig { get; } = new(2, 3, ["..a..", ".aba.", "acbba", "abbba", ".aba.", "..a.."]);

    /// <summary>血珠落到脚边那一下溅开：锚点在底下那一行正中。</summary>
    public static StatusGlyph SplashNear { get; } = new(2, 1, ["a...a", ".aba."]);

    /// <summary>溅开的往外散一格，就快没了：锚点在正中。</summary>
    public static StatusGlyph SplashFar { get; } = new(3, 0, ["b.....b"]);

    /// <summary>画好了的那几个，着色器照这个先后生成。</summary>
    public static IReadOnlyList<(string Name, StatusGlyph Glyph)> All { get; } =
    [
        ("star", Star), ("star_back", StarBack), ("bolt", Bolt), ("bubble", Bubble), ("broken_shield", BrokenShield),
        ("flame_tiny", FlameTiny), ("flame_mid_a", FlameMidA), ("flame_mid_b", FlameMidB),
        ("flame_big_a", FlameBigA), ("flame_big_b", FlameBigB),
        ("blob_small", BlobSmall), ("blob_mid", BlobMid), ("blob_big", BlobBig), ("pop_near", PopNear), ("pop_far", PopFar),
        ("drop_small", DropSmall), ("drop_big", DropBig), ("splash_near", SplashNear), ("splash_far", SplashFar),
    ];

    /// <summary>
    /// 分几种颜色画的那几样各要哪几个颜色，照 Colors 里的先后；别的形状一颗一个颜色、照它的动法换，是 <c>null</c>。
    /// </summary>
    public static IReadOnlyList<string>? ColorsOf(StatusShape shape) => shape switch
    {
        StatusShape.Brackets or StatusShape.BigBrackets => ["外沿", "里面暗的那一档", "里面中间那一档", "里面亮的那一档"],
        StatusShape.Bubble => ["边", "底", "叉"],
        StatusShape.Vortex => ["外圈", "里圈"],
        StatusShape.BrokenShield => ["边", "底", "亮的那一点"],
        StatusShape.Star => ["身子", "亮心"],
        StatusShape.Bolt => ["亮的那一边", "暗的那一边"],
        StatusShape.Flame => ["外沿", "身子", "芯"],
        StatusShape.Blob => ["外沿", "暗的那一面", "小泡与中泡的身子", "大泡的身子", "亮的那一面"],
        StatusShape.Drop => ["外沿", "身子", "亮的那一点"],
        _ => null,
    };
}

/// <summary>一个画好的记号：锚点（摆的那一点落在第几列、第几行）与一行一行的格子，每行一样长、最多 10 格。</summary>
public sealed class StatusGlyph
{
    /// <summary>一格的字：「.」不画，后面几个依次是那一份 Colors 的第一、二……个。</summary>
    public const string Codes = ".abcde";

    /// <summary>一格占着色器里几位：要装得下 <see cref="Codes"/> 那么多种。</summary>
    public const int BitsPerCell = 3;

    // 着色器里一行存一个整数，一格三位：10 格是 30 位，不碰符号位。
    private const int MaxWidth = 10;

    /// <param name="anchorX">摆的那一点落在第几列，从 0 数。</param>
    /// <param name="anchorY">落在第几行。</param>
    /// <param name="rows">一行一个字符串：「.」不画，「a」到「e」是第几个颜色。</param>
    public StatusGlyph(int anchorX, int anchorY, IReadOnlyList<string> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0 || rows[0].Length is 0 or > MaxWidth || rows.Any(row => row.Length != rows[0].Length))
        {
            throw new ArgumentException($"记号要至少一行，每行一样长、1 到 {MaxWidth} 格", nameof(rows));
        }

        var stray = rows.SelectMany(row => row).Where(ch => !Codes.Contains(ch)).Distinct().ToList();
        if (stray.Count > 0)
        {
            throw new ArgumentException($"记号里只许写 {string.Join(" ", Codes.ToCharArray())}，写了「{string.Join("」「", stray)}」", nameof(rows));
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

    /// <summary>
    /// 摆在一格的旁边、里边挨着那一格时，锚点离那一格几列：摆在左边是宽减锚点那一列，右边是锚点那一列加 1。
    /// 宽是双数的记号锚点偏左，两边让的不一样多。
    /// </summary>
    /// <param name="left">摆在那一格的左边。</param>
    public int BesideOffset(bool left) => left ? Width - AnchorX : AnchorX + 1;

    /// <summary>着色器里一行存成一个整数：第 x 格从第 3x 位起占三位，0 不画，1 起是第几个颜色。</summary>
    public IReadOnlyList<int> Encoded() => [.. Rows.Select(row => row.Select((ch, x) => Code(ch) << (BitsPerCell * x)).Sum())];

    private static int Code(char ch) => Codes.IndexOf(ch, StringComparison.Ordinal) is var index and > 0 ? index : 0;
}
