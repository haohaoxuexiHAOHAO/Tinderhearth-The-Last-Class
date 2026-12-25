namespace Tinderhearth.Rules.Economy;

/// <summary>从家旁边的货物箱拿一堆进背包的结果。</summary>
public enum CargoTakeResult
{
    /// <summary>那一堆整堆进了背包，箱里那一堆没了。</summary>
    Taken,

    /// <summary>合进了背包里同一样没满的那一堆，合到堆上限为止；剩下的那几件还在箱里。</summary>
    PartlyTaken,

    /// <summary>指着的那一处放不下：压着别的东西，或者同一样的那一堆满了。什么都没动，那一堆留在箱里。</summary>
    Blocked,

    /// <summary>占不止一格的东西放不进随身栏那一排。什么都没动，那一堆留在箱里。</summary>
    TooBigForCarry,
}

/// <summary>从家旁边的货物箱拿东西进主角的背包：点箱里一堆拿起来，再点背包里一处放下。</summary>
/// <remarks>
/// 规则在工作区根 desc/经营规则.md 的「背包与仓库」：货物箱到背包是拿，按一下拿起、再按一下放下，两个网格之间也这样挪。
/// 落在背包里哪一处照背包自己那一套（<see cref="Bag.PutAt"/>），放不下就不拿，那一堆一件不少地留在箱里。
/// 这里只有从箱里往背包这一个方向：货物箱只出不进（设计仓 design/背包系统.md 的「满了怎么办」）。
/// 怎么搭在设计仓 design/经济系统.md 的「货物箱」一节。
/// </remarks>
public static class CargoTaking
{
    /// <summary>把箱里第 <paramref name="stack"/> 堆（从 0 数，按送来的先后）拿到背包里指着的那一处。</summary>
    /// <param name="world">现在那一份世界：货物箱与主角的背包都在它上面。</param>
    /// <param name="stack">箱里第几堆。越界是调用方的错，当场抛。</param>
    /// <param name="pointed">指着背包里的哪一处。</param>
    /// <returns>拿过去了、只拿过去一部分、或者为什么一件都没拿。</returns>
    public static CargoTakeResult Take(WorldState world, int stack, BagPlace pointed)
    {
        ArgumentNullException.ThrowIfNull(world);
        return Take(world.Cargo, world.Bag, stack, pointed);
    }

    /// <summary>
    /// 把这一处里第 <paramref name="stack"/> 堆拿到这个背包里指着的那一处：家旁边的货物箱，或者战斗区域里留在原地的包裹
    /// （<see cref="Combat.Parcel"/>），两处是同一个摆法、同一个拿法。
    /// </summary>
    /// <param name="box">从哪拿。</param>
    /// <param name="bag">拿进谁的背包。</param>
    /// <param name="stack">第几堆，从 0 数。越界是调用方的错，当场抛。</param>
    /// <param name="pointed">指着背包里的哪一处。</param>
    public static CargoTakeResult Take(CargoBox box, Bag bag, int stack, BagPlace pointed)
    {
        ArgumentNullException.ThrowIfNull(box);
        ArgumentNullException.ThrowIfNull(bag);
        ArgumentOutOfRangeException.ThrowIfNegative(stack);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(stack, box.Stacks.Count);

        // 背包先核完、放进去，箱里再少同样的件数：放进去了几件，箱里就少几件，一件不多一件不少。
        var moving = box.Stacks[stack];
        var put = bag.PutAt(pointed, moving.ItemId, moving.Stars, moving.Count);
        if (put.Taken > 0)
        {
            box.Take(stack, put.Taken);
        }

        return put.Result switch
        {
            BagPutResult.Placed => CargoTakeResult.Taken,
            BagPutResult.Merged => put.Taken == moving.Count ? CargoTakeResult.Taken : CargoTakeResult.PartlyTaken,
            BagPutResult.Blocked => CargoTakeResult.Blocked,
            BagPutResult.TooBigForCarry => CargoTakeResult.TooBigForCarry,
            _ => throw new InvalidOperationException($"背包放进来一堆多了一种结果 {put.Result}，这里没有接它"),
        };
    }
}
