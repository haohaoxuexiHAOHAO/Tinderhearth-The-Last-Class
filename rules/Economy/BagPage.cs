using System.Globalization;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.Rules.Economy;

/// <summary>背包页上的一格画什么。</summary>
/// <param name="ItemId">哪一样：图标按它取。</param>
/// <param name="Stars">几颗星，无品质的是 <c>null</c>。</param>
/// <param name="Count">几件。</param>
/// <param name="RarityColor">稀有度框染哪一色：那一样的稀有度那一档声明的显示色，是色板里一项的名字。</param>
/// <param name="StarColor">
/// 品质点染哪一色：星色，变异出来的那一种是变异那一色，别的是没变异那一色（<see cref="ItemCatalog.StarColorOf"/>）；
/// 无品质的是 <c>null</c>，不画品质点。
/// </param>
public sealed record BagCell(string ItemId, int? Stars, int Count, string RarityColor, string? StarColor)
{
    /// <summary>角上写不写件数：只有一件不写，一整页的「1」不带任何信息，却占掉图标本来就不多的地方。</summary>
    public bool ShowsCount => Count > 1;
}

/// <summary>背包页上一堆占的那一块。</summary>
/// <param name="Index">那一块左上角那一格在页上的号（与 <see cref="BagControls.PlaceOf"/> 同一个号）。</param>
/// <param name="Column">左上角那一格在页上第几列，从 0 数。</param>
/// <param name="Row">左上角那一格在页上第几行，从 0 数；随身栏那几行算在里面。</param>
/// <param name="Width">宽几格：那一样的占地。</param>
/// <param name="Height">高几格：那一样的占地。</param>
/// <param name="Content">画什么。</param>
public sealed record BagBlock(int Index, int Column, int Row, int Width, int Height, BagCell Content);

/// <summary>右边那一列写什么：玩家正对着的那一堆是什么。</summary>
/// <param name="ItemId">哪一样：图标按它取。</param>
/// <param name="Stars">几颗星，无品质的是 <c>null</c>。</param>
/// <param name="Width">占地几格宽：头上那一格照它拉开。</param>
/// <param name="Height">占地几格高。</param>
/// <param name="Count">几件：写在头上那一格的右下角，只有一件不写，与格子上同一个口径（<see cref="BagCell.ShowsCount"/>）。</param>
/// <param name="Name">名字。</param>
/// <param name="KindLine">名字下面那一行：稀有度与类别。</param>
/// <param name="StarsLine">再下面一行：几颗星；无品质的东西是 <c>null</c>，那一行不写。这一行先写字，画成星归设计仓台账 GP-194。</param>
/// <param name="Paragraphs">
/// 下面按整行滚的那一块，一段一项。现在只有描述，放在最后、字色浅一档；词条（一条一行）与特殊效果（写是几星那一段）
/// 跟装备那一侧（设计仓台账 GP-24）加在描述前面。
/// </param>
public sealed record BagDetail(
    string ItemId,
    int? Stars,
    int Width,
    int Height,
    int Count,
    string Name,
    string KindLine,
    string? StarsLine,
    IReadOnlyList<string> Paragraphs)
{
    /// <summary>头上那一格写不写件数。</summary>
    public bool ShowsCount => Count > 1;
}

/// <summary>拿着一堆指着别处时，它画在哪：要落的那一块在页上的位置与大小，放不放得下。</summary>
/// <param name="Column">那一块左上角在页上第几列，从 0 数。</param>
/// <param name="Row">那一块左上角在页上第几行，从 0 数。</param>
/// <param name="Width">宽几格：那一样的整块占地；<paramref name="StaysHome"/> 时是指着的那一格，1 格。</param>
/// <param name="Height">高几格，同上。</param>
/// <param name="Fits">按下去会挪过去或合进去。</param>
/// <param name="StaysHome">
/// 它进不去指着的那一处（大东西指着随身栏那一排）：那一堆待在原处，只在指着的那一格画放不下。
/// 那一排是单独一行，大东西画过去会压到它与网格之间的空当上。
/// </param>
public sealed record BagDropPreview(int Column, int Row, int Width, int Height, bool Fits, bool StaysHome);

