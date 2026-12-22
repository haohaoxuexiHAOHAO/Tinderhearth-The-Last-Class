using System.Globalization;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 讨伐时数字键 1 到 9 从左数各对技能栏一格；随身栏与技能栏每一格左上角写它的数字键，照绑定表取，用手柄时不写
/// （工作区根 desc/战斗规则.md 的「技能栏与操作」、desc/按键操作.md）。
/// </summary>
public class SlotKeysTests
{
    [Fact]
    public void 技能栏一页九格_数字键1到9从左数各对一格_只在讨伐时算数()
    {
        Assert.Equal(9, BattleScreenLayout.SkillsPerPage);
        Assert.Equal(BattleScreenLayout.SkillsPerPage, InputActions.SkillSlots.Count);
        for (var i = 0; i < InputActions.SkillSlots.Count; i++)
        {
            var action = InputActions.SkillSlots[i];
            var key = Assert.Single(InputBindings.For(action, InputDeviceKind.KeyboardMouse));
            Assert.Equal("Digit" + (i + 1).ToString(CultureInfo.InvariantCulture), key.Symbol.ToString());
            Assert.Empty(InputBindings.For(action, InputDeviceKind.Gamepad));
            Assert.True(InputBindings.Exemptions.ContainsKey((action, InputDeviceKind.Gamepad)));
            Assert.Equal(InputScene.Battle, InputScenes.Of(action));
            Assert.Contains(action, InputActions.All);
        }
    }

    [Fact]
    public void 格子左上角写的键照绑定表取_一页以外的那几格不写()
    {
        Assert.Equal(
            ["1", "2", "3", "4", "5", "6", "7", "8", "9"],
            Enumerable.Range(0, InputActions.SkillSlots.Count).Select(i => InputHints.SlotKeyLabel(InputActions.SkillSlots, i)));
        Assert.Equal(
            ["1", "2", "3", "4", "5", "6", "7", "8"],
            Enumerable.Range(0, InputActions.CarrySlots.Count).Select(i => InputHints.SlotKeyLabel(InputActions.CarrySlots, i)));
        Assert.Null(InputHints.SlotKeyLabel(InputActions.SkillSlots, BattleScreenLayout.SkillsPerPage));
        Assert.Throws<ArgumentOutOfRangeException>(() => InputHints.SlotKeyLabel(InputActions.SkillSlots, -1));
    }

    [Fact]
    public void 用键鼠时格子上写键_用手柄时不写()
    {
        Assert.True(InputHints.ShowsSlotKeys(InputDeviceKind.KeyboardMouse));
        Assert.False(InputHints.ShowsSlotKeys(InputDeviceKind.Gamepad));
    }
}
