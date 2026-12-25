using System.Globalization;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Text;

namespace Tinderhearth.Rules.Combat;

/// <summary>打死敌人拿到了什么、从包裹里拿了什么写成哪一句：讨伐那一屏上即时提示那一行，与战斗日志那一条里写几样东西的那一串。</summary>
/// <remarks>
/// 写法照工作区根 desc/文本展示规则.md 的「讨伐那一屏上的字」与「战斗日志」：几样东西写成 {物品}×{n}、用 、 连，带品质的名字后面写几颗星
/// （<see cref="ItemNames"/>）；同一种、同样几颗星的合成一样，件数加起来。即时提示一行，不带句号；日志那一句在 <see cref="BattleLogText"/>。
/// 字全在文本表里，这里只挑哪一句、填哪几样。
/// </remarks>
public static class LootText
{
    /// <summary>一样东西几件，依次填名字（带品质的写了几颗星）与件数。</summary>
    public const string StackKey = "ui.loot.stack";

    /// <summary>几样东西之间用什么连。</summary>
    public const string JoinKey = "ui.loot.join";

    /// <summary>即时提示：拿到了东西，依次填谁、拿到的那几样。</summary>
    public const string NoticeKey = "ui.loot.notice";

    /// <summary>即时提示：掉了东西，一样都放不下、全装进包裹留在原地，依次填谁、放不下的那几样。</summary>
    public const string NoticeLeftKey = "ui.loot.notice_left";

    /// <summary>即时提示：拿到了一些，还有放不下、留在原地的，依次填谁、拿到的、放不下的。</summary>
    public const string NoticeBothKey = "ui.loot.notice_both";

    /// <summary>即时提示：从留在原地的包裹里拿了一堆，依次填谁、拿了什么。</summary>
    public const string NoticeTakeKey = "ui.loot.notice_take";

    /// <summary>要在文本表里有的那几条。物品的名字跟着物品核（<see cref="Progression.ItemCatalog.TextKeys"/>）。</summary>
    public static IReadOnlyList<string> TextKeys =>
        [StackKey, JoinKey, NoticeKey, NoticeLeftKey, NoticeBothKey, NoticeTakeKey, .. ItemNames.TextKeys];

    /// <summary>几样东西写成一串：同一种、同样几颗星的合成一样，件数加起来，照头一回出现的先后。</summary>
    /// <param name="stacks">掉出来的那几样，至少一样。</param>
    /// <param name="text">文本表。</param>
    public static string ListOf(IEnumerable<LootStack> stacks, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(stacks);
        ArgumentNullException.ThrowIfNull(text);
        var merged = stacks
            .GroupBy(s => (s.Item.Id, s.Stars))
            .Select(g => Format(text, StackKey, ItemNames.Of(g.First().Item, g.Key.Stars, text), g.Sum(s => s.Count)))
            .ToList();
        return merged.Count > 0
            ? string.Join(text[JoinKey], merged)
            : throw new ArgumentException("一样东西都没给：掉了东西才写这一串", nameof(stacks));
    }

    /// <summary>
    /// 这几条里打死敌人拿到了什么、从包裹里拿了什么，写成即时提示那几行。打死敌人的一人一行，照头一回出现的先后，
    /// 他那几条拿到的与放不下的各自合在一起；从包裹里拿的一次一行，排在后面。一条都没有是空的。
    /// 几条是一次出手里记下的：一下打死好几个时合成一行，屏上新的顶掉旧的，分开写只看得到最后一个。
    /// </summary>
    /// <param name="events">记下的那几条，照发生的先后；别的事不看。</param>
    /// <param name="text">文本表。</param>
    public static IReadOnlyList<string> NoticesOf(IEnumerable<BattleEvent> events, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(text);
        var all = events.ToList();
        return
        [
            .. all.OfType<BattleEvent.Looted>().GroupBy(l => l.Killer).Select(each =>
            {
                var name = text[each.Key.Character.DisplayNameKey];
                var gained = each.SelectMany(l => l.Gained).ToList();
                var left = each.SelectMany(l => l.Left).ToList();
                return (gained.Count, left.Count) switch
                {
                    (> 0, 0) => Format(text, NoticeKey, name, ListOf(gained, text)),
                    (0, > 0) => Format(text, NoticeLeftKey, name, ListOf(left, text)),
                    (> 0, > 0) => Format(text, NoticeBothKey, name, ListOf(gained, text), ListOf(left, text)),
                    _ => throw new InvalidOperationException($"{each.Key} 那几条一样都没掉：一样都没掉的不记这一条"),
                };
            }),
            .. all.OfType<BattleEvent.TookFromParcel>().Select(took =>
                Format(text, NoticeTakeKey, text[took.Who.Character.DisplayNameKey], ListOf([took.Taken], text))),
        ];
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
