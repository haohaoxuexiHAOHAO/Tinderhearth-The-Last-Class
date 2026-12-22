using Godot;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;

namespace Tinderhearth.World.Combat;

/// <summary>一段配好了的特效：那一份帧动画、那一段叫什么、一帧多大、画在人身前还是身后、叠上别人时多不透明。</summary>
/// <param name="Frames">那一份 SpriteFrames。</param>
/// <param name="Animation">里面那一段的名字。</param>
/// <param name="FrameSize">一帧多大：每一帧一样大，开打时核过。</param>
/// <param name="Layer">画在那个人身前还是身后。</param>
/// <param name="Drawn">那一段画了哪几个像素，几帧叠成一张：叠没叠上别人照它算。</param>
/// <param name="OverlapAlpha">叠上别人时整段的不透明度。</param>
public sealed record BattleEffectLook(
    SpriteFrames Frames, StringName Animation, PixelSize FrameSize, EffectLayer Layer, PixelMask Drawn, float OverlapAlpha);

/// <summary>
/// 讨伐时那两组特效：技能特效（谁放了那个技能，在被放的那个人身上播一遍）、状态特效（谁身上挂着那个状态，在他身上一直循环播）。
/// 作者画成帧动画，一种画一段，不写着色器（设计仓 production/像素绘制原则.md 的「战斗表现」）。
/// </summary>
/// <remarks>
/// 两组都配在讨伐场景的根上（<see cref="BattleStage.SkillEffects"/>、<see cref="BattleStage.StatusEffects"/>），开打时核一遍、一次全报；
/// 战斗区域在出发那一下就核（<see cref="BattleStage.AreaProblems"/>）。播在谁身上、什么时候收由 <see cref="BattleStage"/> 照局面定，
/// 摆在哪、怎么跟着人走由 <see cref="BattleSpot"/> 管。
/// </remarks>
public sealed class BattleEffects
{
    /// <summary>技能特效那一组：播一遍就收，所以那一段不许开循环。</summary>
    public static readonly BattleEffectSet SkillSet = new("技能", "Skill Effects", "Skill Id", Loops: false);

    /// <summary>状态特效那一组：挂着时一直播，所以那一段要开循环。</summary>
    public static readonly BattleEffectSet StatusSet = new("状态", "Status Effects", "Status Id", Loops: true);

    /// <summary>状态特效配得上的那几个：技能挂得上的状态，加上「屏障」。</summary>
    private static readonly string[] KnownStatuses = [.. CombatStatusIds.Known.Order(StringComparer.Ordinal), CombatStatusIds.Barrier];

    private readonly IReadOnlyDictionary<string, BattleEffectLook> _skills;

    private BattleEffects(IReadOnlyDictionary<string, BattleEffectLook> skills, IReadOnlyDictionary<string, BattleEffectLook> statuses)
    {
        _skills = skills;
        Statuses = statuses;
    }

    /// <summary>配了特效的那几个状态，按标识取。</summary>
    public IReadOnlyDictionary<string, BattleEffectLook> Statuses { get; }

    /// <summary>那两组哪几处不对，一处一行；全对是空的。不在场景树上也核得了。</summary>
    /// <param name="skills">技能特效那一组，顺序与检查器里一致。</param>
    /// <param name="statuses">状态特效那一组。</param>
    /// <param name="skillIds">在册的全部技能。</param>
    public static IReadOnlyList<string> Problems(
        IReadOnlyList<SkillEffect?> skills, IReadOnlyList<StatusEffect?> statuses, IReadOnlyCollection<string> skillIds)
    {
        ArgumentNullException.ThrowIfNull(skills);
        ArgumentNullException.ThrowIfNull(statuses);
        ArgumentNullException.ThrowIfNull(skillIds);
        return
        [
            .. BattleEffectCheck.Problems(SkillSet, [.. skills.Select(effect => effect?.ToWired())], skillIds),
            .. BattleEffectCheck.Problems(StatusSet, [.. statuses.Select(effect => effect?.ToWired())], KnownStatuses),
        ];
    }

