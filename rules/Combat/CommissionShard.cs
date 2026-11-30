using System.Text.Json.Nodes;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Save;

namespace Tinderhearth.Rules.Combat;

/// <summary>任务系统那个分片：板上那几条与冒险评级的点数，怎么写进存档、怎么读回来。</summary>
/// <remarks>
/// 进正式存档：跨过一次睡眠还成立（设计仓 design/存档系统.md 的「进哪一侧：判据一句话」一节）。手上那一条与一趟出征的账
/// 不在这里：正式存档只在睡觉时写，那一刻手上永远是空的（设计仓 design/任务系统.md 的「各样东西存在哪」一节）。
/// 板上那几条按项排、每一项一串，与地块那个分片同一个形状：以后给一条加一项，旧存档缺的正是那一串。
/// </remarks>
public static class CommissionShard
{
    /// <summary>这个分片的标识。</summary>
    public const string Id = "commissions";

    /// <summary>持有它的系统。</summary>
    public const string Owner = "任务系统";

    private const string TemplateIdKey = "templateId";
    private const string PostedYearKey = "postedYear";
    private const string PostedSeasonKey = "postedSeason";
    private const string PostedDayKey = "postedDay";
    private const string TraitIdKey = "traitId";
    private const string AdventurePointsKey = "adventurePoints";

    /// <summary>板上每一条的每一项各一串。它与 <see cref="PostedCommission"/> 的字段一一对应（上板那天拆成年、季、日三串），有测试盯着。</summary>
    public static readonly IReadOnlyList<string> PostedKeys =
        [TemplateIdKey, PostedYearKey, PostedSeasonKey, PostedDayKey, TraitIdKey];

    /// <summary>冒险评级那一格：只有点数，档位从点数推出来。</summary>
    public static readonly IReadOnlyList<string> RatingKeys = [AdventurePointsKey];

    /// <summary>板上那几条与冒险评级写成一块。</summary>
    public static JsonObject Write(CommissionBoard board, AdventureRating rating)
    {
        ArgumentNullException.ThrowIfNull(board);

        var posted = board.Posted;
        return new JsonObject
        {
            [TemplateIdKey] = new JsonArray([.. posted.Select(p => JsonValue.Create(p.TemplateId))]),
            [PostedYearKey] = new JsonArray([.. posted.Select(p => (JsonNode)JsonValue.Create(p.PostedOn.Year))]),
            [PostedSeasonKey] = new JsonArray([.. posted.Select(p => JsonValue.Create(p.PostedOn.Season.ToString()))]),
            [PostedDayKey] = new JsonArray([.. posted.Select(p => (JsonNode)JsonValue.Create(p.PostedOn.Day))]),
            [TraitIdKey] = new JsonArray([.. posted.Select(p => JsonValue.Create(p.TraitId))]),
            [AdventurePointsKey] = rating.Points,
        };
    }

    /// <summary>读回板上那几条与冒险评级。哪一条读不出来、模板或特性不在册，全部问题一次列出来，点名板上第几条。</summary>
    /// <param name="shard">这个分片那一块。</param>
    /// <param name="content">委托模板与配置：板上每一条的模板与特性都要在册。</param>
    public static (CommissionBoard Board, AdventureRating Rating) Read(JsonObject shard, CommissionContent content)
    {
        ArgumentNullException.ThrowIfNull(shard);
        ArgumentNullException.ThrowIfNull(content);

        const string where = $"分片「{Id}」";
        var templateIds = ShardFields.Array(ShardFields.Required(shard, TemplateIdKey, where), $"{where}的「{TemplateIdKey}」");
        JsonArray Column(string key) =>
            ShardFields.Array(ShardFields.Required(shard, key, where), templateIds.Count, $"{where}的「{key}」");

        var years = Column(PostedYearKey);
        var seasons = Column(PostedSeasonKey);
        var days = Column(PostedDayKey);
        var traitIds = Column(TraitIdKey);
        var points = ShardFields.Int(ShardFields.Required(shard, AdventurePointsKey, where), $"{where}的「{AdventurePointsKey}」");

        var problems = new List<string>();
        if (points < 0)
        {
            problems.Add($"{where}的「{AdventurePointsKey}」是 {points}，冒险评级的点数不得为负");
        }

        var posted = new List<PostedCommission>();
        for (var i = 0; i < templateIds.Count; i++)
        {
            var at = $"{where}板上第 {i + 1} 条";
            try
            {
                var templateId = ShardFields.StringOrNull(templateIds[i], $"{at}的「{TemplateIdKey}」")
                    ?? throw new InvalidDataException($"{at}没有模板标识");
                var traitId = ShardFields.StringOrNull(traitIds[i], $"{at}的「{TraitIdKey}」")
                    ?? throw new InvalidDataException($"{at}没有特性标识");
                var postedOn = PostedOn(
                    ShardFields.Int(years[i], $"{at}的「{PostedYearKey}」"),
                    ShardFields.EnumName<Season>(seasons[i], $"{at}的「{PostedSeasonKey}」"),
                    ShardFields.Int(days[i], $"{at}的「{PostedDayKey}」"),
                    at);

                if (!content.Templates.ContainsKey(templateId))
                {
                    problems.Add($"{at}的模板「{templateId}」不在册");
                }
                else if (content.Config.Traits.All(t => t.Id != traitId))
                {
                    problems.Add($"{at}的特性「{traitId}」不在 {CommissionConfig.ContentPath} 里");
                }
                else
                {
                    posted.Add(new PostedCommission(templateId, postedOn, traitId));
                }
            }
            catch (InvalidDataException e)
            {
                problems.Add(e.Message);
            }
        }

        return problems.Count == 0
            ? (CommissionBoard.Restore(posted), new AdventureRating(points))
            : throw new InvalidDataException($"{where}有 {problems.Count} 处读不出来：\n  " + string.Join("\n  ", problems));
    }

    private static GameDate PostedOn(int year, Season season, int day, string at)
    {
        try
        {
            return new GameDate(year, season, day);
        }
        catch (ArgumentOutOfRangeException e)
        {
            throw new InvalidDataException($"{at}记的上板那天不是日历上的一天：{e.Message}", e);
        }
    }
}
