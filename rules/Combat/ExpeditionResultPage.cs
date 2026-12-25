using System.Globalization;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.Rules.Combat;

/// <summary>结算那一屏写什么：页顶成了哪一种、去的是哪一条，下面一行一样，左边写是什么、右边写多少。</summary>
/// <remarks>
/// 先后照设计仓 design/界面系统.md 的「出征结束那一屏」一节：成了哪一种，付了什么（时间、每人的精力），
/// 拿到了什么（报酬、每人的经验）、押金退没退与冒险评级，没成的最后写丢了什么。经验一人一块、与精力那一行同样的先后，
/// 这一趟升了级的那一块下面再写升到几级；名册里有学生没出战时，经验下面一行照同一个写法写他们补了多少。
/// 每一种收场都有一屏，没有的也写出来，不留空白。钱照 <see cref="MoneyText"/> 写成金币、银币、铜币。
/// 字全在文本表里，这里只挑哪一句、填哪几个数。
/// </remarks>
public static class ExpeditionResultPage
{
    /// <summary>页顶第二行：依次填难度的名字、目标。</summary>
    public const string CommissionKey = "ui.result.commission";

    /// <summary>时间那一行左边。</summary>
    public const string TimeLabelKey = "ui.result.time_label";

    /// <summary>时间那一行右边：依次填用掉几小时与几点回来。</summary>
    public const string TimeKey = "ui.result.time";

    /// <summary>精力那一行左边。</summary>
    public const string EnergyLabelKey = "ui.result.energy_label";

    /// <summary>精力那一行里一个人那一块：依次填名字与扣了几点。</summary>
    public const string EnergyKey = "ui.result.energy";

    /// <summary>钱与物品那一行左边。</summary>
    public const string MoneyLabelKey = "ui.result.money_label";

    /// <summary>钱与物品那一行右边，委托完成时：填报酬，写成金币、银币、铜币的那一串。</summary>
    public const string RewardKey = "ui.result.reward";

    /// <summary>钱与物品那一行右边，撤出关卡与失败时：没有报酬。</summary>
    public const string NoRewardKey = "ui.result.no_reward";

    /// <summary>经验那一行左边。</summary>
    public const string ExperienceLabelKey = "ui.result.experience_label";

    /// <summary>经验那一行里一个人那一块：依次填名字与拿了几点。</summary>
    public const string ExperienceKey = "ui.result.experience";

    /// <summary>经验那一行里升了级的那一块下面那一句：填升到几级。</summary>
    public const string LevelUpKey = "ui.result.level_up";

    /// <summary>没出战的学生补了多少那一行左边；右边一人一块，写法同经验那一行。</summary>
    public const string StayedHomeLabelKey = "ui.result.stayed_home_label";

    /// <summary>押金那一行左边。</summary>
    public const string DepositLabelKey = "ui.result.deposit_label";

    /// <summary>押金那一行右边，退回了：填退回多少，写成金币、银币、铜币的那一串。</summary>
    public const string DepositRefundedKey = "ui.result.deposit_refunded";

    /// <summary>押金那一行右边，没退：填付了多少，写成金币、银币、铜币的那一串。</summary>
    public const string DepositNotRefundedKey = "ui.result.deposit_not_refunded";

    /// <summary>押金那一行右边，这一条不收押金。</summary>
    public const string NoDepositKey = "ui.result.no_deposit";

    /// <summary>冒险评级那一行左边。</summary>
    public const string RatingLabelKey = "ui.result.rating_label";

    /// <summary>涨了、没跨线：依次填涨了几点与现在那一档。</summary>
    public const string RatingUpKey = "ui.result.rating_up";

    /// <summary>掉了、没跨线：依次填掉了几点与现在那一档。</summary>
    public const string RatingDownKey = "ui.result.rating_down";

    /// <summary>涨了、跨过一档的线：依次填涨了几点与升到的那一档。</summary>
    public const string RankUpKey = "ui.result.rank_up";

    /// <summary>掉了、掉到一档的线以下：依次填掉了几点与降到的那一档。</summary>
    public const string RankDownKey = "ui.result.rank_down";

    /// <summary>一点没变（在最低那一档失败）：填现在那一档。</summary>
    public const string RatingSameKey = "ui.result.rating_same";

    /// <summary>丢了什么那一行左边。</summary>
    public const string LossLabelKey = "ui.result.loss_label";

    /// <summary>丢了的一样：委托作废。</summary>
    public const string VoidedKey = "ui.result.voided";

    /// <summary>丢了的一样：押金不退。</summary>
    public const string DepositKeptKey = "ui.result.deposit_kept";

