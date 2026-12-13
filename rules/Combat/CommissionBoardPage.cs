using System.Globalization;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.Rules.Combat;

/// <summary>委托板那一页上的一条：每一格写什么、接不接得下。</summary>
/// <param name="Posted">板上那一条：点它接下时交出去的就是它。</param>
/// <param name="Difficulty">难度那一档的名字。</param>
/// <param name="Tag">无门槛那一条写「无门槛」，别的为 <c>null</c>。</param>
/// <param name="Objective">目标那一句。</param>
/// <param name="Details">几小时、每人几点精力、押金、支持几人、特性、还剩几天，一样一格，照这个先后。</param>
/// <param name="Refusals">接不下的原因；空的就是接得了。</param>
/// <param name="RefusalLine">接不下时写在这一条里的那一句；接得了为 <c>null</c>。</param>
public sealed record CommissionBoardRow(
    PostedCommission Posted,
    string Difficulty,
    string? Tag,
    string Objective,
    IReadOnlyList<string> Details,
    IReadOnlyList<AcceptRefusal> Refusals,
    string? RefusalLine)
{
    /// <summary>接得了没有。</summary>
    public bool Acceptable => Refusals.Count == 0;
}

/// <summary>委托板那一页写什么：页顶那一行，与板上每一条那几格。</summary>
/// <remarks>
/// 这一页答「现在有哪些活能接，我还接得下吗」（设计仓 design/界面系统.md 的「派工、委托板、订货与建造下单」一节）：每一条先写
/// 难度与目标，再写代价与支持几人，最后写特性与还剩几天；接不下的原因写在那一条里，不藏进悬停提示。接不接得下判在
/// <see cref="CommissionAcceptance"/>；押金付不起时写还差多少。押金与差多少照 <see cref="MoneyText"/> 写成金币、银币、铜币。
/// 字全在文本表里，这里只挑哪一句、填哪几个数。
///
/// 这一页没有自己的状态：每次打开照世界的当前值现读一遍。
/// </remarks>
public static class CommissionBoardPage
{
    /// <summary>页顶左边那一行，填现在那一档冒险评级的名字。</summary>
    public const string RatingKey = "ui.board.rating";

    /// <summary>页顶右边那一行，填现在几点。</summary>
    public const string NowKey = "ui.board.now";

    /// <summary>无门槛那一条在难度下面写的那个词。</summary>
    public const string NoThresholdKey = "ui.board.no_threshold";

    /// <summary>用掉几小时，填小时数。</summary>
    public const string HoursKey = "ui.board.hours";

    /// <summary>去了的每个人扣几点精力，填点数。</summary>
    public const string EnergyKey = "ui.board.energy";

    /// <summary>押金多少，填写成金币、银币、铜币的那一串；无门槛那一条是「0 铜币」。</summary>
    public const string DepositKey = "ui.board.deposit";

    /// <summary>支持几人，依次填最少与最多，主角算在内。</summary>
    public const string PartyKey = "ui.board.party";

    /// <summary>最少与最多一样时的支持几人，填那个人数。</summary>
    public const string PartyExactKey = "ui.board.party_exact";

    /// <summary>特性，填特性的名字。</summary>
    public const string TraitKey = "ui.board.trait";

    /// <summary>还剩几天，填天数，今天算一天。</summary>
    public const string DaysLeftKey = "ui.board.days_left";

    /// <summary>接不下的那一条里那一句，填几个原因连起来的那一串。</summary>
    public const string RefusedKey = "ui.board.refused";

    /// <summary>几个原因之间用什么连。</summary>
    public const string RefusalJoinKey = "ui.board.refusal_join";

    /// <summary>酒馆关门了，填几点关门。</summary>
    public const string TavernClosedKey = "ui.board.refusal.tavern_closed";

    /// <summary>今天出过征了。</summary>
    public const string DepartedTodayKey = "ui.board.refusal.departed_today";

    /// <summary>冒险评级不够，填要到的那一档的名字。</summary>
    public const string RatingTooLowKey = "ui.board.refusal.rating_too_low";

    /// <summary>押金付不起，填还差多少，写成金币、银币、铜币的那一串。</summary>
    public const string DepositShortKey = "ui.board.refusal.deposit_short";

    /// <summary>回不到最晚回来那一刻以前，依次填几点才回得来与最晚几点。</summary>
    public const string BackTooLateKey = "ui.board.refusal.back_too_late";

