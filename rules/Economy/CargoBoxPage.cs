using System.Globalization;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.Rules.Economy;

/// <summary>货物箱那一页上一堆占的那一块。</summary>
/// <param name="Stack">箱里第几堆（从 0 数，按送来的先后）：点这一块拿起的就是这一堆。</param>
/// <param name="Column">左上角在第几列，从 0 数。</param>
/// <param name="Row">左上角在第几行，从 0 数。</param>
/// <param name="Width">宽几格：那一样的占地。</param>
/// <param name="Height">高几格：那一样的占地。</param>
/// <param name="Content">画什么，与背包页的格子同一个口径。</param>
public sealed record CargoBlock(int Stack, int Column, int Row, int Width, int Height, BagCell Content);

/// <summary>
/// 家旁边的货物箱那一页写什么、箱里的东西摆在哪：页顶写手上或指着的那一堆是什么，拿不过去时屏上那一行写为什么。
/// </summary>
/// <remarks>
/// 这一页答「箱里有什么，我拿得走吗」。格子上的图还是「暂无」时只写名字的第一个字，十几样种子看着一个样，
/// 所以指着哪一堆，页顶就写它叫什么、几件。字全在文本表里，这里只挑哪一句、填哪几个值。
///
/// 箱里的东西按送来的先后一堆一堆找第一块放得下的空地，从左上往右下摆，与一键整理同一个摆法；一行
/// <see cref="CargoBoxLayout.Columns"/> 格，东西多了往下多一行，所以箱里没有放不下的。这一页没有自己的状态：
/// 每次打开现读箱里与背包里的当前值。
/// </remarks>
public static class CargoBoxPage
{
    /// <summary>页顶最左边：这是哪儿。</summary>
    public const string TitleKey = "ui.cargo.title";

    /// <summary>箱里那一块网格上面的名字。</summary>
    public const string BoxKey = "ui.cargo.box";

    /// <summary>背包那一块网格上面的名字。</summary>
    public const string BagKey = "ui.cargo.bag";

    /// <summary>手上没东西、也没指着哪一堆时页顶写的那一句：怎么拿。</summary>
    public const string HintKey = "ui.cargo.hint";

    /// <summary>箱里什么都没有、也没指着哪一堆时页顶写的那一句。</summary>
    public const string EmptyKey = "ui.cargo.empty";

    /// <summary>一堆是什么，依次填名字与件数；带品质的名字后面写几颗星（<see cref="ItemNames"/>）。</summary>
    public const string StackKey = "ui.cargo.stack";

    /// <summary>手上拿着箱里的一堆时页顶写的那一句，填那一堆是什么。</summary>
    public const string HeldKey = "ui.cargo.held";

    /// <summary>指着的那一处放不下、背包里别处放得下时屏上那一行（即时提示）。</summary>
    public const string BlockedKey = "ui.cargo.blocked";

    /// <summary>背包里一处都放不下：一格空的都没有，也没有同一样没满的那一堆。</summary>
    public const string BagFullKey = "ui.cargo.bag_full";

    /// <summary>背包里有空格，却凑不出放得下它整块的一块：挪一挪就放得下。</summary>
    public const string NoRoomForSizeKey = "ui.cargo.no_room_for_size";

    /// <summary>这一页要在文本表里有的那几条。大东西进不了随身栏那一句与背包页共用（<see cref="BagPage.TooBigForCarryKey"/>）。</summary>
    public static IReadOnlyList<string> TextKeys =>
    [
        TitleKey, BoxKey, BagKey, HintKey, EmptyKey, StackKey, HeldKey, BlockedKey, BagFullKey, NoRoomForSizeKey,
    ];

    /// <summary>箱里每一堆占的那一块，按送来的先后排：一堆一堆找第一块放得下的空地，从左上往右下摆。</summary>
    /// <exception cref="InvalidOperationException">有一样比一行还宽：那一样摆不进箱里的网格。</exception>
    public static IReadOnlyList<CargoBlock> BlocksOf(CargoBox box, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(box);
        return BlocksOf(box.Stacks, items);
    }

    /// <summary>
    /// 这几堆各占的那一块，见另一个重载：战斗区域里留在原地的包裹（<see cref="Combat.Parcel"/>）与货物箱同一个摆法，交的是它那几堆。
    /// </summary>
    public static IReadOnlyList<CargoBlock> BlocksOf(IReadOnlyList<CargoStack> stacks, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(stacks);
        ArgumentNullException.ThrowIfNull(items);

        var taken = new HashSet<(int Column, int Row)>();
        var blocks = new List<CargoBlock>();
        for (var i = 0; i < stacks.Count; i++)
        {
            var stack = stacks[i];
            var footprint = items.Items[stack.ItemId].Footprint;
            if (footprint.Width > CargoBoxLayout.Columns)
            {
                throw new InvalidOperationException(
                    $"「{stack.ItemId}」占 {footprint} 格，比货物箱的一行 {CargoBoxLayout.Columns} 格还宽");
            }

            var (column, row) = FirstFit(taken, footprint.Width, footprint.Height);
            for (var y = 0; y < footprint.Height; y++)
            {
                for (var x = 0; x < footprint.Width; x++)
                {
                    taken.Add((column + x, row + y));
                }
            }

            var content = BagPage.CellFor(stack.ItemId, stack.Stars, stack.Count, items);
            blocks.Add(new CargoBlock(i, column, row, footprint.Width, footprint.Height, content));
        }

        return blocks;
    }