    /// <summary>丢了的几样之间用什么连。</summary>
    public const string LossJoinKey = "ui.result.loss_join";

    /// <summary>最下面那个按钮：关掉这一屏，过回家的加载页。</summary>
    public const string HomeKey = "ui.result.home";

    /// <summary>钱与物品下面一人一块：依次填谁、他这一趟拿到的那几样。</summary>
    public const string LootKey = "ui.result.loot";

    /// <summary>这一趟什么都没拿到的那一块，填谁。</summary>
    public const string NoLootKey = "ui.result.no_loot";

    /// <summary>学生那一块下面：交到家旁边货物箱的那几样，只在委托完成、交了东西时有。</summary>
    public const string DeliveredKey = "ui.result.delivered";

    /// <summary>这一屏要在文本表里有的那几条。页顶那一行借收场那一句（<see cref="BattleScreenText"/>），在那边核。</summary>
    public static IReadOnlyList<string> TextKeys =>
    [
        CommissionKey, TimeLabelKey, TimeKey, EnergyLabelKey, EnergyKey, MoneyLabelKey, RewardKey, NoRewardKey, ExperienceLabelKey,
        ExperienceKey, LevelUpKey, StayedHomeLabelKey, DepositLabelKey, DepositRefundedKey, DepositNotRefundedKey, NoDepositKey, RatingLabelKey,
        RatingUpKey, RatingDownKey, RankUpKey, RankDownKey, RatingSameKey, LossLabelKey, VoidedKey, DepositKeptKey, LossJoinKey, HomeKey,
        LootKey, NoLootKey, DeliveredKey, LootText.StackKey, LootText.JoinKey, .. ItemNames.TextKeys,
    ];

    /// <summary>页顶第一行：成了哪一种，与战斗区域里收场那一句同一句。</summary>
    public static string TitleLine(ExpeditionLedger ledger, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(text);
        return text[BattleScreenText.TitleKeyOf(ledger.Outcome, hasObjective: true)];
    }

    /// <summary>页顶第二行：去的是哪一条。</summary>
    public static string CommissionLine(ExpeditionLedger ledger, CommissionContent content, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(content);
        var template = CommissionBoard.TemplateOf(ledger.Commission, content);
        return Format(text, CommissionKey, text[content.DifficultyOf(template).NameKey], text[template.ObjectiveKey]);
    }

    /// <summary>时间那一行右边：用掉几小时、几点回来。几点回来写到分钟，照钟面写（<see cref="ClockDisplay.Exact"/>）。</summary>
    public static string TimeLine(ExpeditionLedger ledger, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        return Format(text, TimeKey, ledger.Hours, ClockDisplay.Exact(ledger.BackAt));
    }

    /// <summary>精力那一行里一个人那一块：名字、扣了几点。</summary>
    public static string EnergyLine(SpentEnergy spent, IReadOnlyDictionary<string, CharacterDefinition> characters, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(spent);
        ArgumentNullException.ThrowIfNull(characters);
        ArgumentNullException.ThrowIfNull(text);
        var character = characters.TryGetValue(spent.CharacterId, out var found)
            ? found
            : throw new InvalidOperationException($"账上扣了精力的「{spent.CharacterId}」没有角色定义");
        return Format(text, EnergyKey, text[character.DisplayNameKey], spent.Points);
    }

    /// <summary>经验那一行（与没出战那一行）里一个人那一块：名字、拿了几点，一点没拿也照写。</summary>
    public static string ExperienceLine(
        GainedExperience gained, IReadOnlyDictionary<string, CharacterDefinition> characters, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(gained);
        ArgumentNullException.ThrowIfNull(characters);
        ArgumentNullException.ThrowIfNull(text);
        var character = characters.TryGetValue(gained.CharacterId, out var found)
            ? found
            : throw new InvalidOperationException($"账上拿了经验的「{gained.CharacterId}」没有角色定义");
        return Format(text, ExperienceKey, text[character.DisplayNameKey], gained.Points);
    }

    /// <summary>升了级的那一块下面那一句：升到几级。这一趟没升级是 <c>null</c>，那一句不出。</summary>
    public static string? LevelUpLine(GainedExperience gained, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(gained);
        ArgumentNullException.ThrowIfNull(text);
        return gained.LeveledUp ? Format(text, LevelUpKey, gained.LevelAfter) : null;
    }

    /// <summary>钱与物品那一行右边：委托完成写拿到多少报酬，撤出关卡与失败写没有报酬。</summary>
    public static string MoneyLine(ExpeditionLedger ledger, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(text);
        return ledger.CommissionCompleted ? Format(text, RewardKey, MoneyText.Of(ledger.RewardCopper, text)) : text[NoRewardKey];
    }

