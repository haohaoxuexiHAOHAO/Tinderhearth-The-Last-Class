namespace Tinderhearth.Rules.UI;

/// <summary>
/// 掉血那几种生效那一下按层数分的四档与轻重，与镜头拉近多少（工作区根 desc/战斗规则.md 的「状态在身上的样子」）：
/// 1–5 层第 1 档、6–10 层第 2 档、11–15 层第 3 档、16 层以上第 4 档；前两档轻、后两档重。
/// 拉近时一个游戏像素在屏幕上多占一个（轻）或两个（重），像素保持整齐。
/// </summary>
public static class StatusTrigger
{
    /// <summary>触发图多大，像素：四档一样大（设计仓 production/像素绘制原则.md 的「战斗表现」）。</summary>
    public const int PictureSize = 32;

    /// <summary>几档。</summary>
    public const int Tiers = 4;

    // 每一档到几层为止：第 4 档没有上限。
    private const int LayersPerTier = 5;

    /// <summary>那一刻身上几层是第几档，从 1 数。</summary>
    public static int TierOf(int layers)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(layers, 1);
        return Math.Min(Tiers, ((layers - 1) / LayersPerTier) + 1);
    }

    /// <summary>这一档重不重：后两档重，拉得更近、停得更久。</summary>
    public static bool IsHeavy(int tier)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(tier, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(tier, Tiers);
        return tier > Tiers / 2;
    }

    /// <summary>
    /// 拉近时镜头的缩放：平时一个游戏像素在屏幕上占 <paramref name="stretchScale"/> 个像素，轻的多占一个、重的多占两个。
    /// 例如 1280×720 的窗口里平时占 2 个，轻的是 1.5 倍，重的是 2 倍。
    /// </summary>
    /// <param name="stretchScale">平时一个游戏像素占几个屏幕像素，整数倍拉伸，至少 1。</param>
    /// <param name="heavy">重不重。</param>
    public static double ZoomFor(int stretchScale, bool heavy)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(stretchScale, 1);
        return (stretchScale + (heavy ? 2 : 1)) / (double)stretchScale;
    }

    /// <summary>
    /// 一种状态的触发图配得对不对，一处一行：勾了暂无就四张都空着；没勾就四张都要有、都是 <see cref="PictureSize"/> 见方。
    /// </summary>
    /// <param name="what">报错里写的「哪一份」。</param>
    /// <param name="notDrawnYet">勾了暂无没有。</param>
    /// <param name="sizes">四张各多大，照第 1 到第 4 档；空着是 <c>null</c>。</param>
    public static IReadOnlyList<string> PictureProblems(string what, bool notDrawnYet, IReadOnlyList<PixelSize?> sizes)
    {
        ArgumentNullException.ThrowIfNull(sizes);
        var problems = new List<string>();
        for (var i = 0; i < Tiers; i++)
        {
            var size = i < sizes.Count ? sizes[i] : null;
            if (notDrawnYet && size is not null)
            {
                problems.Add($"{what}勾了 Not Drawn Yet（暂无），第 {i + 1} 档又配了图 —— 画好了就去掉暂无，还没画就把四张都清空");
            }
            else if (!notDrawnYet && size is null)
            {
                problems.Add($"{what}第 {i + 1} 档没配图 —— 还没画就勾上 Not Drawn Yet（暂无）");
            }
            else if (size is { } drawn && (drawn.Width != PictureSize || drawn.Height != PictureSize))
            {
                problems.Add($"{what}第 {i + 1} 档那张图是 {drawn.Width}×{drawn.Height}，要正好 {PictureSize}×{PictureSize}");
            }
        }

        return problems;
    }
}
