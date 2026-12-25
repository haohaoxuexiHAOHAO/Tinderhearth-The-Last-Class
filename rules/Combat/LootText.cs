using System.Globalization;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Text;

namespace Tinderhearth.Rules.Combat;

/// <summary>讨伐里拿到了什么写成哪一句：讨伐那一屏右下角即时提示那几行，与战斗日志那一条里写几样东西的那一串。</summary>
/// <remarks>
/// 写法照工作区根 desc/文本展示规则.md 的「讨伐那一屏上的字」与「战斗日志」：一样东西写成 {物品}×{n}，带品质的名字后面写几颗星
/// （<see cref="ItemNames"/>）；同一种、同样几颗星的合成一样，件数加起来。即时提示一样一行，不带句号；日志那一句几样用 、 连，
/// 在 <see cref="BattleLogText"/>。字全在文本表里，这里只挑哪一句、填哪几样。
/// </remarks>
public static class LootText
{
    /// <summary>一样东西几件，依次填名字（带品质的写了几颗星）与件数。</summary>
    public const string StackKey = "ui.loot.stack";

    /// <summary>几样东西之间用什么连。</summary>
    public const string JoinKey = "ui.loot.join";

    /// <summary>即时提示：拿到了一样东西，依次填谁、那一样几件。打死敌人掉的、从包裹里拿的、开宝箱开出来的都用它。</summary>
    public const string GainedKey = "ui.loot.gained";

    /// <summary>即时提示：掉了一样东西，背包放不下、装进包裹留在原地，依次填谁、那一样几件。</summary>
    public const string LeftKey = "ui.loot.left";

    /// <summary>要在文本表里有的那几条。物品的名字跟着物品核（<see cref="Progression.ItemCatalog.TextKeys"/>）。</summary>
    public static IReadOnlyList<string> TextKeys => [StackKey, JoinKey, GainedKey, LeftKey, .. ItemNames.TextKeys];

    /// <summary>几样东西写成一串：同一种、同样几颗星的合成一样，件数加起来，照头一回出现的先后。</summary>
    /// <param name="stacks">掉出来的那几样，至少一样。</param>
    /// <param name="text">文本表。</param>
    public static string ListOf(IEnumerable<LootStack> stacks, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(stacks);
        ArgumentNullException.ThrowIfNull(text);
        var merged = Merged(stacks).Select(s => StackOf(s, text)).ToList();
        return merged.Count > 0
            ? string.Join(text[JoinKey], merged)
            : throw new ArgumentException("一样东西都没给：掉了东西才写这一串", nameof(stacks));
    }

    /// <summary>
    /// 这几条里拿到了什么、放不下留在原地的是什么，写成即时提示那几行，一样东西一行。打死敌人的照打死他的人分，
    /// 照头一回出现的先后，他那几条拿到的写在前、放不下的写在后，同一样合成一行；从包裹里拿的、开宝箱开出来的照记下的先后排在后面。
    /// 一条都没有是空的。几条是一次出手或一道命令里记下的，屏上一起出，新的一批顶掉旧的。
    /// </summary>
    /// <param name="events">记下的那几条，照发生的先后；别的事不看。</param>
    /// <param name="text">文本表。</param>
    public static IReadOnlyList<string> NoticesOf(IEnumerable<BattleEvent> events, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(text);
        var all = events.ToList();
        var lines = new List<string>();
        foreach (var each in all.OfType<BattleEvent.Looted>().GroupBy(l => l.Killer))
        {
            var name = text[each.Key.Character.DisplayNameKey];
            var gained = Merged(each.SelectMany(l => l.Gained)).ToList();
            var left = Merged(each.SelectMany(l => l.Left)).ToList();
            if (gained.Count == 0 && left.Count == 0)
            {
                throw new InvalidOperationException($"{each.Key} 那几条一样都没掉：一样都没掉的不记这一条");
            }

            lines.AddRange(gained.Select(s => Format(text, GainedKey, name, StackOf(s, text))));
            lines.AddRange(left.Select(s => Format(text, LeftKey, name, StackOf(s, text))));
        }

        foreach (var e in all)
        {
            switch (e)
            {
                case BattleEvent.TookFromParcel took:
                    lines.Add(Format(text, GainedKey, text[took.Who.Character.DisplayNameKey], StackOf(took.Taken, text)));
                    break;
                case BattleEvent.OpenedChest opened:
                    var who = text[opened.Who.Character.DisplayNameKey];
                    lines.AddRange(Merged(opened.Gained).Select(s => Format(text, GainedKey, who, StackOf(s, text))));
                    break;
            }
        }

        return lines;
    }

    /// <summary>同一种、同样几颗星的合成一样，件数加起来，照头一回出现的先后。</summary>
    private static IEnumerable<LootStack> Merged(IEnumerable<LootStack> stacks) =>
        stacks.GroupBy(s => (s.Item.Id, s.Stars)).Select(g => new LootStack(g.First().Item, g.Key.Stars, g.Sum(s => s.Count)));

    /// <summary>一样东西几件：名字（带品质的写了几颗星）与件数。</summary>
    private static string StackOf(LootStack stack, TextCatalog text) =>
        Format(text, StackKey, ItemNames.Of(stack.Item, stack.Stars, text), stack.Count);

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
