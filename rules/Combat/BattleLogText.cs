using System.Globalization;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Text;

namespace Tinderhearth.Rules.Combat;

/// <summary>战斗日志那一页上一条写成哪一句：照记下的那一件事（<see cref="BattleEvent"/>）挑一句，填人名、技能名与数。</summary>
/// <remarks>
/// 写什么照工作区根 desc/战斗规则.md 的「画面上一直显示的」：每一下写谁用什么技能打谁、命中几率与掷出的数、命中没有、暴击没有、
/// 打了多少；状态挂上与解除、掉血那几种生效、自然恢复、治疗与挂屏障、谁倒下也写；打死敌人拿到了什么、背包放不下什么也写，
/// 放不下的另起一句，从留在原地的包裹里拿了什么也写（desc/文本展示规则.md 的「战斗日志」）。几率与掷出的数都是 1 到 100 的整数，掷出的不大于几率就中
/// （<see cref="StrikeOdds.HitPercent"/>），两个数一比就知道中没中。暴击了的那一下写「暴击」，没写的就是没暴击。
///
/// 怎么写照紫色晶石的日志（设计仓 reference/同类游戏怎么做战棋.md 的「战斗日志」）：人名在前，一句只说一件事，句号收尾；
/// 先一句谁对谁使用了什么技能，再一句被打、被治、挂上状态的那个人怎么了。「屏障」挡下了一截的，后一句先写挡下几点、再写那个人受到几点，
/// 两个数跟头顶冒的一样；全挡住的写他没有受到伤害。给自己放的治疗与屏障合成一句，人名只写一次。
/// 技能与状态的名字不加「」，用标记包住，画的时候换颜色（<see cref="TextMarkup"/>），所以写出来的每一句都带着标记。
///
/// 自然恢复回满了一点没回的那一项记的是 0，这里不写那一项（<see cref="BattleEvent.Regenerated"/>）。人写他的名字：
/// 同一份角色上场好几个时，日志里分不出是哪一个，记在设计仓台账 UI-82。
/// 字全在文本表里，这里只挑哪一句、填哪几个数。
/// </remarks>
public static class BattleLogText
{
    /// <summary>那一页最上面那一行。</summary>
    public const string TitleKey = "ui.battle_log.title";

    /// <summary>每一轮开头那一条，填第几轮。</summary>
    public const string RoundKey = "ui.battle_log.round";

    /// <summary>
    /// 命中、没暴击的一下，依次填谁、什么技能、打谁、命中几率、掷出的数，最后一格是被打的那个人怎么了那一句
    /// （<see cref="DamageKey"/>、<see cref="AbsorbedKey"/> 或 <see cref="AbsorbedAllKey"/>）。
    /// </summary>
    public const string HitKey = "ui.battle_log.hit";

    /// <summary>命中、暴击的一下，填的与 <see cref="HitKey"/> 一样。</summary>
    public const string CriticalKey = "ui.battle_log.critical";

    /// <summary>命中的一下没有屏障挡：依次填被打的那个人、受到几点。</summary>
    public const string DamageKey = "ui.battle_log.damage";

    /// <summary>没中的一下，依次填谁、什么技能、打谁、命中几率、掷出的数。</summary>
    public const string MissKey = "ui.battle_log.miss";

    /// <summary>给一个人挂上按回合数算的状态（「标记」），依次填谁、什么技能、给谁、几层、状态的名字、几回合。</summary>
    public const string StatusOnKey = "ui.battle_log.status_on";

    /// <summary>给自己挂上到自己下一回合为止的状态（「格挡」），依次填谁、什么技能、状态的名字。</summary>
    public const string StatusSelfKey = "ui.battle_log.status_self";

    /// <summary>给别人挂上不按回合数算的状态（指挥给的「受到指挥」），依次填谁、什么技能、给谁、状态的名字。</summary>
    public const string StatusOtherKey = "ui.battle_log.status_other";

    /// <summary>一个人身上的一个状态解除了，依次填谁、状态的名字。</summary>
    public const string StatusOffKey = "ui.battle_log.status_off";

    /// <summary>自然恢复 HP 与 MP 都回了，依次填谁、几点 HP、几点 MP。</summary>
    public const string RegenKey = "ui.battle_log.regen";

    /// <summary>自然恢复只回了 HP，依次填谁、几点。</summary>
    public const string RegenHpKey = "ui.battle_log.regen_hp";

    /// <summary>自然恢复只回了 MP，依次填谁、几点。</summary>
    public const string RegenMpKey = "ui.battle_log.regen_mp";

    /// <summary>有人倒下，填谁。</summary>
    public const string DownedKey = "ui.battle_log.downed";

    /// <summary>掉血的那一种生效了一下、只扣了 HP（灼烧、流血、麻痹），依次填谁、状态的名字、几点。</summary>
    public const string DrainKey = "ui.battle_log.drain";

    /// <summary>掉血的那一种生效了一下、HP 与 MP 都扣了（中毒），依次填谁、状态的名字、几点 HP、几点 MP。</summary>
    public const string DrainMpKey = "ui.battle_log.drain_mp";

