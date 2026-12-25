using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Economy;
using Tinderhearth.Rules.Tests.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 分进去的点在别处照算（工作区根 desc/角色面板.md 的「四项属性」）：上场时属性与面板照分过的算，精力上限照分过的体质算。
/// </summary>
/// <remarks>
/// 讨伐用工程里那一份配置，面板照属性算（体质每点给多少 HP 在 <c>data/config/combat.json</c>）；精力用测试那一份（<see cref="TestEnergy"/>）。
/// 只判「变了、往对的方向变」，不抄起步值。
/// </remarks>
public class GrowthInPlayTests
{
    private static readonly CombatContent Combat = ShippedCombat.Content();

    private static CharacterDefinition Jin => Combat.Characters[CharacterDefinition.ProtagonistId];

    /// <summary>烬升了一级、两点都分进体质。</summary>
    private static PartyGrowth TwoIntoConstitution()
    {
        var growth = new PartyGrowth();
        growth.Gain(Jin, Combat.Config.Growth.ExperienceToNext[0], Combat.Config.Growth);
        growth.Allocate(Jin, [(AttributeKind.Constitution, 2)], Combat.Config.Growth);
        return growth;
    }

    private static Battle Start(PartyGrowth growth)
    {
        var room = BattleRoom.Create(
            TestBattles.Floor(3, 1),
            [],
            [
                new StartingPosition(new GridCell(0, 0), Jin.Id, CombatSide.Ally, Target: false),
                new StartingPosition(new GridCell(1, 0), "xuesheng", CombatSide.Ally, Target: false),
                new StartingPosition(new GridCell(2, 0), "diren1", CombatSide.Enemy, Target: false),
            ],
            Combat.Characters);
        return Battle.Start(room, Combat, TestBattles.NoRolls, growth, loot: null);
    }

    [Fact]
    public void 上场时属性与面板照分过的算_HP上限变大()
    {
        var before = Start(new PartyGrowth()).Combatants[0];
        var after = Start(TwoIntoConstitution()).Combatants[0];

        Assert.Equal(Jin.Attributes.Constitution + 2, after.Attributes.Constitution);
        Assert.Equal(Jin.Attributes.Strength, after.Attributes.Strength);
        Assert.True(after.Panel.HpMax > before.Panel.HpMax);
        Assert.Equal(after.Panel.HpMax, after.Hp);
        Assert.Equal(2, after.Level);
    }

    [Fact]
    public void 精力上限照分过的体质算()
    {
        var world = TestWorlds.NewGame(PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled), TestBags.Empty());
        var jin = TestCharacters.Definition(CharacterDefinition.ProtagonistId, constitution: 5);
        var before = world.EnergyCapOf(jin, TestEnergy.Config);
        world.Growth.Gain(jin, TestBattles.Growth.ExperienceToNext[0], TestBattles.Growth);

        world.Growth.Allocate(jin, [(AttributeKind.Constitution, 2)], TestBattles.Growth);

        Assert.Equal(7, world.AttributesOf(jin).Constitution);
        Assert.Equal(TestEnergy.Config.CapOf(world.AttributesOf(jin), upLateLastNight: false), world.EnergyCapOf(jin, TestEnergy.Config));
        Assert.True(world.EnergyCapOf(jin, TestEnergy.Config) > before);
    }
}