/// <summary>游戏菜单里的背包那一页：每一格画什么、拿着一堆时它画在哪、右边那一列写什么、丢之前问什么。</summary>
/// <remarks>
/// 这一页答「我要的那样东西在哪，我还背得下吗」（设计仓 design/界面系统.md 的「背包」一节）：种类与品质两维都
/// 看得见，所以每一格画图标、品质点与稀有度框，两条轴用两种手段；背不背得下看网格上的空格，不另写一行空格数。
/// 颜色不在这里定，读的是那一档自己声明的显示色与星数规矩里的星色（设计仓 design/物品系统.md 的「档位」一节）。
/// 字全在文本表里，这里只挑哪一句、填哪几个值。
///
/// 这一页没有自己的状态：显示的全是背包的当前值，每次打开现读一遍。
/// </remarks>
public static class BagPage
{
    /// <summary>右边那一列名字下面那一行，依次填稀有度那一档的名字与类别的名字。</summary>
    public const string DetailKindKey = "ui.bag.detail_kind";

    /// <summary>一键整理那个按钮。</summary>
    public const string TidyKey = "ui.bag.tidy";

    /// <summary>丢弃那个按钮。</summary>
    public const string DiscardKey = "ui.bag.discard";

    /// <summary>右边那一列几颗星那一行，填星数。</summary>
    public const string DetailStarsKey = "ui.bag.detail_stars";

    /// <summary>丢之前那一问，依次填名称、星数与件数。</summary>
    public const string DiscardAskKey = "ui.bag.discard_ask";

    /// <summary>丢之前那一问，无品质的东西，依次填名称与件数。</summary>
    public const string DiscardAskNoQualityKey = "ui.bag.discard_ask_no_quality";

    /// <summary>那一问上确认丢的按钮。</summary>
    public const string DiscardYesKey = "ui.bag.discard_yes";

    /// <summary>那一问上取消的按钮：什么都不丢。</summary>
    public const string DiscardNoKey = "ui.bag.discard_no";

    /// <summary>丢不掉时屏上那一行（即时提示），填名称。</summary>
    public const string DiscardRejectedKey = "ui.bag.discard_rejected";

    /// <summary>占不止一格的东西要挪进随身栏时屏上那一行（即时提示）。</summary>
    public const string TooBigForCarryKey = "ui.bag.too_big_for_carry";

    /// <summary>一键整理照新的先后摆不下全部、一格没动时屏上那一行（即时提示）。</summary>
    public const string NoRoomToArrangeKey = "ui.bag.no_room_to_arrange";

    /// <summary>这一页要在文本表里有的那几条。</summary>
    public static IReadOnlyList<string> TextKeys =>
    [
        DetailKindKey, DetailStarsKey, TidyKey, DiscardKey, DiscardAskKey, DiscardAskNoQualityKey, DiscardYesKey, DiscardNoKey,
        DiscardRejectedKey, TooBigForCarryKey, NoRoomToArrangeKey,
    ];

    /// <summary>丢之前那一问：写明丢的是哪一样、几颗星、几件；无品质的东西不写星。</summary>
    public static string DiscardAsk(BagCell cell, ItemCatalog items, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(cell);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(text);

        var name = text[items.Items[cell.ItemId].NameKey];
        return cell.Stars is { } stars
            ? Format(text, DiscardAskKey, name, stars, cell.Count)
            : Format(text, DiscardAskNoQualityKey, name, cell.Count);
    }

    /// <summary>那一样丢不掉时屏上那一行。丢之前先问它，丢不掉的就不弹那一问。</summary>
    /// <returns>丢得掉时是 <c>null</c>。</returns>
    public static string? DiscardRejection(BagCell cell, ItemCatalog items, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(cell);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(text);

        var item = items.Items[cell.ItemId];
        return item.Discardable ? null : Format(text, DiscardRejectedKey, text[item.NameKey]);
    }

