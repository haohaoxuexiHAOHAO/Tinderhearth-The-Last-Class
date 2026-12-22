using Tinderhearth.Rules.Combat;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 技能给的状态画那个技能的图标（工作区根 desc/状态.md 的「图标」）：格挡画防御的、标记画标记目标的；
/// 屏障与天气、白天黑夜不借技能的图标。
/// </summary>
public class StatusIconSkillTests
{
    private static readonly CombatContent Shipped = ShippedCombat.Content();

    [Fact]
    public void 格挡画防御的_标记画标记目标的()
    {
        var ally = Shipped.Config.AllySkills;
        Assert.Equal(ally.Defend, CombatStatusIds.IconSkillOf(CombatStatusIds.Block, ally));
        Assert.Equal(ally.MarkTarget, CombatStatusIds.IconSkillOf(CombatStatusIds.Marked, ally));
    }

    [Fact]
    public void 借图标的那个技能真给这个状态()
    {
        var ally = Shipped.Config.AllySkills;
        Assert.Equal(CombatStatusIds.Block, Shipped.Skills[ally.Defend].SelfStatusId);
        Assert.Equal(CombatStatusIds.Marked, Shipped.Skills[ally.MarkTarget].TargetStatus?.StatusId);
    }

    [Fact]
    public void 屏障与天气白天黑夜不借_认不得的当场抛()
    {
        var ally = Shipped.Config.AllySkills;
        foreach (var id in CombatStatusIds.Ambient.Append(CombatStatusIds.Barrier))
        {
            Assert.Null(CombatStatusIds.IconSkillOf(id, ally));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => CombatStatusIds.IconSkillOf("burning", ally));
    }
}
