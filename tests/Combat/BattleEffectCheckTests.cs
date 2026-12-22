using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 讨伐时那两组特效资源：空、重、册外、身前身后没选、叠上时的不透明度不在 0 到 1、帧动画不对、该循环不循环，
/// 一次全报、一行一处；没配的那一样不报。
/// </summary>
public class BattleEffectCheckTests
{
    private static readonly BattleEffectSet Skills = new("技能", "Skill Effects", "Skill Id", Loops: false);
    private static readonly BattleEffectSet Statuses = new("状态", "Status Effects", "Status Id", Loops: true);
    private static readonly string[] KnownSkills = ["defend", "mark_target"];
    private static readonly PixelSize Frame = new(20, 21);

    private static WiredEffect Effect(
        string id,
        EffectLayer layer = EffectLayer.Front,
        bool loops = false,
        int animations = 1,
        double speed = 6.67,
        IReadOnlyList<PixelSize?>? frames = null,
        bool hasFrames = true,
        double overlapAlpha = 0.5) =>
        new(id, layer, overlapAlpha, hasFrames, animations, loops, speed, frames ?? [Frame, Frame, Frame]);

    [Fact]
    public void 配对了没有一条_没配的那一样也不报()
    {
        Assert.Empty(BattleEffectCheck.Problems(Skills, [Effect("defend")], KnownSkills));
        Assert.Empty(BattleEffectCheck.Problems(Skills, [], KnownSkills));
        Assert.Empty(BattleEffectCheck.Problems(Statuses, [Effect("barrier", EffectLayer.Behind, loops: true)], ["barrier"]));
    }

    [Fact]
    public void 空的一项_两份配给同一样_册外的_各报一行()
    {
        WiredEffect?[] entries = [null, Effect("defend"), Effect("defend"), Effect("fireball")];
        Assert.Equal(
            [
                "Skill Effects 第 0 项（从 0 数）是空的",
                "Skill Effects 第 1 项与第 2 项（从 0 数）都配给了技能「defend」 —— 复制出来的那一份多半没改 Skill Id",
                "Skill Effects 第 3 项配的技能「fireball」不在册 —— Skill Id 要与那份定义里的标识逐字符一致",
            ],
            BattleEffectCheck.Problems(Skills, entries, KnownSkills));
    }

    [Fact]
    public void 身前身后没选_报出来()
    {
        var problem = Assert.Single(BattleEffectCheck.Problems(Skills, [Effect("defend", EffectLayer.NotSet)], KnownSkills));
        Assert.Contains("Layer 没选", problem);
    }

    [Theory]
    [InlineData(0, "0")]
    [InlineData(-0.5, "-0.5")]
    [InlineData(1.5, "1.5")]
    [InlineData(double.NaN, "NaN")]
    public void 叠上时的不透明度没填或不在0到1之间_报出来(double alpha, string shown)
    {
        Assert.Equal(
            [$"技能「defend」那一份的 Overlap Alpha 是 {shown} —— 填大于 0、不大于 1 的数：叠上别人时整段淡成这么不透明，填 1 就不变淡"],
            BattleEffectCheck.Problems(Skills, [Effect("defend", overlapAlpha: alpha)], KnownSkills));
    }

    [Fact]
    public void 叠上时的不透明度填1_不变淡也算配对了()
    {
        Assert.Empty(BattleEffectCheck.Problems(Skills, [Effect("defend", overlapAlpha: 1)], KnownSkills));
    }

    [Fact]
    public void 没放帧动画_或者放了几段_报出来()
    {
        Assert.Equal(
            ["技能「defend」那一份没放 Frames —— 放一份 SpriteFrames，里面一段帧动画"],
            BattleEffectCheck.Problems(Skills, [Effect("defend", hasFrames: false, frames: [])], KnownSkills));
        Assert.Equal(
            ["技能「defend」那一份的 Frames 里有 2 段动画 —— 只放一段"],
            BattleEffectCheck.Problems(Skills, [Effect("defend", animations: 2, frames: [])], KnownSkills));
        Assert.Equal(
            ["技能「defend」那一份的那一段一帧都没有"],
            BattleEffectCheck.Problems(Skills, [Effect("defend", frames: [])], KnownSkills));
    }

    [Fact]
    public void 空着的帧与大小不一样的帧_报出是第几帧()
    {
        var problems = BattleEffectCheck.Problems(
            Skills, [Effect("defend", frames: [Frame, null, new PixelSize(20, 22), new PixelSize(20, 22)])], KnownSkills);
        Assert.Equal(
            [
                "技能「defend」那一份的第 1 帧（从 0 数）是空的",
                "技能「defend」那一份的每一帧要一样大：第 0 帧是 20×21，第 2 帧是 20×22（都从 0 数）",
            ],
            problems);
    }

    [Fact]
    public void 技能特效开着循环_状态特效没开循环_各报一行()
    {
        var skill = Assert.Single(BattleEffectCheck.Problems(Skills, [Effect("defend", loops: true)], KnownSkills));
        Assert.Contains("开着 Loop", skill);
        var status = Assert.Single(BattleEffectCheck.Problems(Statuses, [Effect("barrier", EffectLayer.Behind, loops: false)], ["barrier"]));
        Assert.Contains("没开 Loop", status);
    }

    [Fact]
    public void 每秒几帧不大于零_报出来()
    {
        var problem = Assert.Single(BattleEffectCheck.Problems(Skills, [Effect("defend", speed: 0)], KnownSkills));
        Assert.Contains("每秒 0 帧", problem);
    }

    [Fact]
    public void 配了哪几样_按标识排不重复()
    {
        WiredEffect?[] entries = [Effect("mark_target"), null, Effect("defend"), Effect("defend")];
        Assert.Equal(["defend", "mark_target"], BattleEffectCheck.Configured(entries));
    }
}
