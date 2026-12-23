using Tinderhearth.Rules.Economy;

namespace Tinderhearth.Rules.Combat;

/// <summary>板上的一条委托：照哪一份模板、哪天上板、带哪个特性。其余几格照模板的标识去模板里读，不另存。</summary>
/// <param name="TemplateId">委托模板的标识。</param>
/// <param name="PostedOn">上板那一天。还剩几天从它与今天算出来。</param>
/// <param name="TraitId">上板那天定下的特性，之后不变。</param>
public sealed record PostedCommission(string TemplateId, GameDate PostedOn, string TraitId)
{
    /// <summary>到 <paramref name="today"/> 为止还剩几天，今天算一天；到期了是 0 或更少。</summary>
    public int DaysLeftOn(GameDate today) => CommissionBoard.ValidDays - today.DaysSince(PostedOn);
}

/// <summary>锈月酒馆那块委托板：板上那几条，每日结算里先作废到期的，再补满。</summary>
/// <remarks>
/// 进存档的是掷出来的这几条，不是种子：只存种子的话，更新内容之后读旧档会补出一块不一样的板（设计仓 design/任务系统.md 的
/// 「委托板」一节）。补满按世界种子与那一天掷，所以同一个世界、同一天、同一块板补出来的一模一样。
///
/// 板上能出哪几档难度跟着名册里学生的平均等级（工作区根 desc/战斗规则.md 的「接委托」），表在委托那一份配置里
/// （<see cref="CommissionConfig.BoardTiers"/>）；能不能接照旧看冒险评级，这里不管。
/// </remarks>
public sealed class CommissionBoard
{
    /// <summary>一条委托从上板那天起几天内有效，按日期算，不按钟点（工作区根 desc/战斗规则.md 的「接委托」）。</summary>
    public const int ValidDays = 3;

    private readonly List<PostedCommission> _posted;

    /// <summary>一块空板。</summary>
    public CommissionBoard() => _posted = [];

    private CommissionBoard(List<PostedCommission> posted) => _posted = posted;

    /// <summary>板上那几条，按上板的先后。</summary>
    public IReadOnlyList<PostedCommission> Posted => _posted;

    /// <summary>读回一块板：存档里记的那几条，照原来的先后。</summary>
    public static CommissionBoard Restore(IEnumerable<PostedCommission> posted)
    {
        ArgumentNullException.ThrowIfNull(posted);
        var list = posted.ToList();
        return list.Any(p => p is null)
            ? throw new ArgumentException("读回的委托板里有空的一条", nameof(posted))
            : new CommissionBoard(list);
    }

    /// <summary>作废到期还没人接的那几条，交回作废了哪几条。</summary>
    /// <param name="today">今天：每日结算里日期推进之后的那一天。</param>
    public IReadOnlyList<PostedCommission> Expire(GameDate today)
    {
        var expired = _posted.Where(p => p.DaysLeftOn(today) <= 0).ToList();
        _posted.RemoveAll(p => p.DaysLeftOn(today) <= 0);
        return expired;
    }

    /// <summary>补满到配置里那个条数，交回补上了哪几条。板上一条无门槛的都没有时，补上的第一条从无门槛的模板里挑。</summary>
    /// <remarks>
    /// 平常缺无门槛的那一天板上一定空着格子：前一天那条无门槛的要么被接走出发、要么到期作废。配置里的条数改小了那样的少见情形，
    /// 板上已经满了也照样补上那一条：它是手里没钱、评级又低时一定接得了的那一条（工作区根 desc/战斗规则.md 的「冒险评级与押金」）。
    /// 别的那几条只从难度不高过学生平均等级那一档的模板里挑（<see cref="CommissionConfig.MaxDifficultyOnBoard"/>）；
    /// 无门槛的是最低那一档，总在里面，所以总挑得出来。
    /// 挑模板与特性都按标识与配置里的先后排好再掷，同一个种子掷出来的不随读进来的先后变。
    /// </remarks>
    /// <param name="content">委托模板与配置。</param>
    /// <param name="worldSeed">世界种子。</param>
    /// <param name="today">今天：新上板的这几条记今天上板。</param>
    /// <param name="averageStudentLevel">名册里学生的平均等级（<see cref="Progression.PartyGrowth.AverageLevelOf"/>），至少 1。</param>
    public IReadOnlyList<PostedCommission> Refill(CommissionContent content, int worldSeed, GameDate today, double averageStudentLevel)
    {
        ArgumentNullException.ThrowIfNull(content);

        var cap = content.Config.RankOf(content.Config.MaxDifficultyOnBoard(averageStudentLevel));
        var random = new Random(DaySeed(worldSeed, today));
        var all = content.Templates.Values
            .Where(t => content.Config.RankOf(t.DifficultyId) <= cap)
            .OrderBy(t => t.Id, StringComparer.Ordinal)
            .ToList();
        var traits = content.Config.Traits;
        var added = new List<PostedCommission>();

        if (!_posted.Any(p => content.IsNoThreshold(TemplateOf(p, content))))
        {
            Post([.. all.Where(content.IsNoThreshold)]);
        }

        while (_posted.Count < content.Config.BoardSize)
        {
            Post(all);
        }

        return added;

        void Post(IReadOnlyList<CommissionTemplate> pool)
        {
            var template = pool[random.Next(pool.Count)];
            var posted = new PostedCommission(template.Id, today, traits[random.Next(traits.Count)].Id);
            _posted.Add(posted);
            added.Add(posted);
        }
    }

