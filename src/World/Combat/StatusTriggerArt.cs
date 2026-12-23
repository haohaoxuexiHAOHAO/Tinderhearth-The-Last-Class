using Godot;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;

namespace Tinderhearth.World.Combat;

/// <summary>
/// 一种掉血状态生效那一下的触发图：按层数分四档，一档一张不动的图，四张一样大（<see cref="StatusTrigger.PictureSize"/>），
/// 作者画（设计仓台账 ART-47）。在 Godot 里存成 .tres，一种状态一份；还没画就勾「暂无」，四张都空着，跑起来画一个同样大的占位框。
/// </summary>
/// <remarks>弹出、停住、淡掉由代码做，不画帧（<see cref="BattleStage"/>）。带 <c>[Tool]</c>：样子那一套带着它。</remarks>
[Tool]
[GlobalClass]
public partial class StatusTriggerArt : Resource
{
    /// <summary>它配的是哪一种状态：burn、bleed、poison 或 paralysis。</summary>
    [Export]
    public string StatusId { get; set; } = "";

    /// <summary>「暂无」：四张还没画。勾上它，四张都空着。</summary>
    [Export]
    public bool NotDrawnYet { get; set; }

    /// <summary>第 1 档（1–5 层）。</summary>
    [Export]
    public Texture2D? Tier1 { get; set; }

    /// <summary>第 2 档（6–10 层）。</summary>
    [Export]
    public Texture2D? Tier2 { get; set; }

    /// <summary>第 3 档（11–15 层）。</summary>
    [Export]
    public Texture2D? Tier3 { get; set; }

    /// <summary>第 4 档（16 层以上）。</summary>
    [Export]
    public Texture2D? Tier4 { get; set; }

    /// <summary>这一份配得对不对，一处一行；全对是空的。</summary>
    public IReadOnlyList<string> Problems() => StatusTrigger.PictureProblems(
        $"触发图「{StatusId}」那一份", NotDrawnYet, [.. Pictures.Select(PictureSizes.Of)]);

    /// <summary>这一档画哪一张；还没画的是一个同样大的占位框。</summary>
    public Texture2D PictureFor(int tier) => NotDrawnYet
        ? NotDrawnYetArt.Box(new Vector2I(StatusTrigger.PictureSize, StatusTrigger.PictureSize))
        : Pictures[tier - 1] ?? throw new InvalidOperationException($"触发图「{StatusId}」第 {tier} 档是空的");

    private Texture2D?[] Pictures => [Tier1, Tier2, Tier3, Tier4];
}
