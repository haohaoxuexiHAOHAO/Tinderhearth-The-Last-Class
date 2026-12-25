using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Combat;

/// <summary>掉出来的一样：哪一种、几颗星、几件。拿到手时掷过变异，变异了的就是变异出来的那一种。</summary>
/// <param name="Item">哪一种。</param>
/// <param name="Stars">几颗星；不带品质的是 <c>null</c>。</param>
/// <param name="Count">几件，至少 1。</param>
public sealed record LootStack(ItemDefinition Item, int? Stars, int Count);

/// <summary>一场里打死敌人掉的东西进谁的背包、照什么掷：每个人一个背包，按角色标识给；拿到手那一刻掷变异照 <see cref="LootConfig"/>。</summary>
/// <remarks>
/// 规则在工作区根 desc/战斗规则.md 的「东西归谁」与「地上不放东西」：不留尸体的敌人被打死，掉落直接给击杀者，进他自己的背包。
/// 出征时给的是世界状态里那几个背包（<see cref="For"/>），打的时候直接放进去，三种收场都留着；讨伐那一间屋没有世界状态，
/// 不给它，打死敌人不掉东西。怎么搭在设计仓 design/战利品系统.md。
/// </remarks>
public sealed class BattleLoot
{
    private readonly Dictionary<string, Bag> _bags;

    /// <param name="bags">每个人的背包，按角色标识给。</param>
    /// <param name="items">在册的物品：背包装的就是这一份里的，掉落对着它核，会不会变异读它。</param>
    /// <param name="config">拿到手时变异的几率。</param>
    public BattleLoot(IReadOnlyDictionary<string, Bag> bags, ItemCatalog items, LootConfig config)
    {
        ArgumentNullException.ThrowIfNull(bags);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(config);
        _bags = new Dictionary<string, Bag>(bags, StringComparer.Ordinal);
        Items = items;
        Config = config;
    }

    /// <summary>在册的物品。</summary>
    public ItemCatalog Items { get; }

    /// <summary>拿到手时变异的几率。</summary>
    public LootConfig Config { get; }

    /// <summary>
    /// 背包是哪一局里的：开宝箱掷的那一串从它定下，开成了记在它上面（<see cref="ChestOpening"/>）。出征时就是那一份世界；
    /// 只给了背包、没给世界的那一场是 <c>null</c>，开不了宝箱。
    /// </summary>
    public WorldState? World { get; private init; }

    /// <summary>在册的宝箱定义，按宝箱的标识给；没给世界的那一场是空的。</summary>
    public IReadOnlyDictionary<string, ChestDefinition> Chests { get; private init; } = new Dictionary<string, ChestDefinition>();

    /// <summary>
    /// 出征时那一份：主角的背包加上名册里每个学生的背包，都是世界状态里那几个，拿到的直接放进去；背包里的宝箱照 <paramref name="chests"/> 开。
    /// </summary>
    public static BattleLoot For(WorldState world, LootConfig config, IReadOnlyDictionary<string, ChestDefinition> chests)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(chests);
        var bags = new Dictionary<string, Bag>(world.StudentBags, StringComparer.Ordinal)
        {
            [CharacterDefinition.ProtagonistId] = world.Bag,
        };
        return new BattleLoot(bags, world.Bag.Items, config) { World = world, Chests = chests };
    }

    /// <summary>这个人的背包；没有是 <c>null</c>。</summary>
    public Bag? BagOf(string characterId)
    {
        ArgumentNullException.ThrowIfNull(characterId);
        return _bags.GetValueOrDefault(characterId);
    }
}
