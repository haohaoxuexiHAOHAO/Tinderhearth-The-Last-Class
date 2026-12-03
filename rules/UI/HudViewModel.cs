namespace Tinderhearth.Rules.UI;

/// <summary>哪一条资源。它决定用哪张填充与标签图标，核资源条时也比对它；量与上限由视图模型带进来。</summary>
public enum HudGaugeKind
{
    /// <summary>
    /// 精力：经营侧当日一切行动的共同预算，进了战斗区域不变，所以只在基地与城区的 HUD 上（见
    /// <see cref="HudLayout.Gauges"/>）。
    /// </summary>
    DailyVigor,
}

/// <summary>
/// 一条资源条。
/// </summary>
/// <param name="Kind">哪一条，决定用哪张填充与标签图标。</param>
/// <param name="Label">这条资源叫什么，已经查过文本表的成品字符串。HUD 上的标签是一张迷你图标，这串字不画在 HUD 上。</param>
/// <param name="Current">当前值。</param>
/// <param name="Max">上限。</param>
/// <remarks>
/// <paramref name="Current"/> 和 <paramref name="Max"/> 是玩法数值，一律由调用方传入，界面层
/// 不去读设计仓 design/数值模型.md 的参数表。测试里注入假值。
/// </remarks>
public sealed record HudGauge(HudGaugeKind Kind, string Label, int Current, int Max)
{
    /// <summary>填充比例，钳在 0–1。上限为 0 时算 0 —— 不除零，也不显示成满格。</summary>
    public double Ratio => Max <= 0 ? 0.0 : Math.Clamp((double)Current / Max, 0.0, 1.0);
}

/// <summary>基地 HUD 要显示的东西：那支精力。随身栏另有它自己的本体（<see cref="CarrySlotBar"/>）。</summary>
/// <remarks>
/// 要这么一层是因为没有它的话，界面代码会顺手写一个数当精力上限。那个数不报错，只会在真玩法
/// 数值接进来的那天变成两份互相矛盾的事实。条数与种类在构造时核。
/// </remarks>
public sealed class BaseHudViewModel
{
    /// <summary>装一份基地视图模型。资源条对不上 <see cref="HudLayout.Gauges"/> 直接抛。</summary>
    public BaseHudViewModel(IReadOnlyList<HudGauge> gauges)
    {
        Gauges = RequireGauges(gauges);
    }

    /// <summary>各条资源，顺序就是显示顺序。现在只有精力一条。</summary>
    public IReadOnlyList<HudGauge> Gauges { get; }

    /// <summary>
    /// 核资源条：条数与每一条是哪一种都要对上 <see cref="HudLayout.Gauges"/>，对不上直接抛。
    /// </summary>
    /// <remarks>
    /// 静默少画一条的后果是界面看起来正常而信息缺了一条，那种缺陷没人会发现。只核条数也不够：种类给错了，界面照画，
    /// 玩家看到的就是另一条。
    /// </remarks>
    private static IReadOnlyList<HudGauge> RequireGauges(IReadOnlyList<HudGauge> gauges)
    {
        var expected = HudLayout.Gauges;
        if (gauges.Count != expected.Count)
        {
            throw new ArgumentException($"资源条应有 {expected.Count} 条，实际 {gauges.Count} 条");
        }

        var kinds = gauges.Select(g => g.Kind).ToList();
        return kinds.SequenceEqual(expected)
            ? gauges
            : throw new ArgumentException(
                $"资源条应是 {string.Join("、", expected)}，实际是 {string.Join("、", kinds)}");
    }
}
