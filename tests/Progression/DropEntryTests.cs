using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Combat;
using Tinderhearth.Rules.Tests.Economy;
using Xunit;

namespace Tinderhearth.Rules.Tests.Progression;

/// <summary>角色定义上写的掉落：对着在册的物品核，写错的几处一次全报，一行一处；工程里那几份写得对。</summary>
public class DropEntryTests
{
    [Fact]
    public void 写对的没有一处要报()
    {
        var foe = Foe(
            "diren1",
            Drop(TestBags.TurnipSeed, stars: null, chance: 1, count: 2),
            Drop(TestBags.Turnip, stars: TestBags.ThreeStars, chance: 0.25, count: 1),
            Drop(TestBags.MutatedTurnip, stars: TestBags.OneStar, chance: 0.5, count: 30));

        Assert.Empty(DropEntry.Problems([foe, TestCharacters.Definition("jin", constitution: 5)], TestBags.Items));
    }

    /// <summary>每一处写错都点名是哪个角色、第几条、错在哪，一次全报，不是改一处重跑一次才看见下一处。</summary>
    [Fact]
    public void 写错的几处一次全报_点名角色与第几条()
    {
        var foe = Foe(
            "diren1",
            Drop("no_such_item", stars: 1),
            Drop(TestBags.Turnip, stars: null),
            Drop(TestBags.TurnipSeed, stars: 2),
            Drop(TestBags.Turnip, stars: 11),
            Drop(TestBags.TurnipSeed, stars: null, chance: 0),
            Drop(TestBags.TurnipSeed, stars: null, chance: 1.5),
            Drop(TestBags.TurnipSeed, stars: null, chance: double.NaN),
            Drop(TestBags.TurnipSeed, stars: null, count: 0),
            Drop("  ", stars: null));
        var other = Foe("diren2", Drop("typo", stars: null));

        var problems = DropEntry.Problems([other, foe], TestBags.Items);

        Assert.Collection(
            problems,
            p => Assert.Equal("角色 diren1 的掉落第 1 条：物品「no_such_item」不在册", p),
            p => Assert.Equal($"角色 diren1 的掉落第 2 条：「{TestBags.Turnip}」带品质，没写几颗星", p),
            p => Assert.Equal($"角色 diren1 的掉落第 3 条：「{TestBags.TurnipSeed}」不带品质，却写着 2 星", p),
            p => Assert.Equal($"角色 diren1 的掉落第 4 条：「{TestBags.Turnip}」写着 11 星，星数要在 1 到 10 之间", p),
            p => Assert.Equal("角色 diren1 的掉落第 5 条的几率是 0：要大于 0、不大于 1，写小数，1 是一定掉", p),
            p => Assert.Matches(@"^角色 diren1 的掉落第 6 条的几率是 1\S5：要大于 0、不大于 1，写小数，1 是一定掉$", p),
            p => Assert.Matches(@"^角色 diren1 的掉落第 7 条的几率是 \S+：要大于 0、不大于 1，写小数，1 是一定掉$", p),
            p => Assert.Equal("角色 diren1 的掉落第 8 条掉 0 件：至少 1 件", p),
            p => Assert.Equal("角色 diren1 的掉落第 9 条没写掉哪一样（ItemId）", p),
            p => Assert.Equal("角色 diren2 的掉落第 1 条：物品「typo」不在册", p));
    }

    [Fact]
    public void 写成空的一条报出来()
    {
        var foe = Foe("diren1", [null!]);

        Assert.Equal(["角色 diren1 的掉落第 1 条是空的：没有就把它删掉"], DropEntry.Problems([foe], TestBags.Items));
    }

    [Fact]
    public void 有不对的当场抛_报错里列着每一处()
    {
        var foe = Foe("diren1", Drop("no_such_item", stars: 1), Drop(TestBags.TurnipSeed, stars: null, count: 0));

        var error = Assert.Throws<InvalidDataException>(() => DropEntry.RequireValid([foe], TestBags.Items));

        Assert.Contains("有 2 处对不上", error.Message, StringComparison.Ordinal);
        Assert.Contains("物品「no_such_item」不在册", error.Message, StringComparison.Ordinal);
        Assert.Contains("掉 0 件", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// 工程里每个角色写的掉落都对得上工程里的物品；两个占位敌人各有一条一定掉的，实机打死一个就看得到；主角与学生什么都不掉。
    /// </summary>
    [Fact]
    public void 工程里的掉落都对得上工程里的物品()
    {
        var characters = ShippedCombat.Content().Characters;

        Assert.Empty(DropEntry.Problems(characters.Values, ShippedItems.Load()));
        Assert.All(["diren1", "diren2"], id => Assert.Contains(characters[id].Drops, d => d.Chance == 1));
        Assert.Empty(characters[CharacterDefinition.ProtagonistId].Drops);
        Assert.Empty(characters["xuesheng"].Drops);
    }

    private static CharacterDefinition Foe(string id, params DropEntry[] drops) => TestBattles.Character(id) with { Drops = drops };

    private static DropEntry Drop(string itemId, int? stars, double chance = 1, int count = 1) =>
        new() { ItemId = itemId, Stars = stars, Chance = chance, Count = count };
}
