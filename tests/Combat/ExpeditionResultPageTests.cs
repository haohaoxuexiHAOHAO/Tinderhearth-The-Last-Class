using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Progression;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 结算那一屏写什么：成了哪一种、去的是哪一条、用掉的时间、每人扣的精力、拿到多少报酬、每人拿的经验与升到几级、
/// 押金退没退、冒险评级怎么变，没成的再写丢了什么。
/// </summary>
/// <remarks>
/// 用一份假文本表，每一句写成看得出填了什么的样子；工程里那一份另有一条核每一句都在、占位个数对得上。冒险评级照测试那一份委托：
/// 攒到 40 点是 d 档，下面是 e 档。
/// </remarks>
public class ExpeditionResultPageTests
{
    private static readonly GameDate Day = new(1, Season.Spring, 3);
    private static readonly CharacterDefinition Jin = TestCharacters.Definition(CharacterDefinition.ProtagonistId, constitution: 5);
    private static readonly CharacterDefinition Student = TestCharacters.Definition("a", constitution: 5);

    private static readonly IReadOnlyDictionary<string, CharacterDefinition> Characters =
        new[] { Jin, Student }.ToDictionary(c => c.Id, StringComparer.Ordinal);

    private static readonly TextCatalog Fake = new(
        TestCommissions.Content.TextKeys.Concat([Jin.DisplayNameKey, Student.DisplayNameKey])
            .Concat([BattleScreenText.CompletedKey, BattleScreenText.RetreatedKey, BattleScreenText.FailedKey])
            .ToDictionary(key => key, key => key)
            .Concat(new Dictionary<string, string>
            {
                [MoneyText.GoldKey] = "{0}g",
                [MoneyText.SilverKey] = "{0}s",
                [MoneyText.CopperKey] = "{0}c",
                [MoneyText.BetweenKey] = "+",
                [ExpeditionResultPage.RewardKey] = "reward {0}",
                [ExpeditionResultPage.NoRewardKey] = "no reward",
                [ExpeditionResultPage.DepositRefundedKey] = "back {0}",
                [ExpeditionResultPage.DepositNotRefundedKey] = "lost {0}",
                [ExpeditionResultPage.NoDepositKey] = "no deposit",
                [ExpeditionResultPage.CommissionKey] = "{0}/{1}",
                [ExpeditionResultPage.TimeKey] = "{0}h back {1}",
                [ExpeditionResultPage.EnergyKey] = "{0} -{1}",
                [ExpeditionResultPage.ExperienceKey] = "{0} +{1}",
                [ExpeditionResultPage.LevelUpKey] = "to {0}",
                [ExpeditionResultPage.RatingUpKey] = "up {0} now {1}",
                [ExpeditionResultPage.RatingDownKey] = "down {0} now {1}",
                [ExpeditionResultPage.RankUpKey] = "up {0} to {1}",
                [ExpeditionResultPage.RankDownKey] = "down {0} to {1}",
                [ExpeditionResultPage.RatingSameKey] = "same {0}",
                [ExpeditionResultPage.VoidedKey] = "voided",
                [ExpeditionResultPage.DepositKeptKey] = "kept",
                [ExpeditionResultPage.LossJoinKey] = "|",
            })
            .ToDictionary(pair => pair.Key, pair => pair.Value));

    /// <summary>主角带 a 去无门槛那一条，3 小时，每人扣 20 点，9:30 回来；主角拿了 30 点经验，a 拿了 45 点、从 1 级升到 2 级。</summary>
    private static ExpeditionLedger Ledger(BattleOutcome outcome, int before = 0, int after = 0, int deposit = 0, int reward = 0) => new(
        new PostedCommission(TestCommissions.Free, Day, "plain"),
        outcome,
        Hours: 3,
        BackAt: ClockTime.At(9, 30),
        Energy: [new SpentEnergy(CharacterDefinition.ProtagonistId, 20), new SpentEnergy("a", 20)],
        RatingBefore: new AdventureRating(before),
        RatingAfter: new AdventureRating(after),
        DepositCopper: deposit,
        RewardCopper: reward,
        Experience: [new GainedExperience(CharacterDefinition.ProtagonistId, 30, 1, 1), new GainedExperience("a", 45, 1, 2)],
        HomeExperience: [],
        Loot: []);