    /// <summary>每一格画什么：先随身栏那一排，再网格按格号排（与 <see cref="BagControls.PlaceOf"/> 同一个号）；空格是 <c>null</c>，只画格子。</summary>
    public static IReadOnlyList<BagCell?> CellsOf(Bag bag)
    {
        ArgumentNullException.ThrowIfNull(bag);

        return [.. bag.Carry.Concat(bag.Slots).Select(slot => slot is { } stack ? CellOf(stack, bag.Items) : null)];
    }

    /// <summary>
    /// 页上第 <paramref name="index"/> 格在第几列、第几行：随身栏那几格占开头那一行、从第 0 列起，与网格左边对齐，网格从下一行开始。
    /// </summary>
    /// <remarks>
    /// 随身栏那一排比网格宽也不折行（<see cref="BagPageLayout.CarryRows"/>），页照它排宽（<see cref="BagPageLayout.PageColumns"/>）。
    /// 随身栏那一排与网格之间画出来隔一组，那一段不算一行（<see cref="BagPageLayout.CellOrigin"/>）。
    /// </remarks>
    public static (int Column, int Row) PositionOf(Bag bag, int index)
    {
        var place = BagControls.PlaceOf(bag, index);
        var columns = bag.GridWidth;
        return place.InCarry
            ? (place.Index, 0)
            : (place.Index % columns, BagPageLayout.CarryRows(bag.CarryCount) + (place.Index / columns));
    }

    /// <summary>页上第 <paramref name="index"/> 格被哪一堆盖着：那一堆左上角那一格在页上的号；空着是 <c>null</c>。</summary>
    /// <remarks>点到一块里的任何一格都是那一堆，所以拿起、下面那一行与丢弃都先经这里找到它。</remarks>
    public static int? AnchorIndexOf(Bag bag, int index) =>
        bag.AnchorOf(BagControls.PlaceOf(bag, index)) is not { } at ? null : IndexOf(bag, at);

    /// <summary>每一堆占的那一块：随身栏那一排里的各占一格，网格里的照占地占一块。先随身栏、再网格按格号排。</summary>
    public static IReadOnlyList<BagBlock> BlocksOf(Bag bag)
    {
        ArgumentNullException.ThrowIfNull(bag);

        var blocks = new List<BagBlock>();
        for (var i = 0; i < bag.CarryCount + bag.SlotCount; i++)
        {
            var place = BagControls.PlaceOf(bag, i);
            if (bag.StackAt(place) is not { } stack)
            {
                continue;
            }

            var footprint = bag.Items.Items[stack.ItemId].Footprint;
            var (column, row) = PositionOf(bag, i);
            blocks.Add(new BagBlock(i, column, row, footprint.Width, footprint.Height, CellOf(stack, bag.Items)));
        }

        return blocks;
    }