    /// <summary>出发那一刻把这一条从板上拿走，它变成手上那一条。板上没有这一条就抛：接下的只能是板上的。</summary>
    /// <remarks>板上可以有两条一模一样的（同一份模板、同一天上板、同一个特性），拿走的是先上板的那一条，两条本来分不出来。</remarks>
    public void Take(PostedCommission posted)
    {
        ArgumentNullException.ThrowIfNull(posted);
        if (!_posted.Remove(posted))
        {
            throw new InvalidOperationException($"委托板上没有「{posted.TemplateId}」那一条（{posted.PostedOn} 上板），拿不走");
        }
    }

    /// <summary>整份复制。板上每一条都不会变，复制那一串就够了。</summary>
    public CommissionBoard Clone() => new([.. _posted]);

    /// <summary>板上这一条照的那一份模板。存档读回来时核过它在册。</summary>
    public static CommissionTemplate TemplateOf(PostedCommission posted, CommissionContent content)
    {
        ArgumentNullException.ThrowIfNull(posted);
        ArgumentNullException.ThrowIfNull(content);
        return content.Templates.TryGetValue(posted.TemplateId, out var template)
            ? template
            : throw new InvalidOperationException($"委托板上那一条的模板「{posted.TemplateId}」不在册");
    }

    /// <summary>世界种子与那一天合成这一天补满用的种子。</summary>
    /// <remarks>
    /// 不用 <see cref="HashCode"/>：它每次启动换一个随机的底，同一个世界两次启动会补出两块不一样的板。先把两个数打散
    /// 再交给 <see cref="Random"/>，挨着的两天不会拿到挨着的种子。
    /// </remarks>
    private static int DaySeed(int worldSeed, GameDate day)
    {
        var mixed = unchecked(((ulong)(uint)worldSeed << 32) | (uint)day.DayNumber);
        mixed = unchecked((mixed ^ (mixed >> 30)) * 0xBF58476D1CE4E5B9UL);
        mixed = unchecked((mixed ^ (mixed >> 27)) * 0x94D049BB133111EBUL);
        return unchecked((int)(mixed ^ (mixed >> 31)));
    }
}

/// <summary>冒险评级：整支队伍一个，只存点数，档位照配置从点数推出来、不另存。</summary>
/// <remarks>
/// 点数最低是 0，最低那一档的线就是 0，所以在最低那一档失败不再往下扣（设计仓 design/任务系统.md 的「冒险评级」一节）。
/// 完成涨、失败掉在一趟出征结算时（<see cref="ExpeditionSettlement"/>），涨掉几点照那一条的难度查表。
/// </remarks>
public readonly record struct AdventureRating
{
    public AdventureRating(int points)
    {
        Points = points >= 0
            ? points
            : throw new ArgumentOutOfRangeException(nameof(points), $"冒险评级的点数不得为负，实际 {points}");
    }

    /// <summary>开局的那一份：0 点，在最低那一档。</summary>
    public static AdventureRating Start => new(0);

    /// <summary>攒下的点数。</summary>
    public int Points { get; }

    /// <summary>加几点之后的那一份：完成一条委托时加。</summary>
    public AdventureRating Plus(int points)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(points);
        return new(checked(Points + points));
    }

    /// <summary>扣几点之后的那一份，最低扣到 0：失败一条委托时扣，撤出关卡也算。</summary>
    public AdventureRating Minus(int points)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(points);
        return new(Math.Max(0, Points - points));
    }

    /// <summary>照配置现在在哪一档：线不高于点数的那几档里最高的那一档。</summary>
    public AdventureRank RankIn(CommissionConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        var points = Points;
        return config.AdventureRanks.Last(r => r.MinPoints <= points);
    }
}
