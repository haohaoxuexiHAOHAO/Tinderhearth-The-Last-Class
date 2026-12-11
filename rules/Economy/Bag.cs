using Tinderhearth.Rules.Foundation.Config;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>背包里的一堆：同一种物品、同一个品质，件数不超过那种物品的堆上限。</summary>
/// <param name="ItemId">哪一种物品。</param>
/// <param name="QualityId">哪一档品质；那种物品声明了无品质时是 <c>null</c>，只按种类分堆。</param>
/// <param name="Count">几件，至少 1：一件都没有的格是空格，不是一堆零件。</param>
/// <param name="AcquiredSequence">
/// 这一堆最近一次进东西的先后序号，从 1 数起，越大越近；只拿来比先后，不是一个计数。一次放进去的那一份分成了几堆，
/// 那几堆是同一个序号。一键整理别的都比不出先后时，最近进来的在前（设计仓 design/背包系统.md 的「一键整理」一节）。
/// </param>
public readonly record struct ItemStack(string ItemId, string? QualityId, int Count, int AcquiredSequence)
{
    /// <summary>这一堆与给定的种类和品质是不是同一个堆标识。</summary>
    public bool Holds(string itemId, string? qualityId) =>
        string.Equals(ItemId, itemId, StringComparison.Ordinal) && string.Equals(QualityId, qualityId, StringComparison.Ordinal);
}

/// <summary>一份东西放不进背包的原因。两种说法分得开，玩家才知道该腾东西还是挪一挪。</summary>
public enum BagRefusal
{
    /// <summary>一格空的都没有：背包满了，得先腾出东西。</summary>
    Full,

    /// <summary>有空格，却凑不出一块放得下它整块占地的空地：挪一挪就放得下。</summary>
    NoRoomForSize,
}

/// <summary>背包里的一个位置：随身栏那一排的第几格，或者网格里的第几格，都从 0 数。</summary>
/// <param name="InCarry">在不在随身栏那一排。</param>
/// <param name="Index">随身栏那一排的第几格，或者网格里从左上角数起、一行一行往下的第几格。</param>
public readonly record struct BagPlace(bool InCarry, int Index)
{
    /// <summary>随身栏那一排的第几格（从 0 数）。</summary>
    public static BagPlace Carry(int index) => new(InCarry: true, index);

    /// <summary>网格里的第几格（从 0 数）。</summary>
    public static BagPlace Grid(int cell) => new(InCarry: false, cell);

    /// <summary>写成「随身栏第几格」或「网格第几格」，从 1 数。</summary>
    public override string ToString() => InCarry ? $"随身栏第 {Index + 1} 格" : $"网格第 {Index + 1} 格";
}

/// <summary>挪一堆的结果。</summary>
public enum BagMoveResult
{
    /// <summary>挪过去了：要放的那一块全空着（这一堆自己原来占的格算空）。件数、品质、序号都不变。</summary>
    Moved,

    /// <summary>指着的是另一堆同标识的东西：合进去了，到堆上限为止，剩下的留在原处。</summary>
    Merged,

    /// <summary>
    /// 放不下，什么都没动：要放的那一块压到别的堆，或者指着的同标识那一堆已经满了。不互换。
    /// 对准了会出网格不算放不下，往里挪（<see cref="Bag.LandingOf"/>）。
    /// </summary>
    Blocked,

    /// <summary>占不止一格的东西放不进随身栏那一排，什么都没动。</summary>
    TooBigForCarry,
}

/// <summary>从背包外面放进来一堆（家旁边的货物箱里的一堆这一类）的结果。</summary>
public enum BagPutResult
{
    /// <summary>放下了：要放的那一块全空着，整堆落在那里。</summary>
    Placed,

    /// <summary>指着的是同标识的一堆：合进去了，到堆上限为止，放不完的那几件没进来。</summary>
    Merged,

    /// <summary>放不下，什么都没动：要放的那一块压到别的堆，或者指着的同标识那一堆已经满了。不互换。</summary>
    Blocked,

    /// <summary>占不止一格的东西放不进随身栏那一排，什么都没动。</summary>
    TooBigForCarry,
}

/// <summary>从背包外面放进来一堆的结果，与进来了几件。</summary>
/// <param name="Result">怎样了。</param>
/// <param name="Taken">进来了几件：放下了是整堆，合进去是合进去的那几件，放不下是 0。</param>
public readonly record struct BagPut(BagPutResult Result, int Taken);

/// <summary>主角的背包：一张网格加上随身栏那一排，一堆按物品的占地占一块，堆的标识是「种类 ＋ 品质」，满了只拒不丢。</summary>
/// <remarks>
/// 规则在设计仓 design/背包系统.md 的「放在哪与挪动」与「随身栏」两节：先合进没满的同标识堆（先随身栏、再网格），占 1 格的新东西先找随身栏的空格、再找网格，大的从上到下、
/// 从左到右找第一块放得下它整块占地的空地；一次放进来的那一份放不下就整份拒收。东西不能旋转，这里没有任何转向的入口。
///
/// 格号从左上角那一格数起、一行一行往下，一堆记在它左上角那一格（<see cref="Slots"/>）；随身栏那一排另记（<see cref="Carry"/>），
/// 它不属于网格，一键整理不碰它。网格多大、随身栏几格由调用方给，堆上限与占地读物品定义；给错的那一份当场抛。
///
/// 它是世界状态的一部分，跟着结算的那份副本走，所以 <see cref="Clone"/> 出来的与原件不共用任何会变的东西。
/// </remarks>
public sealed class Bag
{
    /// <summary>开新档时背包是第几级。升级跟内容与经济那一侧走（设计仓台账 GP-23）。</summary>
    public const int StartingLevel = 1;