    /// <summary>板上一条都没有时写的那一行。</summary>
    public const string EmptyKey = "ui.board.empty";

    /// <summary>这一页要在文本表里有的那几条。启动时核一次，测试也核一次。</summary>
    public static IReadOnlyList<string> TextKeys =>
    [
        RatingKey, NowKey, NoThresholdKey, HoursKey, EnergyKey, DepositKey, PartyKey, PartyExactKey, TraitKey, DaysLeftKey,
        RefusedKey, RefusalJoinKey, TavernClosedKey, DepartedTodayKey, RatingTooLowKey, DepositShortKey, BackTooLateKey, EmptyKey,
    ];

    /// <summary>页顶左边那一行：现在的冒险评级在哪一档。</summary>
    public static string RatingLine(WorldState world, CommissionContent content, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(content);
        return Format(text, RatingKey, text[world.Rating.RankIn(content.Config).NameKey]);
    }

    /// <summary>页顶右边那一行：现在几点。回不回得来照它算，所以写在页上；写到分钟，照钟面写（<see cref="ClockDisplay.Exact"/>）。</summary>
    public static string NowLine(WorldState world, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(world);
        return Format(text, NowKey, ClockDisplay.Exact(world.Time));
    }

    /// <summary>板上一条都没有时写的那一行。</summary>
    public static string EmptyLine(TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text[EmptyKey];
    }

    /// <summary>板上每一条写什么，照板上的先后。</summary>
    public static IReadOnlyList<CommissionBoardRow> Rows(WorldState world, CommissionContent content, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(text);
        return [.. world.Commissions.Posted.Select(posted => RowOf(posted, world, content, text))];
    }

    /// <summary>接不下的一个原因写成哪一句。</summary>
    public static string RefusalText(AcceptRefusal refusal, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(refusal);
        ArgumentNullException.ThrowIfNull(text);
        return refusal switch
        {
            AcceptRefusal.TavernClosed closed => Format(text, TavernClosedKey, ClockDisplay.Exact(closed.ClosesAt)),
            AcceptRefusal.DepartedToday => text[DepartedTodayKey],
            AcceptRefusal.RatingTooLow low => Format(text, RatingTooLowKey, text[low.Needed.NameKey]),
            AcceptRefusal.DepositShort shortOf => Format(text, DepositShortKey, MoneyText.Of(shortOf.ShortCopper, text)),
            AcceptRefusal.BackTooLate late => Format(
                text, BackTooLateKey, ClockDisplay.Exact(late.BackAt), ClockDisplay.Exact(late.Latest)),
            _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, "接不下多了一种原因，这里没有给它一句"),
        };
    }

    private static CommissionBoardRow RowOf(PostedCommission posted, WorldState world, CommissionContent content, TextCatalog text)
    {
        var template = CommissionBoard.TemplateOf(posted, content);
        var cost = content.CostOf(template);
        var refusals = CommissionAcceptance.RefusalsFor(posted, world, content);
        var party = template.MinParty == template.MaxParty
            ? Format(text, PartyExactKey, template.MinParty)
            : Format(text, PartyKey, template.MinParty, template.MaxParty);

        return new CommissionBoardRow(
            Posted: posted,
            Difficulty: text[content.DifficultyOf(template).NameKey],
            Tag: content.IsNoThreshold(template) ? text[NoThresholdKey] : null,
            Objective: text[template.ObjectiveKey],
            Details:
            [
                Format(text, HoursKey, cost.Hours),
                Format(text, EnergyKey, cost.Energy),
                Format(text, DepositKey, MoneyText.Of(content.DepositOf(template), text)),
                party,
                Format(text, TraitKey, text[TraitOf(content.Config, posted).NameKey]),
                Format(text, DaysLeftKey, posted.DaysLeftOn(world.Date)),
            ],
            Refusals: refusals,
            RefusalLine: refusals.Count == 0
                ? null
                : Format(text, RefusedKey, string.Join(text[RefusalJoinKey], refusals.Select(r => RefusalText(r, text)))));
    }

    /// <summary>板上这一条的特性。存档读回来时核过它在册。</summary>
    private static CommissionTrait TraitOf(CommissionConfig config, PostedCommission posted) =>
        config.Traits.FirstOrDefault(t => t.Id == posted.TraitId)
            ?? throw new InvalidOperationException($"委托板上那一条的特性「{posted.TraitId}」不在册");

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
