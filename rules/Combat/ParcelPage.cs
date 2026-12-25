using System.Globalization;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Text;

namespace Tinderhearth.Rules.Combat;

/// <summary>
/// 战斗区域里留在原地的包裹那一页写什么：页顶写这是哪儿、拿一次消耗一回合，背包那一块上面写是谁的；拿不了、放不下时屏上那一行写为什么。
/// </summary>
/// <remarks>
/// 摆法与拿法与家旁边的货物箱那一页同一套（<see cref="CargoBoxPage"/>）：一堆一块，点一堆拿起来，再点背包里一处放下；
/// 指着、拿着一堆时页顶写它是什么，背包那一处放不下的那几句也是那一页的。这里只多出包裹自己的那几句：背包是谁的、
/// 拿一次消耗一回合、这时候为什么拿不了。写法照工作区根 desc/文本展示规则.md 的「留在原地的包裹」，字全在文本表里。
/// </remarks>
public static class ParcelPage
{
    /// <summary>页顶最左边：这是哪儿。</summary>
    public const string TitleKey = "ui.parcel.title";

    /// <summary>包裹那一块网格上面的名字。</summary>
    public const string BoxKey = "ui.parcel.box";

    /// <summary>背包那一块网格上面的名字，填是谁的背包：看到的是轮到的那个人自己的。</summary>
    public const string BagKey = "ui.parcel.bag";

    /// <summary>手上没东西、也没指着哪一堆时页顶写的那一句：怎么拿，拿一次消耗一回合。</summary>
    public const string HintKey = "ui.parcel.hint";

    /// <summary>点了别人的包裹，填那是谁的。</summary>
    public const string NotYoursKey = "ui.parcel.not_yours";

    /// <summary>离包裹远了。</summary>
    public const string NotBesideKey = "ui.parcel.not_beside";

    /// <summary>这一回合那一件占回合的事已经用掉了。</summary>
    public const string TurnUsedKey = "ui.parcel.turn_used";

    /// <summary>这一场已经分出胜负。</summary>
    public const string BattleOverKey = "ui.parcel.battle_over";

    /// <summary>这一页要在文本表里有的那几条，连同借货物箱那一页的那几句。</summary>
    public static IReadOnlyList<string> TextKeys =>
    [
        TitleKey, BoxKey, BagKey, HintKey, NotYoursKey, NotBesideKey, TurnUsedKey, BattleOverKey,
        CargoBoxPage.StackKey, CargoBoxPage.HeldKey, CargoBoxPage.BlockedKey, CargoBoxPage.BagFullKey, CargoBoxPage.NoRoomForSizeKey,
        BagPage.TooBigForCarryKey, .. ItemNames.TextKeys,
    ];

    /// <summary>背包那一块上面写是谁的：轮到的那个人，也就是包裹的主人。</summary>
    public static string BagLabel(Parcel parcel, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(parcel);
        ArgumentNullException.ThrowIfNull(text);
        return Format(text, BagKey, text[parcel.Owner.Character.DisplayNameKey]);
    }

    /// <summary>这时候为什么拿不了（<see cref="Battle.RefusalToTake"/> 交回的那几种）：屏上那一行。</summary>
    /// <exception cref="ArgumentOutOfRangeException">交来的是拿了、或者背包那一处放不下：那几种看 <see cref="TakeLine"/>。</exception>
    public static string RefusalLine(ParcelTakeResult refusal, Parcel parcel, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(parcel);
        ArgumentNullException.ThrowIfNull(text);
        return refusal switch
        {
            ParcelTakeResult.NotYours => Format(text, NotYoursKey, text[parcel.Owner.Character.DisplayNameKey]),
            ParcelTakeResult.NotBeside => text[NotBesideKey],
            ParcelTakeResult.TurnActionUsed => text[TurnUsedKey],
            ParcelTakeResult.BattleOver => text[BattleOverKey],
            _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, "这一种是拿了或背包那一处放不下，不是这时候拿不了"),
        };
    }

    /// <summary>
    /// 在那一页上拿一堆的结果写成屏上那一行：拿了（整堆或一部分）是 <c>null</c>；背包那一处放不下照货物箱那几句（<see cref="CargoBoxPage.RefusalLine"/>），
    /// 这时候拿不了照 <see cref="RefusalLine"/>。
    /// </summary>
    /// <param name="result">拿的结果。</param>
    /// <param name="parcel">拿的是哪一个包裹。</param>
    /// <param name="bag">拿过之后的背包：拿不过去时它一格没变，问的就是这一次为什么。</param>
    /// <param name="stack">拿的是包裹里哪一堆。</param>
    /// <param name="text">文本表。</param>
    public static string? TakeLine(ParcelTakeResult result, Parcel parcel, Bag bag, CargoStack stack, TextCatalog text) => result switch
    {
        ParcelTakeResult.Taken or ParcelTakeResult.PartlyTaken => null,
        ParcelTakeResult.Blocked => CargoBoxPage.RefusalLine(CargoTakeResult.Blocked, bag, stack, text),
        ParcelTakeResult.TooBigForCarry => CargoBoxPage.RefusalLine(CargoTakeResult.TooBigForCarry, bag, stack, text),
        _ => RefusalLine(result, parcel, text),
    };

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
