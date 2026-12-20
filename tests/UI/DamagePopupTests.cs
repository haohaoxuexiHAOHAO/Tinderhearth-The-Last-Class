using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Tests.Combat;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 伤害数字：命中、暴击、未命中、治疗、屏障挡下几种样子各不一样，未命中写那一句、不写 0，治疗写加号与数、只回了 MP 不冒，
/// 屏障挡下的那一截另冒「挡 N」。
/// </summary>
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

    /// <summary>飘的数只给 HP，MP 回了多少看蓝条：只回了 MP 不冒。</summary>
    [Fact]
    public void 自然恢复只回了MP不冒()
    {
        Assert.Null(DamagePopup.ForRegen(new BattleEvent.Regenerated(Who(), Hp: 0, Mp: 2)));
    }

    /// <summary>屏障挡下了一截：扣的 HP 照旧冒（打了 30、挡下 12，冒 18），挡下的另冒「挡 12」；没挡的不另冒。</summary>
    [Fact]
    public void 屏障挡下一截_冒扣掉的HP_另冒挡下几点()
    {
        var strike = new Strike(Hit: true, Critical: true, Damage: 30, Absorbed: 12);

        Assert.Equal(new DamagePopup(DamagePopupKind.Critical, "18" + DamagePopup.CriticalMark), DamagePopup.For(strike, Miss));
        Assert.Equal(new DamagePopup(DamagePopupKind.Blocked, "挡 12"), DamagePopup.ForBlocked(strike, "挡 {0}"));
        Assert.Null(DamagePopup.ForBlocked(new Strike(Hit: true, Critical: false, Damage: 30), "挡 {0}"));
        Assert.Null(DamagePopup.ForBlocked(new Strike(Hit: false, Critical: false, Damage: 0), "挡 {0}"));
    }

    /// <summary>整下都被屏障挡住、一点 HP 没扣：不冒 0，只冒「挡 N」。</summary>
    [Fact]
    public void 整下都被屏障挡住_不冒0_只冒挡下几点()
    {
        var strike = new Strike(Hit: true, Critical: false, Damage: 30, Absorbed: 30);

        Assert.Null(DamagePopup.For(strike, Miss));
        Assert.Equal(new DamagePopup(DamagePopupKind.Blocked, "挡 30"), DamagePopup.ForBlocked(strike, "挡 {0}"));
    }

    /// <summary>治疗回了 HP 写加号与数，暴击了后面跟记号；HP 一点没回不冒。</summary>
    [Fact]
    public void 治疗回了HP写加号与数_暴击跟记号_没回HP不冒()
    {
        var who = Who();

        Assert.Equal(
            new DamagePopup(DamagePopupKind.Heal, DamagePopup.HealMark + "45"),
            DamagePopup.ForAid(new AidOn(who, Critical: false, Hp: 45, Mp: 4, HpAfter: 100, MpAfter: 30, Barrier: 0)));
        Assert.Equal(
            new DamagePopup(DamagePopupKind.Heal, DamagePopup.HealMark + "37" + DamagePopup.CriticalMark),
            DamagePopup.ForAid(new AidOn(who, Critical: true, Hp: 37, Mp: 0, HpAfter: 100, MpAfter: 30, Barrier: 0)));
        Assert.Null(DamagePopup.ForAid(new AidOn(who, Critical: false, Hp: 0, Mp: 4, HpAfter: 100, MpAfter: 30, Barrier: 15)));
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