    [Theory]
    [InlineData(BattleOutcome.Completed, BattleScreenText.CompletedKey)]
    [InlineData(BattleOutcome.Retreated, BattleScreenText.RetreatedKey)]
    [InlineData(BattleOutcome.Defeat, BattleScreenText.FailedKey)]
    public void 页顶写成了哪一种与去的是哪一条(BattleOutcome outcome, string titleKey)
    {
        var ledger = Ledger(outcome);

        Assert.Equal(titleKey, ExpeditionResultPage.TitleLine(ledger, Fake));
        Assert.Equal(
            "commission.difficulty.low.name/commission.free.objective", ExpeditionResultPage.CommissionLine(ledger, TestCommissions.Content, Fake));
    }

    [Fact]
    public void 时间那一行写用掉几小时与几点回来()
    {
        Assert.Equal("3h back 9:30", ExpeditionResultPage.TimeLine(Ledger(BattleOutcome.Completed), Fake));
    }

    [Fact]
    public void 精力那一行一人一块_写名字与扣了几点()
    {
        var ledger = Ledger(BattleOutcome.Completed);

        Assert.Equal(
            [$"{Jin.DisplayNameKey} -20", $"{Student.DisplayNameKey} -20"],
            ledger.Energy.Select(e => ExpeditionResultPage.EnergyLine(e, Characters, Fake)));
        Assert.Throws<InvalidOperationException>(
            () => ExpeditionResultPage.EnergyLine(new SpentEnergy("nobody", 20), Characters, Fake));
    }

    /// <summary>经验那一行一人一块写名字与拿了几点，一点没拿也照写；升了级的下面那一句写升到几级，没升的那一句不出。</summary>
    [Fact]
    public void 经验那一行一人一块_写名字与拿了几点_升了级的写升到几级()
    {
        var ledger = Ledger(BattleOutcome.Completed);

        Assert.Equal(
            [$"{Jin.DisplayNameKey} +30", $"{Student.DisplayNameKey} +45"],
            ledger.Experience.Select(g => ExpeditionResultPage.ExperienceLine(g, Characters, Fake)));
        Assert.Equal([null, "to 2"], ledger.Experience.Select(g => ExpeditionResultPage.LevelUpLine(g, Fake)));
        Assert.Equal($"{Jin.DisplayNameKey} +0", ExpeditionResultPage.ExperienceLine(new GainedExperience(Jin.Id, 0, 1, 1), Characters, Fake));
        Assert.Throws<InvalidOperationException>(
            () => ExpeditionResultPage.ExperienceLine(new GainedExperience("nobody", 5, 1, 1), Characters, Fake));
    }

    /// <summary>涨了、掉了各分跨没跨线；在最低那一档失败扣不下去，写没变。</summary>
    [Theory]
    [InlineData(0, 10, "up 10 now commission.rank.e.name")]
    [InlineData(35, 45, "up 10 to commission.rank.d.name")]
    [InlineData(50, 45, "down 5 now commission.rank.d.name")]
    [InlineData(42, 37, "down 5 to commission.rank.e.name")]
    [InlineData(0, 0, "same commission.rank.e.name")]
    public void 冒险评级写涨了还是掉了几点_现在在哪一档(int before, int after, string expected)
    {
        var ledger = Ledger(BattleOutcome.Completed, before, after);

        Assert.Equal(expected, ExpeditionResultPage.RatingLine(ledger, TestCommissions.Config, Fake));
    }

    /// <summary>委托完成写拿到多少报酬，钱写成金币、银币、铜币，报酬是 0 也照写；撤出关卡与失败写没有报酬。</summary>
    [Theory]
    [InlineData(BattleOutcome.Completed, 3500, "reward 35s")]
    [InlineData(BattleOutcome.Completed, 12345, "reward 1g+23s+45c")]
    [InlineData(BattleOutcome.Completed, 0, "reward 0c")]
    [InlineData(BattleOutcome.Retreated, 0, "no reward")]
    [InlineData(BattleOutcome.Defeat, 0, "no reward")]
    public void 钱与物品那一行写这一趟拿到多少报酬(BattleOutcome outcome, int reward, string expected)
    {
        Assert.Equal(expected, ExpeditionResultPage.MoneyLine(Ledger(outcome, reward: reward), Fake));
    }