    /// <summary>没被任何一堆盖着的格，在 <see cref="_coveredBy"/> 里记这个数。</summary>
    private const int Free = -1;

    /// <summary>随身栏那一排每一格的那一堆；空格是 <c>null</c>。那里的东西都只占 1 格。</summary>
    private readonly ItemStack?[] _carry;

    /// <summary>网格每一格记的那一堆：一堆记在它左上角那一格，别的格是 <c>null</c>。</summary>
    private readonly ItemStack?[] _anchors;

    /// <summary>网格每一格被哪一堆盖着：那一堆左上角那一格的格号；空着是 <see cref="Free"/>。</summary>
    private readonly int[] _coveredBy;

    /// <summary>最近一次进东西用掉的那个序号；一次都没进过是 0。</summary>
    /// <remarks>
    /// 它只拿来让新进的东西排在已有的后面，所以不进存档：读回来时取各堆里最大的那个，排出来的先后一样
    /// （设计仓 design/存档系统.md 的「派生量」一节）。
    /// </remarks>
    private int _lastSequence;

    /// <summary>没有随身栏那一排的背包。</summary>
    /// <param name="width">网格几格宽，至少 1。</param>
    /// <param name="height">网格几格高，至少 1。</param>
    /// <param name="items">在册物品：堆上限、占地与有无品质读这里。</param>
    public Bag(int width, int height, ItemCatalog items)
        : this(width, height, carryCells: 0, items)
    {
    }

    /// <param name="width">网格几格宽，至少 1。</param>
    /// <param name="height">网格几格高，至少 1。</param>
    /// <param name="carryCells">
    /// 随身栏那一排几格，不小于 0。主角的背包照随身栏的格数，由调用方给：规则层的经营这一侧不依赖界面那一侧。
    /// </param>
    /// <param name="items">在册物品：堆上限、占地与有无品质读这里。</param>
    public Bag(int width, int height, int carryCells, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (width < 1 || height < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(width), $"背包的网格至少 1×1，实际 {width}×{height}");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(carryCells);

        GridWidth = width;
        GridHeight = height;
        Items = items;
        _carry = new ItemStack?[carryCells];
        _anchors = new ItemStack?[width * height];
        _coveredBy = new int[width * height];
        Array.Fill(_coveredBy, Free);
    }

    /// <summary>开新档时的背包：网格第一级那么大，随身栏那一排 <paramref name="carryCells"/> 格，一件东西都没有。</summary>
    public static Bag NewGame(GameConfig config, ItemCatalog items, int carryCells)
    {
        ArgumentNullException.ThrowIfNull(config);
        var grid = config.BackpackGridAt(StartingLevel);
        return new Bag(grid.Width, grid.Height, carryCells, items);
    }

    /// <summary>从存档里读回来的网格建一份没有随身栏那一排的背包，见另一个重载。</summary>
    public static Bag Restore(int width, int height, IReadOnlyList<ItemStack?> anchors, ItemCatalog items) =>
        Restore([], width, height, anchors, items);