    /// <summary>箱里的网格画几行：摆到最下面那一块的底，箱里空着也画一行。</summary>
    public static int RowsOf(IReadOnlyList<CargoBlock> blocks)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        return blocks.Count == 0 ? 1 : blocks.Max(b => b.Row + b.Height);
    }

    /// <summary>一堆是什么：名字与件数，带品质的名字后面写几颗星。</summary>
    public static string StackLine(string itemId, int? stars, int count, ItemCatalog items, TextCatalog text) =>
        Format(text, StackKey, ItemNames.Of(itemId, stars, items, text), count);

    /// <summary>
    /// 页顶右边那一句：手上拿着箱里的一堆就写它；没拿东西时写指着的那一堆（箱里的或背包里的）；都没有时写怎么拿，箱里空着就写箱里什么都没有。
    /// </summary>
    /// <param name="held">手上拿着箱里的哪一堆；没拿是 <c>null</c>。</param>
    /// <param name="pointed">鼠标指着或焦点停着的那一格画的是什么；没指着一堆是 <c>null</c>。</param>
    /// <param name="boxEmpty">箱里一样东西都没有。</param>
    /// <param name="items">在册的物品与星数规矩。</param>
    /// <param name="text">文本表。</param>
    public static string StatusLine(CargoStack? held, BagCell? pointed, bool boxEmpty, ItemCatalog items, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return StatusLine(held, pointed, text[boxEmpty ? EmptyKey : HintKey], items, text);
    }

    /// <summary>
    /// 页顶右边那一句，见另一个重载；手上没拿、也没指着一堆时写 <paramref name="idle"/>：战斗区域里那个包裹另有它自己那一句
    /// （<see cref="Combat.ParcelPage.HintKey"/>）。
    /// </summary>
    public static string StatusLine(CargoStack? held, BagCell? pointed, string idle, ItemCatalog items, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(idle);
        ArgumentNullException.ThrowIfNull(text);
        if (held is { } stack)
        {
            return Format(text, HeldKey, StackLine(stack.ItemId, stack.Stars, stack.Count, items, text));
        }

        if (pointed is { } cell)
        {
            return StackLine(cell.ItemId, cell.Stars, cell.Count, items, text);
        }

        return idle;
    }

    /// <summary>
    /// 拿不过去时屏上那一行（即时提示）写为什么；拿过去了（整堆或一部分）是 <c>null</c>，不出提示。
    /// 指着的那一处放不下时，看背包里别处还放不放得下：放得下是换一处，一处都没有是背包满了，有空格却凑不出那么大一块是挪一挪。
    /// </summary>
    /// <param name="result">拿的结果。</param>
    /// <param name="bag">拿过之后的背包：拿不过去时它一格没变，问的就是这一次为什么。</param>
    /// <param name="stack">拿的是箱里哪一堆。</param>
    /// <param name="text">文本表。</param>
    public static string? RefusalLine(CargoTakeResult result, Bag bag, CargoStack stack, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(bag);
        ArgumentNullException.ThrowIfNull(text);

        return result switch
        {
            CargoTakeResult.Taken or CargoTakeResult.PartlyTaken => null,
            CargoTakeResult.TooBigForCarry => text[BagPage.TooBigForCarryKey],
            CargoTakeResult.Blocked => bag.RefusalFor(stack.ItemId, stack.Stars, 1) switch
            {
                null => text[BlockedKey],
                BagRefusal.Full => text[BagFullKey],
                BagRefusal.NoRoomForSize => text[NoRoomForSizeKey],
                var other => throw new ArgumentOutOfRangeException(nameof(result), other, "放不下多了一种原因，这里没有给它一句"),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(result), result, "从货物箱拿东西多了一种结果，这里没有给它一句"),
        };
    }

    /// <summary>从左上往右下第一个放得下这么大一块的左上角。一行之内放得下（调用方先核过不比一行宽），往下总找得到。</summary>
    private static (int Column, int Row) FirstFit(HashSet<(int Column, int Row)> taken, int width, int height)
    {
        for (var row = 0; ; row++)
        {
            for (var column = 0; column + width <= CargoBoxLayout.Columns; column++)
            {
                if (IsFree(taken, column, row, width, height))
                {
                    return (column, row);
                }
            }
        }
    }

    private static bool IsFree(HashSet<(int Column, int Row)> taken, int column, int row, int width, int height)
    {
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (taken.Contains((column + x, row + y)))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>按文本表里那一条的写法填值。那一条的占位写错了是内容的错，报出是哪一条。</summary>
    private static string Format(TextCatalog text, string key, params object[] values)
    {
        ArgumentNullException.ThrowIfNull(text);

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
