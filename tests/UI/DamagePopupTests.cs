using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Tests.Combat;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>伤害数字：命中、暴击、未命中、治疗几种样子各不一样，未命中写那一句、不写 0，治疗写加号与数、只回了 MP 不冒。</summary>
public class DamagePopupTests
{
    private const string Miss = "未命中";

    /// <summary>一场里的一个人：自然恢复那一条要记是谁，这里只拿他来造那一条。</summary>
    private static Combatant Who() => TestBattles.Start(
        3,
        1,
        [
            (TestBattles.Character("jin"), CombatSide.Ally, new GridCell(0, 0)),
            (TestBattles.Character("xuesheng"), CombatSide.Ally, new GridCell(1, 0)),
            (TestBattles.Character("diren1"), CombatSide.Enemy, new GridCell(2, 0)),
        ]).Current;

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
    public void 自然恢复回了HP写加号与数()
    {
        var popup = DamagePopup.ForRegen(new BattleEvent.Regenerated(Who(), Hp: 4, Mp: 2));

        Assert.Equal(new DamagePopup(DamagePopupKind.Heal, DamagePopup.HealMark + "4"), popup);
    }

    /// <summary>屏上没有 MP 条，数字没有地方对：只回了 MP 不冒。</summary>
    [Fact]
    public void 自然恢复只回了MP不冒()
    {
        Assert.Null(DamagePopup.ForRegen(new BattleEvent.Regenerated(Who(), Hp: 0, Mp: 2)));
    }

    [Fact]
    public void 几种颜色各不一样_都取色板里的一档()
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