    /// <summary>
    /// 从存档里读回来的那几堆建一份背包：随身栏那一排按格排，网格里每一堆记在它左上角那一格。哪一堆对不上 —— 物品不在册、
    /// 品质与物品的声明不符、件数不在 1 到堆上限之间、序号不为正、随身栏里放着占不止一格的东西、那一块出了网格、与别的堆压在一起
    /// —— 一次全报，一行一处：随身栏的格从 1 数，网格里的一堆写成它左上角那一格的 (列, 行)，从 0 数，与存档里记的一样。
    /// 之后新进的东西排在各堆里最大的那个序号后面。
    /// </summary>
    /// <param name="carry">随身栏那一排，按格排；<c>null</c> 是空格。项数就是随身栏几格。</param>
    /// <param name="width">网格几格宽。</param>
    /// <param name="height">网格几格高。</param>
    /// <param name="anchors">网格每一格记的那一堆，按格号排；<c>null</c> 是这一格不是哪一堆的左上角。项数必须是宽乘高。</param>
    /// <param name="items">在册物品。</param>
    public static Bag Restore(
        IReadOnlyList<ItemStack?> carry, int width, int height, IReadOnlyList<ItemStack?> anchors, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(carry);
        ArgumentNullException.ThrowIfNull(anchors);
        var bag = new Bag(width, height, carry.Count, items);
        if (anchors.Count != bag.SlotCount)
        {
            throw new ArgumentException($"{width}×{height} 的网格有 {bag.SlotCount} 格，给的却是 {anchors.Count} 格", nameof(anchors));
        }

        var problems = new List<string>();
        for (var i = 0; i < carry.Count; i++)
        {
            if (carry[i] is not { } stack)
            {
                continue;
            }

            if (bag.StackProblems(stack, $"随身栏第 {i + 1} 格", problems) is { } item)
            {
                if (!IsOneCell(item.Footprint))
                {
                    problems.Add($"随身栏第 {i + 1} 格：「{stack.ItemId}」占 {item.Footprint} 格，随身栏只放占 1 格的东西");
                    continue;
                }

                bag._carry[i] = stack;
                bag._lastSequence = Math.Max(bag._lastSequence, stack.AcquiredSequence);
            }
        }

        for (var i = 0; i < anchors.Count; i++)
        {
            var at = $"网格 {bag.CellName(i)}";
            if (anchors[i] is not { } stack || bag.StackProblems(stack, at, problems) is not { } item)
            {
                continue;
            }

            if (!bag.InGrid(i, item.Footprint))
            {
                problems.Add($"{at}：「{stack.ItemId}」占 {item.Footprint} 格，从这里往右下摆出了 {width}×{height} 的网格");
                continue;
            }

            var clash = bag.CellsOf(i, item.Footprint).FirstOrDefault(c => bag._coveredBy[c] != Free, Free);
            if (clash != Free)
            {
                var other = bag._coveredBy[clash];
                problems.Add(
                    $"{at}：「{stack.ItemId}」与左上角在 {bag.CellName(other)} 的「{bag._anchors[other]!.Value.ItemId}」压在一起");
                continue;
            }

            bag.Put(i, stack);
            bag._lastSequence = Math.Max(bag._lastSequence, stack.AcquiredSequence);
        }

        return problems.Count == 0
            ? bag
            : throw new InvalidDataException($"背包有 {problems.Count} 处对不上：\n  " + string.Join("\n  ", problems));
    }

    /// <summary>在册物品：堆上限、占地与有无品质读这里。</summary>
    public ItemCatalog Items { get; }

    /// <summary>网格几格宽。</summary>
    public int GridWidth { get; }

    /// <summary>网格几格高。</summary>
    public int GridHeight { get; }

    /// <summary>网格一共几格。随身栏那一排不算在里面，见 <see cref="CarryCount"/>。</summary>
    public int SlotCount => _anchors.Length;

    /// <summary>网格每一格记的那一堆，按格号排：一堆记在它左上角那一格，空格与被别的堆盖着的格是 <c>null</c>。</summary>
    public IReadOnlyList<ItemStack?> Slots => _anchors;

    /// <summary>随身栏那一排几格。</summary>
    public int CarryCount => _carry.Length;

    /// <summary>随身栏那一排每一格的那一堆，按格排；空格是 <c>null</c>。</summary>
    public IReadOnlyList<ItemStack?> Carry => _carry;

    /// <summary>还剩几格空着：随身栏那一排与网格合起来，没被任何一堆占着的格。</summary>
    public int EmptySlotCount => _carry.Count(s => s is null) + _coveredBy.Count(c => c == Free);

    /// <summary>一件东西都没有。</summary>
    public bool IsEmpty => _carry.All(s => s is null) && _anchors.All(s => s is null);

    /// <summary>这一处记的那一堆：随身栏那一格的，或者网格里左上角在这一格的；没有是 <c>null</c>。</summary>
    public ItemStack? StackAt(BagPlace place)
    {
        RequirePlace(place, nameof(place));
        return place.InCarry ? _carry[place.Index] : _anchors[place.Index];
    }

    /// <summary>
    /// 占着这一处的那一堆记在哪：随身栏那一格有东西就是它自己，网格里是盖着这一格的那一堆左上角那一格；空着是 <c>null</c>。
    /// </summary>
    /// <remarks>点到一堆占地里的任何一格都是那一堆：拿起、丢弃都先经这里找到它。</remarks>
    public BagPlace? AnchorOf(BagPlace place)
    {
        RequirePlace(place, nameof(place));
        if (place.InCarry)
        {
            return _carry[place.Index] is null ? null : place;
        }

        var owner = _coveredBy[place.Index];
        return owner == Free ? null : BagPlace.Grid(owner);
    }

    /// <summary>整份复制：副本与原件不共用任何会变的东西。</summary>
    public Bag Clone()
    {
        var copy = new Bag(GridWidth, GridHeight, CarryCount, Items) { _lastSequence = _lastSequence };
        _carry.CopyTo(copy._carry, 0);
        _anchors.CopyTo(copy._anchors, 0);
        _coveredBy.CopyTo(copy._coveredBy, 0);
        return copy;
    }

    /// <summary>这一份放不放得下：先合进没满的同标识堆，再找空地，全放得下才算。不改背包。</summary>
    public bool CanAdd(string itemId, string? qualityId, int count) => RefusalFor(itemId, qualityId, count) is null;

    /// <summary>这一份为什么放不下；放得下是 <c>null</c>。不改背包。</summary>
    /// <remarks>
    /// 随身栏那一排与网格里一格空的都没有是满了；还有空格、却凑不出一块够它整块占地的空地，是放不下这么大的 ——
    /// 随身栏空着而东西占不止一格，也是后一种。一份要分成几块时，按放到哪一块卡住的那一刻算。
    /// </remarks>
    public BagRefusal? RefusalFor(string itemId, string? qualityId, int count) => Plan(itemId, qualityId, count).Refusal;