    /// <summary>
    /// 拿着页上第 <paramref name="grabbed"/> 格那一堆、指着第 <paramref name="pointed"/> 格时，那一堆画在哪、放不放得下；
    /// 指着的就是拿起时点的那一格（点下去是放回去）时是 <c>null</c>，它待在原处。
    /// </summary>
    /// <remarks>
    /// 照挪的规则算：落在 <see cref="Bag.LandingOf"/> 那一处 —— 拿起时点的那一格对准指着的那一格，会出网格时往里挪到刚好放进去，
    /// 所以那一块永远画在网格里。指着另一堆同标识的东西是合进去，那一块就是那一堆。大东西指着随身栏那一排进不去，
    /// 它待在原处，只在指着的那一格画放不下（<see cref="BagDropPreview.StaysHome"/>）。
    /// 放不放得下问 <see cref="Bag.PreviewMove"/>，与按下去时是同一套判法。
    /// </remarks>
    public static BagDropPreview? DropPreviewOf(Bag bag, int grabbed, int pointed)
    {
        ArgumentNullException.ThrowIfNull(bag);
        if (grabbed == pointed)
        {
            return null;
        }

        var from = BagControls.PlaceOf(bag, grabbed);
        var to = BagControls.PlaceOf(bag, pointed);
        var anchor = bag.AnchorOf(from)
            ?? throw new ArgumentException($"背包{from}空着，手上不可能拿着东西", nameof(grabbed));
        var moving = bag.StackAt(anchor)!.Value;
        var result = bag.PreviewMove(from, to);
        var fits = result is BagMoveResult.Moved or BagMoveResult.Merged;

        if (bag.AnchorOf(to) is { } at && at != anchor && bag.StackAt(at) is { } other
            && other.Holds(moving.ItemId, moving.Stars))
        {
            var target = BlocksOf(bag).Single(b => b.Index == IndexOf(bag, at));
            return new BagDropPreview(target.Column, target.Row, target.Width, target.Height, fits, StaysHome: false);
        }

        if (result == BagMoveResult.TooBigForCarry || bag.LandingOf(from, to) is not { } landing)
        {
            var (column, row) = PositionOf(bag, pointed);
            return new BagDropPreview(column, row, 1, 1, Fits: false, StaysHome: true);
        }

        var (landColumn, landRow) = PositionOf(bag, IndexOf(bag, landing));
        var footprint = bag.Items.Items[moving.ItemId].Footprint;
        return new BagDropPreview(landColumn, landRow, footprint.Width, footprint.Height, fits, StaysHome: false);
    }

    /// <summary>右边那一列写什么：名字、稀有度与类别、几颗星，下面是描述；无品质的东西不写星那一行。</summary>
    public static BagDetail DetailOf(BagCell cell, ItemCatalog items, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(cell);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(text);

        var item = items.Items[cell.ItemId];
        var kind = Format(
            text,
            DetailKindKey,
            text[TierOf(items.Rarities, item.RarityId).NameKey],
            text[items.Categories[item.CategoryId].NameKey]);
        return new BagDetail(
            cell.ItemId,
            cell.Stars,
            item.Footprint.Width,
            item.Footprint.Height,
            cell.Count,
            text[item.NameKey],
            kind,
            cell.Stars is { } stars ? Format(text, DetailStarsKey, stars) : null,
            [text[item.DescriptionKey]]);
    }

    /// <summary>背包里的一处在页上是第几格：先随身栏那一排，再网格（与 <see cref="BagControls.PlaceOf"/> 互逆）。</summary>
    private static int IndexOf(Bag bag, BagPlace place) => place.InCarry ? place.Index : bag.CarryCount + place.Index;

    private static BagCell CellOf(ItemStack stack, ItemCatalog items) => CellFor(stack.ItemId, stack.Stars, stack.Count, items);

    /// <summary>
    /// 一格画什么：那一样、几颗星、几件，稀有度框照那一档声明的显示色，品质点照星色。背包之外装东西的网格（货架、货物箱）也照它画，
    /// 格子上的口径与背包一样。
    /// </summary>
    /// <param name="itemId">哪一样，要在册。</param>
    /// <param name="stars">几颗星；无品质的是 <c>null</c>。</param>
    /// <param name="count">几件。</param>
    /// <param name="items">在册的物品、稀有度那几档与星数规矩。</param>
    public static BagCell CellFor(string itemId, int? stars, int count, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(itemId);
        ArgumentNullException.ThrowIfNull(items);

        var item = items.Items[itemId];
        return new BagCell(
            itemId,
            stars,
            count,
            TierOf(items.Rarities, item.RarityId).DisplayColor,
            stars is null ? null : items.StarColorOf(itemId));
    }

    /// <summary>按标识取一档。背包里的每一堆都核过在册，取不到就是背包与物品表不是同一份。</summary>
    private static ItemTier TierOf(IReadOnlyList<ItemTier> tiers, string id) =>
        tiers.FirstOrDefault(t => t.Id == id)
            ?? throw new InvalidOperationException($"档位「{id}」不在册 —— 背包里的东西应当在放进去时就核过");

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
