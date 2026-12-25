using Tinderhearth.Rules.Economy;

namespace Tinderhearth.Rules.Combat;

/// <summary>从留在原地的包裹里拿一堆的结果。前四种是拿了或背包那一处放不下，后四种是这时候拿不了。</summary>
public enum ParcelTakeResult
{
    /// <summary>那一堆整堆进了背包。</summary>
    Taken,

    /// <summary>合进了背包里同一样没满的那一堆，合到堆上限为止；剩下的那几件还在包裹里。</summary>
    PartlyTaken,

    /// <summary>指着的那一处放不下：压着别的东西，或者同一样的那一堆满了。什么都没动。</summary>
    Blocked,

    /// <summary>占不止一格的东西放不进随身栏那一排。什么都没动。</summary>
    TooBigForCarry,

    /// <summary>这一场已经分出胜负。</summary>
    BattleOver,

    /// <summary>不是轮到的那个人的：只有打死那个敌人的人拿得了。</summary>
    NotYours,

    /// <summary>轮到的那个人离包裹远了：要站在它那一格上或挨着它。</summary>
    NotBeside,

    /// <summary>这一回合那一件占回合的事已经用掉了：拿一次就是那一件。</summary>
    TurnActionUsed,
}

/// <summary>留在原地的包裹：打死敌人时背包放不下的那几样，装在敌人倒下那一格的地上，只有打死他的那个人拿得了。</summary>
/// <remarks>
/// 规则在工作区根 desc/战斗规则.md 的「地上不放东西」：放不下的留在原地、不挡路，装成一个包裹、不分稀有度；挨着点开拿，
/// 拿一次消耗一回合；离开战斗区域就没了。里面的东西与家旁边的货物箱同一个摆法（<see cref="CargoBox"/>）：先摞到同一种、
/// 同样几颗星、没满的那几堆上，照留下的先后排。往里放只在打死敌人那一刻，拿走只经 <see cref="Battle.TakeFromParcel"/>。
/// 它只在这一场里（<see cref="Battle.Parcels"/>），不进存档。怎么搭在设计仓 design/战利品系统.md。
/// </remarks>
public sealed class Parcel
{
    internal Parcel(GridCell cell, Combatant owner)
    {
        Cell = cell;
        Owner = owner;
    }

    /// <summary>在哪一格：那个敌人倒下的那一格。</summary>
    public GridCell Cell { get; }

    /// <summary>谁的：打死那个敌人的那个人，只有他拿得了。</summary>
    public Combatant Owner { get; }

    /// <summary>里面的每一堆，照留下的先后。</summary>
    public IReadOnlyList<CargoStack> Stacks => Contents.Stacks;

    /// <summary>里面那几堆。只有这一场往里放、往外拿。</summary>
    internal CargoBox Contents { get; } = new();
}