    /// <summary>
    /// 钱与物品那一行下面：一人一块，照精力那一行的先后，写他这一趟拿到了什么，什么都没拿到的写没拿到东西；
    /// 学生交了东西的那一块下面再写交到货物箱的。一行写不下就折到下一行，每一行不多于 <paramref name="charsPerLine"/> 个字。
    /// </summary>
    /// <param name="ledger">这一趟的账。</param>
    /// <param name="characters">人的名字从这里找。</param>
    /// <param name="text">文本表。</param>
    /// <param name="charsPerLine">一行最多几个字：照一个字一个全角字那么宽算，宁可早折不出界（<see cref="ExpeditionResultLayout.LootCharsPerLine"/>）。</param>
    public static IReadOnlyList<string> LootLines(
        ExpeditionLedger ledger, IReadOnlyDictionary<string, CharacterDefinition> characters, TextCatalog text, int charsPerLine)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(characters);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentOutOfRangeException.ThrowIfLessThan(charsPerLine, 1);
        var lines = new List<string>();
        foreach (var loot in ledger.Loot)
        {
            var name = characters.TryGetValue(loot.CharacterId, out var character)
                ? text[character.DisplayNameKey]
                : throw new InvalidOperationException($"账上拿了东西的「{loot.CharacterId}」没有角色定义");
            lines.AddRange(Wrap(
                loot.Gained.Count > 0 ? Format(text, LootKey, name, LootText.ListOf(loot.Gained, text)) : Format(text, NoLootKey, name),
                charsPerLine));
            if (loot.Delivered.Count > 0)
            {
                lines.AddRange(Wrap(Format(text, DeliveredKey, LootText.ListOf(loot.Delivered, text)), charsPerLine));
            }
        }

        return lines;
    }

    /// <summary>一句折成几行，每一行不多于这么多个字。</summary>
    private static IEnumerable<string> Wrap(string line, int chars)
    {
        for (var at = 0; at < line.Length; at += chars)
        {
            yield return line.Substring(at, Math.Min(chars, line.Length - at));
        }
    }

    /// <summary>押金那一行右边：退回了写退回多少，没退写多少没退；这一条不收押金的写不收。</summary>
    public static string DepositLine(ExpeditionLedger ledger, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(text);
        if (ledger.DepositCopper == 0)
        {
            return text[NoDepositKey];
        }

        var key = ledger.DepositRefunded ? DepositRefundedKey : DepositNotRefundedKey;
        return Format(text, key, MoneyText.Of(ledger.DepositCopper, text));
    }

    /// <summary>冒险评级那一行右边：涨了还是掉了几点、现在在哪一档；跨过一档的线写升到或降到哪一档。</summary>
    public static string RatingLine(ExpeditionLedger ledger, CommissionConfig config, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(text);
        var change = ledger.RatingChange;
        var now = ledger.RatingAfter.RankIn(config);
        var rank = text[now.NameKey];
        if (change == 0)
        {
            return Format(text, RatingSameKey, rank);
        }

        var crossed = now.Id != ledger.RatingBefore.RankIn(config).Id;
        var key = (change > 0, crossed) switch
        {
            (true, true) => RankUpKey,
            (true, false) => RatingUpKey,
            (false, true) => RankDownKey,
            (false, false) => RatingDownKey,
        };
        return Format(text, key, Math.Abs(change), rank);
    }

    /// <summary>丢了什么那一行右边：委托作废，付过押金的再写押金不退。委托完成是 <c>null</c>，那一行不出。</summary>
    public static string? LossLine(ExpeditionLedger ledger, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(text);
        if (ledger.CommissionCompleted)
        {
            return null;
        }

        List<string> lost = [text[VoidedKey]];
        if (ledger.DepositCopper > 0)
        {
            lost.Add(text[DepositKeptKey]);
        }

        return string.Join(text[LossJoinKey], lost);
    }

    /// <summary>按文本表里那一条的写法填值。那一条的占位写错了是内容的错，报出是哪一条。</summary>
    private static string Format(TextCatalog text, string key, params object[] values)
    {
        ArgumentNullException.ThrowIfNull(text);

        var template = text[key];
        try
        {
            return string.Format(CultureInfo.InvariantCulture, template, values);
        }
        catch (FormatException e)
        {
            throw new InvalidDataException(
                $"文本表里「{key}」那一条的占位写错了（「{template}」，要填 {values.Length} 个）：{e.Message}", e);
        }
    }
}