    /// <summary>命中的一下里「屏障」挡下了一截、还剩一截打到身上：依次填屏障的名字、挡下几点、被打的那个人、受到几点。</summary>
    public const string AbsorbedKey = "ui.battle_log.absorbed";

    /// <summary>命中的一下全让「屏障」挡下了：依次填屏障的名字、挡下几点、被打的那个人。</summary>
    public const string AbsorbedAllKey = "ui.battle_log.absorbed_all";

    /// <summary>治疗了别人，依次填谁、什么技能、对谁、<see cref="CriticalTagKey"/> 或空、几点 HP、几点 MP。</summary>
    public const string HealKey = "ui.battle_log.heal";

    /// <summary>治疗了自己，合成一句、人名只写一次：依次填谁、什么技能、暴击那一格、几点 HP、几点 MP。</summary>
    public const string HealSelfKey = "ui.battle_log.heal_self";

    /// <summary>给别人挂上了「屏障」，依次填谁、什么技能、对谁、暴击那一格、屏障的名字、能挡几点。</summary>
    public const string BarrierKey = "ui.battle_log.barrier";

    /// <summary>给自己挂上了「屏障」，合成一句：依次填谁、什么技能、暴击那一格、屏障的名字、能挡几点。</summary>
    public const string BarrierSelfKey = "ui.battle_log.barrier_self";

    /// <summary>治疗与屏障暴击了，接在使用技能那一句后面。</summary>
    public const string CriticalTagKey = "ui.battle_log.critical_tag";

    /// <summary>打死敌人拿到了东西，依次填谁、拿到的那几样（<see cref="LootText.ListOf"/>）。</summary>
    public const string LootKey = "ui.battle_log.loot";

    /// <summary>
    /// 打死敌人掉的东西背包放不下、装进包裹留在原地，依次填谁、放不下的那几样。拿到了一些的，接在 <see cref="LootKey"/> 那一句后面。
    /// </summary>
    public const string LootLeftKey = "ui.battle_log.loot_left";

    /// <summary>从留在原地的包裹里拿了一堆进背包，依次填谁、拿了什么（<see cref="LootText.ListOf"/>）。</summary>
    public const string ParcelTakeKey = "ui.battle_log.parcel_take";

    /// <summary>在讨伐里开了一个宝箱，依次填谁、宝箱的名字、开出来的那几样（<see cref="LootText.ListOf"/>）。</summary>
    public const string OpenChestKey = "ui.battle_log.open_chest";

    /// <summary>
    /// 这一页要在文本表里有的那几条，连同写几样东西那一串用的几条。人、技能与状态的名字跟着讨伐的内容核（<see cref="CombatContent.TextKeys"/>），
    /// 物品的名字跟着物品核。
    /// </summary>
    public static IReadOnlyList<string> TextKeys { get; } =
    [
        TitleKey, RoundKey, HitKey, CriticalKey, DamageKey, MissKey, StatusOnKey, StatusSelfKey, StatusOtherKey, StatusOffKey,
        RegenKey, RegenHpKey, RegenMpKey, DownedKey, DrainKey, DrainMpKey, AbsorbedKey, AbsorbedAllKey, HealKey, HealSelfKey,
        BarrierKey, BarrierSelfKey, CriticalTagKey, LootKey, LootLeftKey, ParcelTakeKey, OpenChestKey, LootText.StackKey, LootText.JoinKey,
        ItemNames.WithStarsKey,
    ];

    /// <summary>一场的日志照先后写成一条一行。</summary>
    /// <param name="log">记下的那几条，照发生的先后。</param>
    /// <param name="text">文本表。</param>
    public static IReadOnlyList<string> Lines(IEnumerable<BattleEvent> log, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(text);
        return [.. log.Select(entry => LineOf(entry, text))];
    }

