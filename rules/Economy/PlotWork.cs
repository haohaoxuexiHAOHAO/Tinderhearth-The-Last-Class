namespace Tinderhearth.Rules.Economy;

/// <summary>对一格地做的是哪一样事：照那一格的状态推，一个状态恰好一样（<see cref="PlotWorks.Of"/>）。</summary>
/// <remarks>
/// 开荒与锄地要按住、读条满了才做，播、浇、收、清枯株点一下就做（工作区根 desc/按键操作.md 的「在基地和城区里」）。
/// 不让玩家挑工具：主角干活时把灵化成要用的那一样（工作区根 desc/经营规则.md 的「主角亲自干活」），所以做哪一样只看那一格。
/// </remarks>
public enum PlotWork
{
    /// <summary>开荒：清掉石头、树木与杂草（<see cref="Plot.Clear"/>）。按住读条。</summary>
    Clear,

    /// <summary>锄地（<see cref="Plot.Till"/>）。按住读条。</summary>
    Till,

    /// <summary>播随身栏选中的种子（<see cref="Planting.TryPlantFromBag"/>）。点一下。</summary>
    Plant,

    /// <summary>浇水（<see cref="Plot.Water"/>）。点一下。</summary>
    Water,

    /// <summary>收获（<see cref="Harvesting.ByProtagonist"/>）。点一下。</summary>
    Harvest,

    /// <summary>清枯株（<see cref="Plot.ClearWithered"/>）。点一下。</summary>
    ClearWithered,
}

/// <summary>一格地此刻要做哪一样、那一样要不要按住。</summary>
public static class PlotWorks
{
    /// <summary>这一格此刻要做的那一样：未清理开荒、可耕锄地、已锄播种、在长浇水、待收收获、待清清枯株。</summary>
    /// <remarks>
    /// 它从状态推，不放成 <see cref="Plot"/> 的一个属性：那里每一个公开属性都要进存档，有测试盯着（代码仓
    /// tests/Economy/WorldShardsTests.cs 的「地块分片存的正是一格地的全部状态」），而推得出来的东西不该存。
    /// </remarks>
    public static PlotWork Of(PlotState state) => state switch
    {
        PlotState.Uncleared => PlotWork.Clear,
        PlotState.Cleared => PlotWork.Till,
        PlotState.Tilled => PlotWork.Plant,
        PlotState.Planted => PlotWork.Water,
        PlotState.Harvestable => PlotWork.Harvest,
        PlotState.Withered => PlotWork.ClearWithered,
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, "一格地多了一种状态，这里没有给它一样要做的事"),
    };

    /// <summary>这一样要按住、读条满了才做：开荒与锄地。别的几样点一下就做。</summary>
    /// <remarks>
    /// 开荒与锄地对哪一格都做得了，路过时误按一下、点偏一格，那一格就被开了、锄了；播、浇、收、清枯株都有目标
    /// （手上的种子、地里的作物），不会这样。
    /// </remarks>
    public static bool IsHeld(this PlotWork work) => work is PlotWork.Clear or PlotWork.Till;

    /// <summary>这一样是不是体力活：体力活力量越高扣的精力越少（<see cref="EnergyConfig.WorkCostOf"/>）。清枯株不扣精力，不算。</summary>
    /// <remarks>
    /// 锄地、播种、浇水、收获是种植那一项，整项是体力活（工作区根 desc/技能.md 的「有哪几项」）；开荒清的是石头、树木与杂草
    /// （desc/经营规则.md 的「开荒与种植」），与那张表里的挖矿、伐木同类，也算。
    /// </remarks>
    public static bool IsPhysical(this PlotWork work) =>
        work is PlotWork.Clear or PlotWork.Till or PlotWork.Plant or PlotWork.Water or PlotWork.Harvest;
}