    /// <summary>接上那两组：哪里不对当场抛，一次列全；全对就记下每一样画什么，启动日志列出配了哪几样。</summary>
    /// <param name="owner">报错时说是哪个节点。</param>
    /// <param name="skills">技能特效那一组。</param>
    /// <param name="statuses">状态特效那一组。</param>
    /// <param name="skillIds">在册的全部技能。</param>
    public static BattleEffects Require(
        string owner, IReadOnlyList<SkillEffect?> skills, IReadOnlyList<StatusEffect?> statuses, IReadOnlyCollection<string> skillIds)
    {
        var problems = Problems(skills, statuses, skillIds);
        if (problems.Count > 0)
        {
            throw new InvalidOperationException($"{owner}的特效有 {problems.Count} 处配得不对：\n{string.Join("\n", problems)}");
        }

        var skillLooks = skills.OfType<SkillEffect>().ToDictionary(
            effect => effect.SkillId, effect => LookOf(effect.Frames!, effect.Layer, effect.OverlapAlpha), StringComparer.Ordinal);
        var statusLooks = statuses.OfType<StatusEffect>().ToDictionary(
            effect => effect.StatusId, effect => LookOf(effect.Frames!, effect.Layer, effect.OverlapAlpha), StringComparer.Ordinal);
        GD.Print("[素材] 技能特效配了 ", skillLooks.Count, " 份：", Listed(skillLooks.Keys), "；状态特效配了 ", statusLooks.Count, " 份：", Listed(statusLooks.Keys));
        return new BattleEffects(skillLooks, statusLooks);
    }

    /// <summary>放这个技能时播的那一段；没配是 <c>null</c>，不播。</summary>
    public BattleEffectLook? SkillEffectOf(string skillId) => _skills.GetValueOrDefault(skillId);

    /// <summary>一份 SpriteFrames 读成规则层的样子，交给 <see cref="BattleEffectCheck"/> 核。</summary>
    internal static WiredEffect Wire(string id, SpriteFrames? frames, EffectLayer layer, float overlapAlpha)
    {
        if (frames is null)
        {
            return new WiredEffect(id, layer, overlapAlpha, HasFrames: false, Animations: 0, Loops: false, Speed: 0, FrameSizes: []);
        }

        var names = frames.GetAnimationNames();
        if (names.Length != 1)
        {
            return new WiredEffect(id, layer, overlapAlpha, HasFrames: true, names.Length, Loops: false, Speed: 0, FrameSizes: []);
        }

        var name = names[0];
        List<PixelSize?> sizes = [.. Enumerable.Range(0, frames.GetFrameCount(name)).Select(i => PictureSizes.Of(frames.GetFrameTexture(name, i)))];
        // 往复（Pingpong）也算一直播：状态特效挂着时选哪一种都行。
        var loops = frames.GetAnimationLoopMode(name) != SpriteFrames.LoopMode.None;
        return new WiredEffect(id, layer, overlapAlpha, HasFrames: true, 1, loops, frames.GetAnimationSpeed(name), sizes);
    }

    /// <summary>
    /// 核过的那一份记成播的时候用的样子：只有一段，每一帧一样大，取第一帧的大小；每一帧画了哪几个像素叠成一张，
    /// 播到哪一帧都照它算叠没叠上别人，弧一伸一缩时不会一会儿淡、一会儿不淡。
    /// </summary>
    private static BattleEffectLook LookOf(SpriteFrames frames, EffectLayer layer, float overlapAlpha)
    {
        var name = frames.GetAnimationNames()[0];
        var size = PictureSizes.Of(frames.GetFrameTexture(name, 0))!.Value;
        var drawn = PixelMask.Union([.. Enumerable.Range(0, frames.GetFrameCount(name)).Select(i => PictureMasks.Of(frames.GetFrameTexture(name, i)))]);
        return new BattleEffectLook(frames, name, size, layer, drawn, overlapAlpha);
    }

    private static string Listed(IEnumerable<string> ids)
    {
        var sorted = ids.Order(StringComparer.Ordinal).ToList();
        return sorted.Count == 0 ? "无" : string.Join("、", sorted);
    }
}
