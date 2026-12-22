using Godot;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.World.Combat;

/// <summary>一个技能的特效：谁放了这个技能，在被放的那个人身上播一遍。在 Godot 里存成 .tres，由作者配，一个技能一份。</summary>
/// <remarks>
/// 资源上写它是哪个技能，技能那边没有这一格，与技能图标同一个做法（<see cref="Tinderhearth.UI.SkillIcon"/>）。没配的技能不播：
/// 凝聚屏障就不配，放完身上挂着「屏障」，播的是那个状态的特效（<see cref="StatusEffect"/>）。
/// 播在哪、画在人身前还是身后照 <see cref="BattleEffectLayout"/>；配得对不对由 <see cref="BattleEffectCheck"/> 在开打时一次全报。
/// </remarks>
[GlobalClass]
public partial class SkillEffect : Resource
{
    /// <summary>它配的是哪一个技能，写那个技能的标识（代码仓 data/skills/ 下那一份的 id），例如 defend。</summary>
    [Export]
    public string SkillId { get; set; } = "";

    /// <summary>那一段帧动画：一份 SpriteFrames，里面只放一段，不开循环，每一帧一样大。每秒几帧在 SpriteFrames 那一栏里调。</summary>
    [Export]
    public SpriteFrames? Frames { get; set; }

    /// <summary>画在被放的那个人身后还是身前。没选载入时被拒。</summary>
    [Export]
    public EffectLayer Layer { get; set; }

    /// <summary>
    /// 叠上别人时整段的不透明度：大于 0、不大于 1，填 1 就不变淡。叠上是这一段画了的像素与别人画了的像素落在同一处，
    /// 位置照旧不挪（<see cref="BattleEffectLayout.Opacity"/>）。没填是 0，载入时被拒。
    /// </summary>
    [Export(PropertyHint.Range, "0,1,0.05")]
    public float OverlapAlpha { get; set; }

    /// <summary>这份配了什么，交给 <see cref="BattleEffectCheck"/> 核。</summary>
    public WiredEffect ToWired() => BattleEffects.Wire(SkillId, Frames, Layer, OverlapAlpha);
}
