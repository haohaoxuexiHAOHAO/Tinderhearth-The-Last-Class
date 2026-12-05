using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>伤害数字：命中、暴击、未命中三种样子各不一样，未命中写那一句、不写 0。</summary>
public class DamagePopupTests
{
    private const string Miss = "未命中";

    [Fact]
    public void 命中写数()
    {
        var popup = DamagePopup.For(new Strike(Hit: true, Critical: false, Damage: 30), Miss);

        Assert.Equal(new DamagePopup(DamagePopupKind.Hit, "30"), popup);
    }

    [Fact]
    public void 暴击写数再跟一个记号()
    {
        var popup = DamagePopup.For(new Strike(Hit: true, Critical: true, Damage: 45), Miss);

        Assert.Equal(new DamagePopup(DamagePopupKind.Critical, "45" + DamagePopup.CriticalMark), popup);
    }

    [Fact]
    public void 未命中写那一句_不写0()
    {
        var popup = DamagePopup.For(new Strike(Hit: false, Critical: false, Damage: 0), Miss);

        Assert.Equal(new DamagePopup(DamagePopupKind.Miss, Miss), popup);
    }

    [Fact]
    public void 三种颜色各不一样_都取色板里的一档()
    {
        var colors = Enum.GetValues<DamagePopupKind>().Select(kind => new DamagePopup(kind, "1").Color).ToList();

        Assert.Equal(colors.Count, colors.Select(c => c.Color).Distinct().Count());
        Assert.All(colors, c => Assert.False(string.IsNullOrWhiteSpace(c.Name)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void 未命中那一句是空的当场报错(string missText)
    {
        Assert.ThrowsAny<ArgumentException>(() => DamagePopup.For(new Strike(Hit: false, Critical: false, Damage: 0), missText));
    }
}
