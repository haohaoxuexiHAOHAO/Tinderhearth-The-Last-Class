using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>主角在地里收一株的结果。</summary>
/// <remarks>放不下分两种，与 <see cref="BagRefusal"/> 一一对应：玩家要知道该腾东西还是挪一挪。</remarks>
public enum HarvestStatus
{
    /// <summary>收上来了，进了背包。</summary>
    Stored,

    /// <summary>背包满了，一格空的都没有，整份拒收：那一格照旧待收，一样不变。</summary>
    BagFull,

    /// <summary>背包里有空格，却凑不出一块放得下它整块占地的空地，整份拒收：那一格照旧待收，一样不变。挪一挪就放得下。</summary>
    NoRoomForSize,

    /// <summary>这一格现在不是待收，什么都没发生。</summary>
    NotHarvestable,
}

/// <summary>收一株的结果，加上那一份走生产那条管道走成了什么样。</summary>
/// <param name="Status">收成了、为什么放不下，还是不是待收。</param>
/// <param name="Delivery">那一份走完管道的结果；放不下时 <c>Stored</c> 是 <c>false</c>、里面是本该收上来的那一份。不是待收时是 <c>null</c>。</param>
public readonly record struct HarvestAttempt(HarvestStatus Status, ProductionOutcome? Delivery);

/// <summary>主角亲手收获那一道闸：先算收上来什么，经生产那条管道放进他的背包，放进去了才动地块。</summary>
/// <remarks>
/// 背包满了收不进时那一株还留在地里（设计仓 design/背包系统.md 的「满了怎么办」一节，
/// 主角亲手干活那一行：放不下就不让动手）：拒绝不许吞掉世界状态，所以收成先交给管道，管道入库成了才改那一格。
/// 背包那一侧是整份拒收、一件不变，地块那一侧是先算不改，两边都没动过，放不下的那一下就什么都没发生。
/// </remarks>
public static class Harvesting
{
    /// <summary>收上来的那一份的品质，变没变异都是这一档。</summary>
    /// <remarks>
    /// 这是占位：设计仓 design/地块系统.md 写的是读种植那项经营技能，而技能还不存在，所以先取旧的品质档里日常那一档；
    /// 技能落地时换成读技能（设计仓台账 GP-45）。品质已经改成几颗星（设计仓 design/物品系统.md 的「品质是几颗星」一节），
    /// 这一格跟着换的事记在设计仓台账 GP-194。
    /// </remarks>
    public const string HarvestQualityId = "common";

    /// <summary>收获要用的那一档品质在不在册：不在当场抛。启动时核一次，不等第一次收获才发现。</summary>
    public static void RequireQualitiesIn(ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(items);

        if (items.Qualities.All(q => q.Id != HarvestQualityId))
        {
            throw new InvalidDataException($"收获要用的品质「{HarvestQualityId}」不在册 —— 收上来的那一份是这一档");
        }
    }

    /// <summary>主角亲手收这一格。</summary>
    /// <param name="plot">那一格地。</param>
    /// <param name="crop">这一格里那种作物的定义。</param>
    /// <param name="rule">算收几件要用的那几个量。</param>
    /// <param name="protagonistBag">主角的背包。</param>
    public static HarvestAttempt ByProtagonist(Plot plot, CropDefinition crop, HarvestYieldRule rule, Bag protagonistBag)
    {
        ArgumentNullException.ThrowIfNull(plot);
        ArgumentNullException.ThrowIfNull(crop);
        ArgumentNullException.ThrowIfNull(protagonistBag);

        // 产出：这一株收上来几件、是哪一种。只算，不改这一格。
        if (!plot.PeekHarvest(crop, rule, out var harvest))
        {
            return new HarvestAttempt(HarvestStatus.NotHarvestable, null);
        }

        var goods = new ProducedGoods(YieldOf(crop, harvest.Mutated, protagonistBag.Items), HarvestQualityId, harvest.Count);

        // 归属、付酬与入库在管道里走。放不下的话背包一件不变，这一格也还没动过；背包没变，问出来的就是这一次放不下的原因。
        var delivery = ProductionPipeline.Deliver(Producer.Protagonist, goods, protagonistBag);
        if (!delivery.Stored)
        {
            var status = protagonistBag.RefusalFor(goods.ItemId, goods.QualityId, goods.Count) switch
            {
                BagRefusal.Full => HarvestStatus.BagFull,
                BagRefusal.NoRoomForSize => HarvestStatus.NoRoomForSize,
                var other => throw new InvalidOperationException(
                    $"入库被拒，背包却答放不下的原因是 {other?.ToString() ?? "放得下"} —— 两处判的不是同一件事"),
            };
            return new HarvestAttempt(status, delivery);
        }

        // 进了背包才改这一格。算的那一半与上面是同一处，收出来的必定是同一份；对不上是代码的错，不是放不下。
        if (!plot.TryHarvest(crop, rule, out var committed) || committed != harvest)
        {
            throw new InvalidOperationException(
                $"这一格先算出来的是 {harvest}，真收的时候却是 {committed} —— 算与改分叉了");
        }

        return new HarvestAttempt(HarvestStatus.Stored, delivery);
    }

    /// <summary>这一株收上来是哪一种：变了的是产出那一样变异出来的那一种，没变的就是产出那一样。</summary>
    /// <remarks>
    /// 结算只给会变异的作物掷（<see cref="StandardSettlement"/>），所以变了的那一株，产出那一样照理写着变成哪一种。
    /// 没写的只会是数据后来改成了不会变异、旧档里那一株已经变了：照常收成原来那一种，不让那一格一直收不下来。
    /// </remarks>
    private static string YieldOf(CropDefinition crop, bool mutated, ItemCatalog items) =>
        mutated && crop.MutatedYieldItemId(items) is string mutatedInto ? mutatedInto : crop.YieldItemId;
}