    /// <summary>一条写成哪一句。</summary>
    /// <param name="entry">记下的一件事。</param>
    /// <param name="text">文本表。</param>
    public static string LineOf(BattleEvent entry, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(text);
        string Name(Combatant who) => text[who.Character.DisplayNameKey];
        string Status(string id) => text[CombatStatusIds.NameKeyOf(id)];
        string Tag(bool critical) => critical ? text[CriticalTagKey] : "";

        // 被打的那个人怎么了：屏障挡下几点在前，打到身上的在后，两个数跟头顶冒的一样（扣掉的 HP 是打了多少减挡下的）。
        string Taken(Combatant target, Strike strike) => strike.Absorbed switch
        {
            0 => Format(text, DamageKey, Name(target), strike.Damage),
            var absorbed when absorbed >= strike.Damage =>
                Format(text, AbsorbedAllKey, Status(CombatStatusIds.Barrier), absorbed, Name(target)),
            var absorbed => Format(
                text, AbsorbedKey, Status(CombatStatusIds.Barrier), absorbed, Name(target), strike.Damage - absorbed),
        };

        return entry switch
        {
            BattleEvent.RoundStarted round => Format(text, RoundKey, round.Round),
            BattleEvent.Struck { Strike.Hit: false } miss => Format(
                text, MissKey, Name(miss.Actor), text[miss.Skill.NameKey], Name(miss.Target), miss.HitPercent, miss.Roll),
            BattleEvent.Struck struck => Format(
                text,
                struck.Strike.Critical ? CriticalKey : HitKey,
                Name(struck.Actor),
                text[struck.Skill.NameKey],
                Name(struck.Target),
                struck.HitPercent,
                struck.Roll,
                Taken(struck.Target, struck.Strike)),
            BattleEvent.Healed healed when healed.Target == healed.Actor => Format(
                text, HealSelfKey, Name(healed.Actor), text[healed.Skill.NameKey], Tag(healed.Critical), healed.Hp, healed.Mp),
            BattleEvent.Healed healed => Format(
                text,
                HealKey,
                Name(healed.Actor),
                text[healed.Skill.NameKey],
                Name(healed.Target),
                Tag(healed.Critical),
                healed.Hp,
                healed.Mp),
            BattleEvent.BarrierRaised raised when raised.Target == raised.Actor => Format(
                text,
                BarrierSelfKey,
                Name(raised.Actor),
                text[raised.Skill.NameKey],
                Tag(raised.Critical),
                Status(CombatStatusIds.Barrier),
                raised.Barrier),
            BattleEvent.BarrierRaised raised => Format(
                text,
                BarrierKey,
                Name(raised.Actor),
                text[raised.Skill.NameKey],
                Name(raised.Target),
                Tag(raised.Critical),
                Status(CombatStatusIds.Barrier),
                raised.Barrier),
            BattleEvent.StatusApplied { Turns: { } turns } applied => Format(
                text,
                StatusOnKey,
                Name(applied.Actor),
                text[applied.Skill.NameKey],
                Name(applied.Holder),
                applied.Layers,
                Status(applied.StatusId),
                turns),
            BattleEvent.StatusApplied applied when applied.Holder == applied.Actor => Format(
                text, StatusSelfKey, Name(applied.Actor), text[applied.Skill.NameKey], Status(applied.StatusId)),
            BattleEvent.StatusApplied applied => Format(
                text, StatusOtherKey, Name(applied.Actor), text[applied.Skill.NameKey], Name(applied.Holder), Status(applied.StatusId)),
            BattleEvent.StatusRemoved removed => Format(text, StatusOffKey, Name(removed.Holder), Status(removed.StatusId)),
            BattleEvent.Regenerated { Hp: > 0, Mp: > 0 } both => Format(text, RegenKey, Name(both.Who), both.Hp, both.Mp),
            BattleEvent.Regenerated { Hp: > 0, Mp: 0 } hp => Format(text, RegenHpKey, Name(hp.Who), hp.Hp),
            BattleEvent.Regenerated { Hp: 0, Mp: > 0 } mp => Format(text, RegenMpKey, Name(mp.Who), mp.Mp),
            BattleEvent.Regenerated regen => throw new InvalidOperationException(
                $"{regen.Who} 自然恢复记的是 {regen.Hp} 点 HP、{regen.Mp} 点 MP：两项都没回不记，回的也不会是负的"),
            BattleEvent.Downed downed => Format(text, DownedKey, Name(downed.Who)),
            BattleEvent.StatusDrained { Mp: > 0 } both => Format(
                text, DrainMpKey, Name(both.Holder), Status(both.StatusId), both.Hp, both.Mp),
            BattleEvent.StatusDrained drained => Format(text, DrainKey, Name(drained.Holder), Status(drained.StatusId), drained.Hp),
            BattleEvent.Looted { Gained.Count: 0, Left.Count: 0 } nothing => throw new InvalidOperationException(
                $"{nothing.Killer} 打死 {nothing.Victim} 记了一条，却一样都没掉：一样都没掉的不记这一条"),
            BattleEvent.Looted looted => string.Concat(
                looted.Gained.Count > 0 ? Format(text, LootKey, Name(looted.Killer), LootText.ListOf(looted.Gained, text)) : "",
                looted.Left.Count > 0 ? Format(text, LootLeftKey, Name(looted.Killer), LootText.ListOf(looted.Left, text)) : ""),
            BattleEvent.TookFromParcel took => Format(text, ParcelTakeKey, Name(took.Who), LootText.ListOf([took.Taken], text)),
        BattleEvent.OpenedChest opened => Format(
            text, OpenChestKey, Name(opened.Who), text[opened.Chest.NameKey], LootText.ListOf(opened.Gained, text)),
            _ => throw new ArgumentOutOfRangeException(nameof(entry), entry, "日志里多了一种事，这里没有给它一句"),
        };
    }

    /// <summary>按文本表里那一条的写法填值。那一条的占位写错了是内容的错，报出是哪一条。</summary>
    private static string Format(TextCatalog text, string key, params object[] values)
    {
        var template = text[key];
        try
        {
            return string.Format(CultureInfo.InvariantCulture, template, values);
        }
        catch (FormatException e)
        {
            throw new InvalidDataException(
                $"文本表里「{key}」那一条的占位写错了（「{template}」，要填 {values.Length} 个）：{e.Message}", e);
        }
    }
}
