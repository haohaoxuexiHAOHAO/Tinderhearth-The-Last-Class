using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>测试用的委托：一份很小的配置与三份模板，加一个世界种子。只关心别的系统的测试拿它填世界里委托那几格。</summary>
/// <remarks>
/// 两档难度（低、高）、两档冒险评级、两个特性，板上三条。无门槛的模板只有一份，另两份是高那一档。数都是随手挑的，不是数值，
/// 工程里那一份配置改了也不该让任何一条用例失败。
/// </remarks>
internal static class TestCommissions
{
    public const int Seed = 20261130;
    public const string Low = "low";
    public const string High = "high";
    public const string Free = "free";
    public const string HardA = "hard_a";
    public const string HardB = "hard_b";

    public static readonly CommissionConfig Config = new()
    {
        BoardSize = 3,
        Difficulties =
        [
            Difficulty(Low, deposit: 0, hours: 3, energy: 20),
            Difficulty(High, deposit: 40, hours: 6, energy: 40),
        ],
        AdventureRanks =
        [
            new AdventureRank { Id = "e", NameKey = "commission.rank.e.name", MinPoints = 0, MaxDifficultyId = Low },
            new AdventureRank { Id = "d", NameKey = "commission.rank.d.name", MinPoints = 40, MaxDifficultyId = High },
        ],
        Traits =
        [
            new CommissionTrait { Id = "plain", NameKey = "commission.trait.plain.name" },
            new CommissionTrait { Id = "busy", NameKey = "commission.trait.busy.name" },
        ],
    };

    public static readonly CommissionContent Content = CommissionContent.Build(
        new Dictionary<string, CommissionTemplate>
        {
            [Free] = Template(Free, Low),
            [HardA] = Template(HardA, High),
            [HardB] = Template(HardB, High),
        },
        Config);

    /// <summary>出发了的一趟：去无门槛那一条，带一名学生。只关心「今天出过征」的测试拿它记一次出发。</summary>
    public static Expedition Trip() => new(
        new PostedCommission(Free, new GameDate(1, Season.Spring, 1), "plain"),
        [CharacterDefinition.ProtagonistId, "a"],
        ClockTime.Wake,
        ClockTime.At(9, 30));

    /// <summary>一份清理区域的模板：两到四人，指给定那一档难度。</summary>
    public static CommissionTemplate Template(string id, string difficultyId) => new()
    {
        Id = id,
        Type = CommissionType.ClearArea,
        DifficultyId = difficultyId,
        ObjectiveKey = $"commission.{id}.objective",
        MinParty = 2,
        MaxParty = 4,
        RewardCopper = 10,
        BattleAreaId = "area_" + id,
    };

    /// <summary>一档难度：给定押金与清理区域那一类的时间与精力，完成涨 10 点、失败掉 5 点。</summary>
    public static CommissionDifficulty Difficulty(string id, int deposit, int hours, int energy) => new()
    {
        Id = id,
        NameKey = $"commission.difficulty.{id}.name",
        DepositCopper = deposit,
        RatingGain = 10,
        RatingLoss = 5,
        Costs = [new ExpeditionCost { Type = CommissionType.ClearArea, Hours = hours, Energy = energy }],
    };
}