    /// <summary>这一种这一品质是不是满载：没有可合的同标识堆，也没有放得下一件的空地。</summary>
    public bool IsFullFor(string itemId, string? qualityId) => !CanAdd(itemId, qualityId, 1);

    /// <summary>放进一份。放得下就全放进去、返回 <c>true</c>；放不下就一件都不放、返回 <c>false</c>，背包一件不变。</summary>
    /// <remarks>为什么放不下问 <see cref="RefusalFor"/>：放不下时背包没变，问出来的就是这一次的原因。</remarks>
    public bool TryAdd(string itemId, string? qualityId, int count)
    {
        var (plan, _) = Plan(itemId, qualityId, count);
        if (plan is null)
        {
            return false;
        }

        var stamp = ++_lastSequence;
        foreach (var (place, take) in plan)
        {
            var stack = new ItemStack(itemId, qualityId, (StackAt(place)?.Count ?? 0) + take, stamp);
            if (place.InCarry)
            {
                _carry[place.Index] = stack;
            }
            else if (_anchors[place.Index] is null)
            {
                Put(place.Index, stack);
            }
            else
            {
                _anchors[place.Index] = stack;
            }
        }

        return true;
    }

    /// <summary>一次放进好几份：全放得下才动手，有一份放不下就一件都不放，背包一件不变。</summary>
    /// <remarks>
    /// 按给的先后一份一份放，与一份一份调 <see cref="TryAdd"/> 放出来的摆法一样；先在一份副本上放一遍，全成了才换上去。
    /// 调用方给错的（物品不在册、品质那一位对不上、件数不为正）照样当场抛，不当成放不下。
    /// </remarks>
    public bool TryAddAll(IReadOnlyList<(string ItemId, string? QualityId, int Count)> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);

        var trial = Clone();
        foreach (var (itemId, qualityId, count) in parts)
        {
            if (!trial.TryAdd(itemId, qualityId, count))
            {
                return false;
            }
        }