    /// <summary>付过押金的：完成写退回多少，撤出关卡与失败写多少没退；无门槛那一条没收押金，写不收。</summary>
    [Theory]
    [InlineData(BattleOutcome.Completed, 2000, "back 20s")]
    [InlineData(BattleOutcome.Retreated, 2000, "lost 20s")]
    [InlineData(BattleOutcome.Defeat, 2000, "lost 20s")]
    [InlineData(BattleOutcome.Completed, 0, "no deposit")]
    [InlineData(BattleOutcome.Defeat, 0, "no deposit")]
    public void 押金那一行写退没退_退了多少(BattleOutcome outcome, int deposit, string expected)
    {
        Assert.Equal(expected, ExpeditionResultPage.DepositLine(Ledger(outcome, deposit: deposit), Fake));
    }

    [Fact]
    public void 委托完成没有丢了什么那一行()
    {
        Assert.Null(ExpeditionResultPage.LossLine(Ledger(BattleOutcome.Completed, deposit: 40), Fake));
    }

    /// <summary>付过押金的写押金不退；无门槛那一条没收押金，只写委托作废。</summary>
    [Theory]
    [InlineData(BattleOutcome.Retreated, 40, "voided|kept")]
    [InlineData(BattleOutcome.Defeat, 40, "voided|kept")]
    [InlineData(BattleOutcome.Retreated, 0, "voided")]
    [InlineData(BattleOutcome.Defeat, 0, "voided")]
    public void 没成的写丢了什么(BattleOutcome outcome, int deposit, string expected)
    {
        Assert.Equal(expected, ExpeditionResultPage.LossLine(Ledger(outcome, deposit: deposit), Fake));
    }

    [Fact]
    public void 工程里那一份文本表每一句都在_占位个数对得上()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var table = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
        var jin = new Dictionary<string, CharacterDefinition>(StringComparer.Ordinal) { [Jin.Id] = Jin };

        Assert.Empty(table.MissingKeys(ExpeditionResultPage.TextKeys));
        Assert.Empty(table.MissingKeys(MoneyText.TextKeys));
        Assert.Empty(table.MissingKeys([Jin.DisplayNameKey]));
        string?[] lines =
        [
            ExpeditionResultPage.TitleLine(Ledger(BattleOutcome.Defeat), table),
            ExpeditionResultPage.TimeLine(Ledger(BattleOutcome.Defeat), table),
            ExpeditionResultPage.EnergyLine(new SpentEnergy(Jin.Id, 20), jin, table),
            ExpeditionResultPage.ExperienceLine(new GainedExperience(Jin.Id, 45, 1, 2), jin, table),
            ExpeditionResultPage.LevelUpLine(new GainedExperience(Jin.Id, 45, 1, 2), table),
            ExpeditionResultPage.MoneyLine(Ledger(BattleOutcome.Completed, deposit: 20, reward: 3500), table),
            ExpeditionResultPage.MoneyLine(Ledger(BattleOutcome.Defeat, deposit: 20), table),
            ExpeditionResultPage.DepositLine(Ledger(BattleOutcome.Completed, deposit: 20, reward: 3500), table),
            ExpeditionResultPage.DepositLine(Ledger(BattleOutcome.Defeat, deposit: 20), table),
            ExpeditionResultPage.DepositLine(Ledger(BattleOutcome.Completed, reward: 3500), table),
            ExpeditionResultPage.RatingLine(Ledger(BattleOutcome.Completed, 0, 10), TestCommissions.Config, table),
            ExpeditionResultPage.RatingLine(Ledger(BattleOutcome.Completed, 35, 45), TestCommissions.Config, table),
            ExpeditionResultPage.RatingLine(Ledger(BattleOutcome.Defeat, 50, 45), TestCommissions.Config, table),
            ExpeditionResultPage.RatingLine(Ledger(BattleOutcome.Defeat, 42, 37), TestCommissions.Config, table),
            ExpeditionResultPage.RatingLine(Ledger(BattleOutcome.Defeat, 0, 0), TestCommissions.Config, table),
            ExpeditionResultPage.LossLine(Ledger(BattleOutcome.Defeat, deposit: 40), table),
        ];
        Assert.All(lines, line => Assert.NotNull(line));
        Assert.All(lines, line => Assert.DoesNotContain("{", line!));
    }
}
