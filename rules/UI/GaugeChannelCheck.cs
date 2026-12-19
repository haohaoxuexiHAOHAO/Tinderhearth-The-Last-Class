namespace Tinderhearth.Rules.UI;

/// <summary>
/// 资源条的槽里放填充的那一片在不在该在的地方：照那一档颜色（<see cref="HudPalette.GaugeChannel"/>）认，认出来的要正好是
/// 槽的四边各让 <see cref="HudLayout.GaugeChannelInsetX"/>、<see cref="HudLayout.GaugeChannelInsetY"/> 围出的那一块。
/// </summary>
/// <remarks>
/// 填充照那两个边距摆，不照图去找。作者重画槽时那一片换了档或挪了地方，填充就会压到槽的边上、或者露出一截空槽，而那不报错 ——
/// 所以载入时拿槽那张图认一遍，对不上当场报，说清认出来的是哪一块、该是哪一块。
/// </remarks>
public static class GaugeChannelCheck
{
    /// <summary>一张宽 <paramref name="width"/>、高 <paramref name="height"/> 的槽哪里不对；对就是 <c>null</c>。</summary>
    /// <param name="piece">素材资源里那一格叫什么，报错时用，如 <c>hud/bar_track</c>。</param>
    /// <param name="width">槽那张图多宽。</param>
    /// <param name="height">槽那张图多高。</param>
    /// <param name="isChannel">(x, y) 那一格是不是那一档颜色。</param>
    public static string? ProblemOf(string piece, int width, int height, Func<int, int, bool> isChannel)
    {
        ArgumentNullException.ThrowIfNull(isChannel);
        var left = HudLayout.GaugeChannelInsetX;
        var top = HudLayout.GaugeChannelInsetY;
        var right = width - HudLayout.GaugeChannelInsetX;
        var bottom = height - HudLayout.GaugeChannelInsetY;
        var want = $"({left},{top}) 起、{Math.Max(0, right - left)}×{Math.Max(0, bottom - top)}";

        var found = 0;
        var inside = 0;
        int x0 = width, y0 = height, x1 = 0, y1 = 0;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (!isChannel(x, y))
                {
                    continue;
                }

                found++;
                inside += x >= left && x < right && y >= top && y < bottom ? 1 : 0;
                x0 = Math.Min(x0, x);
                y0 = Math.Min(y0, y);
                x1 = Math.Max(x1, x + 1);
                y1 = Math.Max(y1, y + 1);
            }
        }

        if (found == 0)
        {
            return $"资源条的槽 {piece} 里认不出放填充的那一片（色板 {HudPalette.GaugeChannel.Name}）"
                + $" —— 重画那张槽时，放填充的那一片要照旧画成这一档，在 {want}";
        }

        return found == inside && inside == (right - left) * (bottom - top)
            ? null
            : $"资源条的槽 {piece} 里放填充的那一片是 ({x0},{y0}) 起、{x1 - x0}×{y1 - y0}（{found} 格），代码照 {want} 摆填充"
                + " —— 重画那张槽时，放填充的那一片照旧画成一整块、放在那里";
    }
}