        trial._carry.CopyTo(_carry, 0);
        trial._anchors.CopyTo(_anchors, 0);
        trial._coveredBy.CopyTo(_coveredBy, 0);
        _lastSequence = trial._lastSequence;
        return true;
    }

    /// <summary>从网格里左上角在第 <paramref name="cell"/> 格（从 0 数）的那一堆拿走几件，见另一个重载。</summary>
    public bool TryRemoveAt(int cell, int count) => TryRemoveAt(BagPlace.Grid(cell), count);

    /// <summary>从这一处记的那一堆拿走几件。拿完那一格（网格里是那一块）空出来。</summary>
    /// <returns>这一处没有一堆、或者件数不够，就一件都不拿、返回 <c>false</c>。</returns>
    /// <remarks>位置越界、件数不为正是调用方的错，当场抛。拿走不改那一堆的先后序号：那个序号记的是最近一次什么时候进来的。</remarks>
    public bool TryRemoveAt(BagPlace place, int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        if (StackAt(place) is not { } stack || stack.Count < count)
        {
            return false;
        }

        if (stack.Count == count)
        {
            Remove(place);
        }
        else
        {
            Replace(place, stack with { Count = stack.Count - count });
        }

        return true;
    }

    /// <summary>挪网格里的一堆，见另一个重载。格号从 0 数。</summary>
    public BagMoveResult Move(int grabbed, int pointed) => Move(BagPlace.Grid(grabbed), BagPlace.Grid(pointed));

    /// <summary>
    /// 挪一堆：拿起占着 <paramref name="grabbed"/> 的那一堆，放到指着的 <paramref name="pointed"/>，拿起时点的那一格对准指着的那一格。
    /// </summary>
    /// <remarks>
    /// 规则在设计仓 design/背包系统.md 的「放在哪与挪动」一节：指着的那一格是另一堆
    /// 同标识的，合进去、到堆上限为止，剩下的留在原处；不然落在 <see cref="LandingOf"/> 那一处 —— 对准会出网格时往里挪到刚好放进去 ——
    /// 那一块全空着（这一堆自己原来占的格算空）就挪过去，压到别的堆就什么都不动，不互换。
    /// 随身栏那一排与网格之间照同一套，占不止一格的东西进不了那一排。
    ///
    /// 挪过去的那一堆件数、品质、序号都不变；合堆时被合进去的那一堆记两堆里较近的那个序号，与一键整理并堆同一个口径。
    /// 拿起的那一处空着、位置越界是调用方的错，当场抛：空格拿不起来。
    /// </remarks>
    public BagMoveResult Move(BagPlace grabbed, BagPlace pointed)
    {
        RequirePlace(pointed, nameof(pointed));
        var from = AnchorOf(grabbed)
            ?? throw new ArgumentException($"背包{grabbed}空着，没有东西拿得起来", nameof(grabbed));
        var moving = StackAt(from)!.Value;

        if (AnchorOf(pointed) is { } at && at != from && StackAt(at) is { } other && other.Holds(moving.ItemId, moving.QualityId))
        {
            return MergeInto(from, moving, at, other);
        }

        var footprint = FootprintOf(moving);
        if (pointed.InCarry && !IsOneCell(footprint))
        {
            return BagMoveResult.TooBigForCarry;
        }

        if (DropPlace(grabbed, from, pointed, footprint) is not { } to)
        {
            return BagMoveResult.Blocked;
        }

        Remove(from);
        Place(to, moving);
        return BagMoveResult.Moved;
    }

    /// <summary>挪一堆会是什么结果，不改背包：背包页在按下去之前照它画放得下与放不下。</summary>
    /// <remarks>在一份副本上挪一次，所以与 <see cref="Move"/> 永远是同一套判法，不另写一份会分叉的规则。</remarks>
    public BagMoveResult PreviewMove(BagPlace grabbed, BagPlace pointed) => Clone().Move(grabbed, pointed);

    /// <summary>
    /// 从背包外面放进来一堆（家旁边的货物箱里的一堆这一类），放到指着的 <paramref name="pointed"/>：与在背包里挪一堆同一套落法，
    /// 只是那一堆原来不在背包里。
    /// </summary>
    /// <remarks>
    /// 规则在设计仓 design/背包系统.md 的「放在哪与挪动」一节，两个网格之间也照它（工作区根 desc/经营规则.md 的「背包与仓库」）。
    /// 指着的那一格被同标识的一堆盖着，就合进去、到堆上限为止，放不完的那几件不进来；那一堆满了是放不下。不然这一堆的左上角
    /// 对准指着的那一格，会出网格时往里挪到刚好放进去；那一块全空着才放下，压到别的东西就什么都不动，不互换。随身栏那一排只放占 1 格的东西。
    /// 进来的那一堆记一个新的序号：它是最近进来的，与 <see cref="TryAdd"/> 同一个口径。
    ///
    /// 一次放进来的不超过那一样的堆上限：外面那一堆也是照堆上限分好的。物品不在册、品质那一位对不上、件数不对、位置越界是调用方的错，当场抛。
    /// </remarks>
    /// <param name="pointed">指着背包里的哪一处。</param>
    /// <param name="itemId">哪一样。</param>
    /// <param name="qualityId">哪一档品质；不带品质的东西是 <c>null</c>。</param>
    /// <param name="count">几件：1 到那一样的堆上限。</param>
    public BagPut PutAt(BagPlace pointed, string itemId, string? qualityId, int count)
    {
        RequirePlace(pointed, nameof(pointed));
        if (ProblemOf(itemId, qualityId, count, Items) is string problem)
        {
            throw count < 1 ? new ArgumentOutOfRangeException(nameof(count), problem) : new ArgumentException(problem);
        }

        var item = Items.Items[itemId];
        if (count > item.StackLimit)
        {
            throw new ArgumentOutOfRangeException(
                nameof(count), $"「{itemId}」一堆最多 {item.StackLimit} 件，一次要放进来 {count} 件");
        }

        if (AnchorOf(pointed) is { } at && StackAt(at) is { } target && target.Holds(itemId, qualityId))
        {
            var take = Math.Min(item.StackLimit - target.Count, count);
            if (take < 1)
            {
                return new BagPut(BagPutResult.Blocked, 0);
            }

            Replace(at, target with { Count = target.Count + take, AcquiredSequence = ++_lastSequence });
            return new BagPut(BagPutResult.Merged, take);
        }

        if (pointed.InCarry && !IsOneCell(item.Footprint))
        {
            return new BagPut(BagPutResult.TooBigForCarry, 0);
        }

        // 外面拿进来的那一堆没有「拿起时点的是哪一格」，左上角就对准指着的那一格：照挪一堆的落法，拿起时点的就是左上角。
        if (Landing(pointed, pointed, pointed, item.Footprint) is not { } to || !IsFree(to, item.Footprint))
        {
            return new BagPut(BagPutResult.Blocked, 0);
        }

        Place(to, new ItemStack(itemId, qualityId, count, ++_lastSequence));
        return new BagPut(BagPutResult.Placed, count);
    }

    /// <summary>丢弃网格里第 <paramref name="cell"/> 格（从 0 数）上的那一整堆，见另一个重载。</summary>
    public BagDiscardResult TryDiscardAt(int cell) => TryDiscardAt(BagPlace.Grid(cell));

    /// <summary>丢弃占着这一处的那一整堆：点到它占地里的任何一格都是它。</summary>
    /// <remarks>
    /// 那一样声明了不可丢弃时一件都不丢，说得出是这一种（物品定义那一格，设计仓 design/物品系统.md）。丢之前那一道确认
    /// 在界面那一侧，这里只管确认之后那一下。位置越界是调用方的错，当场抛。
    /// </remarks>
    public BagDiscardResult TryDiscardAt(BagPlace place)
    {
        if (AnchorOf(place) is not { } at)
        {
            return BagDiscardResult.NothingThere;
        }

        if (!Items.Items[StackAt(at)!.Value.ItemId].Discardable)
        {
            return BagDiscardResult.NotDiscardable;
        }

        Remove(at);
        return BagDiscardResult.Discarded;
    }

    /// <summary>
    /// 一键整理网格：同标识的散堆并起来，照整理的先后（<see cref="BagOrder.Tidy"/>）一堆一堆找第一块够大的空地，
    /// 从左上往右下摆。照新的先后摆不下全部时一格不动。随身栏那一排不在网格里，整理不碰它。
    /// </summary>
    /// <returns>摆好了；或者照新的先后摆不下全部，一格都没动。</returns>
    /// <remarks>
    /// 散堆是没装满的那几堆：同一种同一品质的散堆并成满堆加至多一个零头，装满的那几堆不动它们的件数。
    /// 总数一件不变、一件都不丢、不跨容器 —— 它只动摆法。排出来的样子只由每一堆的内容定，不读原来的摆法：
    /// 整理两次与整理一次一样。并出来的那几堆记的是参与合并的那几堆里最近的那个序号。
    /// 摆不下为什么不动、为什么不先放大的、随身栏那一排为什么不动，在设计仓 design/背包系统.md 的「一键整理」一节。
    /// </remarks>
    public BagArrangeResult Tidy()
    {
        var placed = Enumerable.Range(0, _anchors.Length).Where(i => _anchors[i] is not null).ToList();
        var stacks = Merge([.. placed.Select(i => _anchors[i]!.Value)]);
        stacks.Sort(BagOrder.Tidy(Items));

        // 先在一张空的占地图上摆一遍，有一堆摆不下就什么都不改。
        var covered = Enumerable.Repeat(Free, _coveredBy.Length).ToArray();
        var anchors = new int[stacks.Count];
        for (var n = 0; n < stacks.Count; n++)
        {
            var footprint = FootprintOf(stacks[n]);
            anchors[n] = FirstFit(covered, footprint);
            if (anchors[n] == Free)
            {
                return BagArrangeResult.NoRoom;
            }

            foreach (var cell in CellsOf(anchors[n], footprint))
            {
                covered[cell] = anchors[n];
            }
        }

        foreach (var anchor in placed)
        {
            Clear(anchor);
        }

        for (var n = 0; n < stacks.Count; n++)
        {
            Put(anchors[n], stacks[n]);
        }

        return BagArrangeResult.Arranged;
    }

    /// <summary>同一种同一品质的散堆并成满堆加至多一个零头；装满的那几堆原样留着。</summary>
    private List<ItemStack> Merge(List<ItemStack> stacks)
    {
        var merged = new List<ItemStack>();
        foreach (var group in stacks.GroupBy(s => (s.ItemId, s.QualityId)))
        {
            var limit = Items.Items[group.Key.ItemId].StackLimit;
            merged.AddRange(group.Where(s => s.Count >= limit));

            var scattered = group.Where(s => s.Count < limit).ToList();
            if (scattered.Count == 0)
            {
                continue;
            }

            var latest = scattered.Max(s => s.AcquiredSequence);
            for (var left = scattered.Sum(s => s.Count); left > 0; left -= limit)
            {
                merged.Add(new ItemStack(group.Key.ItemId, group.Key.QualityId, Math.Min(limit, left), latest));
            }
        }

        return merged;
    }

    /// <summary>
    /// 算出这一份怎么放：每一处是一堆的位置与放几件。先合进没满的同标识堆（先随身栏、再网格），再一块一块找空地：
    /// 占 1 格的先找随身栏的空格、再找网格，大的直接找网格。放不下时那一份计划是 <c>null</c>，并说出原因。
    /// </summary>
    private (List<(BagPlace Place, int Take)>? Plan, BagRefusal? Refusal) Plan(string itemId, string? qualityId, int count)
    {
        if (ProblemOf(itemId, qualityId, count, Items) is string problem)
        {
            throw count < 1 ? new ArgumentOutOfRangeException(nameof(count), problem) : new ArgumentException(problem);
        }

        var item = Items.Items[itemId];
        var plan = new List<(BagPlace Place, int Take)>();
        var remaining = count;

        void MergeInto(BagPlace place, ItemStack? at)
        {
            if (remaining > 0 && at is { } stack && stack.Holds(itemId, qualityId) && stack.Count < item.StackLimit)
            {
                var take = Math.Min(item.StackLimit - stack.Count, remaining);
                plan.Add((place, take));
                remaining -= take;
            }
        }

        for (var i = 0; i < _carry.Length; i++)
        {
            MergeInto(BagPlace.Carry(i), _carry[i]);
        }

        for (var i = 0; i < _anchors.Length; i++)
        {
            MergeInto(BagPlace.Grid(i), _anchors[i]);
        }

        var carryFree = _carry.Select(s => s is null).ToArray();
        var covered = (int[])_coveredBy.Clone();
        while (remaining > 0)
        {
            var slot = IsOneCell(item.Footprint) ? Array.IndexOf(carryFree, true) : Free;
            BagPlace place;
            if (slot != Free)
            {
                carryFree[slot] = false;
                place = BagPlace.Carry(slot);
            }
            else
            {
                var anchor = FirstFit(covered, item.Footprint);
                if (anchor == Free)
                {
                    var anyFree = carryFree.Contains(true) || covered.Contains(Free);
                    return (null, anyFree ? BagRefusal.NoRoomForSize : BagRefusal.Full);
                }

                foreach (var cell in CellsOf(anchor, item.Footprint))
                {
                    covered[cell] = anchor;
                }

                place = BagPlace.Grid(anchor);
            }

            var take = Math.Min(item.StackLimit, remaining);
            plan.Add((place, take));
            remaining -= take;
        }

        return (plan, null);
    }

    /// <summary>从上到下、从左到右第一个放得下这一块的左上角；没有是 <see cref="Free"/>。</summary>
    private int FirstFit(int[] covered, ItemFootprint footprint)
    {
        for (var row = 0; row + footprint.Height <= GridHeight; row++)
        {
            for (var column = 0; column + footprint.Width <= GridWidth; column++)
            {
                var anchor = (row * GridWidth) + column;
                if (CellsOf(anchor, footprint).All(c => covered[c] == Free))
                {
                    return anchor;
                }
            }
        }

        return Free;
    }

    /// <summary>左上角在这一格的这一块整个落在网格里吗。</summary>
    private bool InGrid(int anchor, ItemFootprint footprint) =>
        (anchor % GridWidth) + footprint.Width <= GridWidth && (anchor / GridWidth) + footprint.Height <= GridHeight;

    /// <summary>左上角在这一格的这一块盖着哪几格，按格号排。调用方先保证它整个落在网格里。</summary>
    private IEnumerable<int> CellsOf(int anchor, ItemFootprint footprint)
    {
        for (var row = 0; row < footprint.Height; row++)
        {
            for (var column = 0; column < footprint.Width; column++)
            {
                yield return anchor + (row * GridWidth) + column;
            }
        }
    }

    /// <summary>
    /// 拿起占着 <paramref name="grabbed"/> 的那一堆、指着 <paramref name="pointed"/> 时，它要落在哪一处，不管那里空不空：
    /// 指着随身栏那一排是那一格；指着网格是拿起时点的那一格对准指着的那一格，那样会出网格时往里挪到刚好放进网格。
    /// 指着另一堆同标识的东西是合进去，不落在这里（见 <see cref="Move(BagPlace, BagPlace)"/>）。不改背包。
    /// </summary>
    /// <returns>落在哪；网格放不下这么大的一块（比网格还宽或还高）是 <c>null</c>。</returns>
    /// <remarks>背包页照它画手上那一堆，按下去也照它挪，两边是同一个算法，画在哪就落在哪。</remarks>
    public BagPlace? LandingOf(BagPlace grabbed, BagPlace pointed)
    {
        RequirePlace(pointed, nameof(pointed));
        var from = AnchorOf(grabbed)
            ?? throw new ArgumentException($"背包{grabbed}空着，没有东西拿得起来", nameof(grabbed));
        return Landing(grabbed, from, pointed, FootprintOf(StackAt(from)!.Value));
    }

    /// <summary>
    /// 拿起时点的是 <paramref name="grabbed"/>、记在 <paramref name="from"/> 的那一堆，指着 <paramref name="pointed"/> 放下时记在哪一处；
    /// 那一块压到别的堆、或者网格放不下这么大的一块是 <c>null</c>。这一堆自己原来占的格算空。
    /// </summary>
    private BagPlace? DropPlace(BagPlace grabbed, BagPlace from, BagPlace pointed, ItemFootprint footprint)
    {
        if (Landing(grabbed, from, pointed, footprint) is not { } to)
        {
            return null;
        }

        if (to.InCarry)
        {
            // 进得了随身栏那一排的都只占 1 格：指着的那一格就是它要放的那一处。
            return _carry[to.Index] is null || to == from ? to : null;
        }

        var self = from.InCarry ? Free : from.Index;
        return CellsOf(to.Index, footprint).All(c => _coveredBy[c] == Free || _coveredBy[c] == self) ? to : null;
    }

    /// <summary>要落在哪一处，见 <see cref="LandingOf"/>：拿起时点的那一格对准指着的那一格，出了网格就往里挪。</summary>
    private BagPlace? Landing(BagPlace grabbed, BagPlace from, BagPlace pointed, ItemFootprint footprint)
    {
        if (pointed.InCarry)
        {
            return pointed;
        }

        if (footprint.Width > GridWidth || footprint.Height > GridHeight)
        {
            return null;
        }

        // 拿起时点的那一格离左上角差几列几行；随身栏那一排里的只占 1 格，差的是零。
        var (dx, dy) = grabbed.InCarry
            ? (0, 0)
            : ((grabbed.Index % GridWidth) - (from.Index % GridWidth), (grabbed.Index / GridWidth) - (from.Index / GridWidth));
        var x = Math.Clamp((pointed.Index % GridWidth) - dx, 0, GridWidth - footprint.Width);
        var y = Math.Clamp((pointed.Index / GridWidth) - dy, 0, GridHeight - footprint.Height);
        return BagPlace.Grid((y * GridWidth) + x);
    }

    /// <summary>把记在 <paramref name="from"/> 的那一堆合进记在 <paramref name="into"/> 的同标识那一堆，到堆上限为止，剩下的留在原处。</summary>
    private BagMoveResult MergeInto(BagPlace from, ItemStack moving, BagPlace into, ItemStack target)
    {
        var take = Math.Min(Items.Items[moving.ItemId].StackLimit - target.Count, moving.Count);
        if (take < 1)
        {
            return BagMoveResult.Blocked;
        }

        Replace(into, target with
        {
            Count = target.Count + take,
            AcquiredSequence = Math.Max(target.AcquiredSequence, moving.AcquiredSequence),
        });
        if (take == moving.Count)
        {
            Remove(from);
        }
        else
        {
            Replace(from, moving with { Count = moving.Count - take });
        }

        return BagMoveResult.Merged;
    }

    /// <summary>换掉这一处记的那一堆的件数或序号；种类与品质不变，所以占地也不变。</summary>
    private void Replace(BagPlace place, ItemStack stack)
    {
        if (place.InCarry)
        {
            _carry[place.Index] = stack;
        }
        else
        {
            _anchors[place.Index] = stack;
        }
    }

    /// <summary>这一处空着放得下这么大的一块吗：随身栏那一格空着，或者网格里左上角在这一格的那一块全空着。调用方先保证那一块整个落在网格里。</summary>
    private bool IsFree(BagPlace place, ItemFootprint footprint) =>
        place.InCarry ? _carry[place.Index] is null : CellsOf(place.Index, footprint).All(c => _coveredBy[c] == Free);

    /// <summary>把一堆摆进这一处。网格里先保证那一块全空着、整个落在网格里；随身栏里先保证它只占 1 格。</summary>
    private void Place(BagPlace place, ItemStack stack)
    {
        if (place.InCarry)
        {
            _carry[place.Index] = stack;
        }
        else
        {
            Put(place.Index, stack);
        }
    }

    /// <summary>拿走这一处记的那一堆。这一处没有一堆时什么都不做。</summary>
    private void Remove(BagPlace place)
    {
        if (place.InCarry)
        {
            _carry[place.Index] = null;
        }
        else
        {
            Clear(place.Index);
        }
    }

    /// <summary>把一堆摆在网格里左上角那一格，盖上它那一块。调用方先保证那一块全空着、整个落在网格里。</summary>
    private void Put(int anchor, ItemStack stack)
    {
        _anchors[anchor] = stack;
        foreach (var cell in CellsOf(anchor, FootprintOf(stack)))
        {
            _coveredBy[cell] = anchor;
        }
    }

    /// <summary>拿走网格里左上角在这一格的那一堆，空出它那一块。这一格不是哪一堆的左上角时什么都不做。</summary>
    private void Clear(int anchor)
    {
        if (_anchors[anchor] is not { } stack)
        {
            return;
        }

        foreach (var cell in CellsOf(anchor, FootprintOf(stack)))
        {
            _coveredBy[cell] = Free;
        }

        _anchors[anchor] = null;
    }

    private ItemFootprint FootprintOf(ItemStack stack) => Items.Items[stack.ItemId].Footprint;

    /// <summary>网格里这一格写成 (列, 行)，从 0 数。</summary>
    private string CellName(int cell) => $"({cell % GridWidth}, {cell / GridWidth})";

    private static bool IsOneCell(ItemFootprint footprint) => footprint is { Width: 1, Height: 1 };

    /// <summary>读回来的一堆自己对不对；对就交出它的物品定义，不对就把问题记下、交出 <c>null</c>。</summary>
    private ItemDefinition? StackProblems(ItemStack stack, string at, List<string> problems)
    {
        if (ProblemOf(stack.ItemId, stack.QualityId, stack.Count, Items) is string problem)
        {
            problems.Add($"{at}：{problem}");
            return null;
        }

        var item = Items.Items[stack.ItemId];
        if (stack.Count > item.StackLimit)
        {
            problems.Add($"{at}：「{stack.ItemId}」有 {stack.Count} 件，超过它的堆上限 {item.StackLimit}");
        }

        if (stack.AcquiredSequence < 1)
        {
            problems.Add($"{at}：序号 {stack.AcquiredSequence} 不为正");
        }

        return item;
    }

    private void RequirePlace(BagPlace place, string name)
    {
        var count = place.InCarry ? _carry.Length : _anchors.Length;
        if (place.Index < 0 || place.Index >= count)
        {
            throw new ArgumentOutOfRangeException(
                name, $"背包的{(place.InCarry ? "随身栏" : "网格")}只有 {count} 格（从 0 数），没有第 {place.Index} 格");
        }
    }

    /// <summary>这一份对不对：件数为正、物品在册、品质那一位与物品的声明对得上。对就是 <c>null</c>。</summary>
    private static string? ProblemOf(string itemId, string? qualityId, int count, ItemCatalog items)
    {
        if (count < 1)
        {
            return $"件数至少 1，实际 {count}";
        }

        if (!items.Items.TryGetValue(itemId, out var item))
        {
            return $"物品「{itemId}」不在册";
        }

        if (item.HasQuality && qualityId is null)
        {
            return $"物品「{itemId}」声明了有品质，却没带品质";
        }

        if (!item.HasQuality && qualityId is not null)
        {
            return $"物品「{itemId}」声明了无品质，却带了品质「{qualityId}」";
        }

        return qualityId is not null && !items.Qualities.Any(q => q.Id == qualityId)
            ? $"品质「{qualityId}」不在册"
            : null;
    }
}
