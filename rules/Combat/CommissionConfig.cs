using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;

namespace Tinderhearth.Rules.Combat;

/// <summary>委托那一份配置（代码仓 <c>data/config/commissions.json</c>）：板上几条、各档难度、冒险评级各档、特性与板上出哪几档跟着学生等级的那张表。</summary>
/// <remarks>
/// 数都是占位，正式的归设计仓 design/数值模型.md。每一格都用 <c>required</c>，缺了载入被拒，理由同
/// <see cref="CombatConfig"/>。几档难度与几档冒险评级都由低到高照写的先后排：先后写成一张表，加一档只是多一项。
/// 一项一项对不对得上（标识重没重、难度是不是每一类都写了、评级的线是不是一档比一档高、最高那一档评级接不接得到最难那一档）
/// 由 <see cref="Problems"/> 一次列全。
/// </remarks>
public sealed record CommissionConfig
{
    public const string ContentPath = "config/commissions.json";

    /// <summary>每天补满到几条。</summary>
    public required int BoardSize
    {
        get;
        init => field = value >= 1
            ? value
            : throw new ArgumentOutOfRangeException(nameof(BoardSize), $"{ContentPath} 的 BoardSize 至少 1，实际 {value}");
    }

    /// <summary>委托难度那几档，由低到高。最低那一档的委托是无门槛的那一类。</summary>
    public required IReadOnlyList<CommissionDifficulty> Difficulties
    {
        get;
        init => field = NonEmpty(value, nameof(Difficulties));
    }

    /// <summary>冒险评级那几档，由低到高。最低那一档的线是 0：开局在那一档，点数也不会掉到它下面。</summary>
    public required IReadOnlyList<AdventureRank> AdventureRanks
    {
        get;
        init => field = NonEmpty(value, nameof(AdventureRanks));
    }

    /// <summary>上板那天给一条委托挑的特性。</summary>
    public required IReadOnlyList<CommissionTrait> Traits
    {
        get;
        init => field = NonEmpty(value, nameof(Traits));
    }

    /// <summary>
    /// 委托板上出到哪一档难度，照名册里学生的平均等级查，由低到高（工作区根 desc/战斗规则.md 的「接委托」）：
    /// 平均等级到了哪一档的线，板上就出到它写的那一档难度为止。第一档的线是 1 级。能不能接照旧看冒险评级。
    /// </summary>
    public required IReadOnlyList<BoardTier> BoardTiers
    {
        get;
        init => field = NonEmpty(value, nameof(BoardTiers));
    }

    /// <summary>最低那一档难度。</summary>
    public CommissionDifficulty LowestDifficulty => Difficulties[0];

    /// <summary>名册里学生平均 <paramref name="averageStudentLevel"/> 级时，委托板上最多出到哪一档难度。</summary>
    /// <remarks>载入时核过第一档的线是 1 级（<see cref="Problems"/>），等级至少 1，所以总找得到一档。</remarks>
    public string MaxDifficultyOnBoard(double averageStudentLevel)
    {
        if (double.IsNaN(averageStudentLevel) || averageStudentLevel < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(averageStudentLevel), averageStudentLevel, "学生的平均等级至少是 1");
        }

        return BoardTiers.Last(tier => tier.MinAverageLevel <= averageStudentLevel).MaxDifficultyId;
    }

    /// <summary>按标识找一档难度；没有为 <c>null</c>。</summary>
    public CommissionDifficulty? DifficultyOf(string id) => Difficulties.FirstOrDefault(d => d.Id == id);

    /// <summary>这档难度排第几，由低到高从 0 数；不在册为 -1。</summary>
    public int RankOf(string difficultyId) =>
        Difficulties.Select((d, i) => d.Id == difficultyId ? i : -1).FirstOrDefault(i => i >= 0, -1);

    /// <summary>这一档冒险评级接不接得到这一档难度：它最多能接到的那一档不比这一档低。</summary>
    public bool Reaches(AdventureRank rank, string difficultyId)
    {
        ArgumentNullException.ThrowIfNull(rank);
        return RankOf(rank.MaxDifficultyId) >= RankOf(difficultyId);
    }

    /// <summary>接这一档难度最低要哪一档冒险评级：接得到它的那几档里最低的那一档。</summary>
    /// <remarks>载入时核过最高那一档评级接得到最难那一档难度（<see cref="Problems"/>），所以在册的难度都找得到。</remarks>
    public AdventureRank RankNeededFor(string difficultyId) =>
        AdventureRanks.FirstOrDefault(r => Reaches(r, difficultyId))
            ?? throw new InvalidOperationException(
                $"{ContentPath} 里没有一档冒险评级接得到难度「{difficultyId}」 —— 配置要经 {nameof(Problems)} 核过");

    /// <summary>这一份里的文字要在文本表里有的那几条。</summary>
    public IReadOnlyList<string> TextKeys =>
    [
        .. Difficulties.Select(d => d.NameKey),
        .. AdventureRanks.Select(r => r.NameKey),
        .. Traits.Select(t => t.NameKey),
    ];

    public static CommissionConfig Parse(string json) => ContentJson.Parse<CommissionConfig>(json, ContentPath);

    /// <summary>从内容目录里读这一份。缺了这一份当场抛。</summary>
    public static CommissionConfig Load(ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.Resolve("config").TryGetValue(ContentPath, out var entry)
            ? Parse(entry.Text)
            : throw new FileNotFoundException($"缺少 {ContentPath}");
    }

    /// <summary>几项之间对不上的地方，一行一处。</summary>
    public IEnumerable<string> Problems()
    {
        foreach (var line in DuplicateIds("难度", Difficulties.Select(d => d.Id))
            .Concat(DuplicateIds("冒险评级", AdventureRanks.Select(r => r.Id)))
            .Concat(DuplicateIds("特性", Traits.Select(t => t.Id))))
        {
            yield return line;
        }

        foreach (var difficulty in Difficulties)
        {
            foreach (var type in Enum.GetValues<CommissionType>())
            {
                var count = difficulty.Costs.Count(c => c.Type == type);
                if (count != 1)
                {
                    yield return $"{ContentPath} 的难度「{difficulty.Id}」给「{type}」那一类写了 {count} 份时间与精力，要正好 1 份";
                }
            }
        }

        // 委托越难，给的委托经验越多（工作区根 desc/各类公式计算.md 的「经验」）。
        for (var i = 1; i < Difficulties.Count; i++)
        {
            if (Difficulties[i].Experience <= Difficulties[i - 1].Experience)
            {
                yield return $"{ContentPath} 的难度「{Difficulties[i].Id}」给 {Difficulties[i].Experience} 点委托经验，"
                    + $"不比下一档「{Difficulties[i - 1].Id}」的 {Difficulties[i - 1].Experience} 多：委托越难给得越多";
            }
        }

        foreach (var line in BoardTierProblems())
        {
            yield return line;
        }

        if (AdventureRanks[0].MinPoints != 0)
        {
            yield return $"{ContentPath} 的冒险评级最低那一档「{AdventureRanks[0].Id}」的线是 {AdventureRanks[0].MinPoints}，要是 0";
        }

        for (var i = 0; i < AdventureRanks.Count; i++)
        {
            var rank = AdventureRanks[i];
            if (i > 0 && rank.MinPoints <= AdventureRanks[i - 1].MinPoints)
            {
                yield return $"{ContentPath} 的冒险评级「{rank.Id}」的线 {rank.MinPoints} 不比下一档「{AdventureRanks[i - 1].Id}」的 "
                    + $"{AdventureRanks[i - 1].MinPoints} 高：由低到高写，一档要比一档高";
            }

            var reach = RankOf(rank.MaxDifficultyId);
            if (reach < 0)
            {
                yield return $"{ContentPath} 的冒险评级「{rank.Id}」能接到的难度「{rank.MaxDifficultyId}」不在册";
                continue;
            }

            // 下一档指的难度不在册时上面已经报过，这里不再拿它比。
            var reachBelow = i > 0 ? RankOf(AdventureRanks[i - 1].MaxDifficultyId) : -1;
            if (reach < reachBelow)
            {
                yield return $"{ContentPath} 的冒险评级「{rank.Id}」能接到的难度比下一档「{AdventureRanks[i - 1].Id}」还低";
            }
        }

        // 最难那一档的委托一上板，就要有一档评级接得了它；不然委托板上写不出「要哪一档」。指的难度不在册时上面已经报过。
        var top = AdventureRanks[^1];
        var topReach = RankOf(top.MaxDifficultyId);
        if (topReach >= 0 && topReach < Difficulties.Count - 1)
        {
            yield return $"{ContentPath} 的冒险评级最高那一档「{top.Id}」只接得到「{top.MaxDifficultyId}」，"
                + $"最难那一档「{Difficulties[^1].Id}」的委托谁都接不了";
        }
    }

    /// <summary>委托板跟着学生等级那张表对不上的地方：线从 1 级起、一档比一档高，指的难度在册、只升不降，最后一档出得到最难那一档。</summary>
    private IEnumerable<string> BoardTierProblems()
    {
        const string where = $"{ContentPath} 的 boardTiers";
        if (BoardTiers[0].MinAverageLevel != 1)
        {
            yield return $"{where} 第一档的线是 {BoardTiers[0].MinAverageLevel} 级，要是 1：学生最低 1 级，低于第一档的线就查不到板上出哪几档";
        }

        for (var i = 0; i < BoardTiers.Count; i++)
        {
            var tier = BoardTiers[i];
            if (i > 0 && tier.MinAverageLevel <= BoardTiers[i - 1].MinAverageLevel)
            {
                yield return $"{where} 第 {i + 1} 档的线 {tier.MinAverageLevel} 级不比上一档的 {BoardTiers[i - 1].MinAverageLevel} 级高：由低到高写";
            }

            var reach = RankOf(tier.MaxDifficultyId);
            if (reach < 0)
            {
                yield return $"{where} 第 {i + 1} 档出到的难度「{tier.MaxDifficultyId}」不在册";
            }
            else if (i > 0 && RankOf(BoardTiers[i - 1].MaxDifficultyId) is var below and >= 0 && reach < below)
            {
                yield return $"{where} 第 {i + 1} 档出到的「{tier.MaxDifficultyId}」比上一档的「{BoardTiers[i - 1].MaxDifficultyId}」还低：学生练上去以后难的才多起来";
            }
        }

        // 最难那一档一次都上不了板的话，那几份模板白写。指的难度不在册时上面已经报过。
        var top = RankOf(BoardTiers[^1].MaxDifficultyId);
        if (top >= 0 && top < Difficulties.Count - 1)
        {
            yield return $"{where} 最后一档只出到「{BoardTiers[^1].MaxDifficultyId}」，最难那一档「{Difficulties[^1].Id}」的委托一条都上不了板";
        }
    }

    private static IEnumerable<string> DuplicateIds(string what, IEnumerable<string> ids) =>
        ids.GroupBy(id => id, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .Select(g => $"{ContentPath} 里{what}「{g.Key}」写了 {g.Count()} 次");

    private static IReadOnlyList<T> NonEmpty<T>(IReadOnlyList<T> value, string field) =>
        value is { Count: > 0 } && value.All(v => v is not null)
            ? value
            : throw new ArgumentException($"{ContentPath} 的 {field} 至少要有一项，也不许有空的一项", field);
}

/// <summary>委托难度的一档：叫什么、押金多少、完成涨与失败掉几点冒险评级、每一类委托用掉几小时与几点精力。</summary>
/// <remarks>各档改什么见工作区根 desc/战斗规则.md 的「难度」。地图大小、敌人与精英这几样随关卡那一侧做。</remarks>
public sealed record CommissionDifficulty
{
    /// <summary>稳定标识，委托模板按它指。</summary>
    public required string Id
    {
        get;
        init => field = string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException($"{CommissionConfig.ContentPath} 里一档难度的 Id 不得为空", nameof(Id))
            : value;
    }

    /// <summary>显示名在文本表里的键。</summary>
    public required string NameKey
    {
        get;
        init => field = TextKey.Require(value, $"{CommissionConfig.ContentPath} 里难度的 {nameof(NameKey)}");
    }

    /// <summary>接这一档要付多少押金，以铜币计。无门槛的那一条不收，由 <see cref="CommissionContent.DepositOf"/> 判。</summary>
    /// <remarks>出发那一刻付（<see cref="ExpeditionPrep.Depart"/>），委托完成时与报酬一起退回（<see cref="ExpeditionSettlement"/>）。</remarks>
    public required int DepositCopper
    {
        get;
        init => field = NotNegative(value, nameof(DepositCopper));
    }

    /// <summary>完成这一档的一条，冒险评级涨几点。</summary>
    public required int RatingGain
    {
        get;
        init => field = NotNegative(value, nameof(RatingGain));
    }

    /// <summary>这一档的一条失败（撤出关卡也算），冒险评级掉几点。</summary>
    public required int RatingLoss
    {
        get;
        init => field = NotNegative(value, nameof(RatingLoss));
    }

    /// <summary>
    /// 完成这一档的一条给多少委托经验，这一趟去了的人平分（工作区根 desc/各类公式计算.md 的「经验」）；撤出关卡与失败没有。
    /// 一档比一档多，由 <see cref="CommissionConfig.Problems"/> 核。
    /// </summary>
    public required int Experience
    {
        get;
        init => field = NotNegative(value, nameof(Experience));
    }

    /// <summary>每一类委托这一档用掉几小时与几点精力，一类一份。</summary>
    public required IReadOnlyList<ExpeditionCost> Costs
    {
        get;
        init => field = value is not null && value.All(c => c is not null)
            ? value
            : throw new ArgumentException($"{CommissionConfig.ContentPath} 里难度的 {nameof(Costs)} 不许缺，也不许有空的一项", nameof(Costs));
    }

    /// <summary>这一类在这一档用掉多少。载入时核过每一类正好一份，所以这里找得到。</summary>
    public ExpeditionCost CostOf(CommissionType type) => Costs.First(c => c.Type == type);

    private static int NotNegative(int value, string field) => value >= 0
        ? value
        : throw new ArgumentOutOfRangeException(field, $"{CommissionConfig.ContentPath} 里难度的 {field} 不得为负，实际 {value}");
}

/// <summary>一类委托在一档难度下，这一趟用掉几小时、去了的每个人扣几点精力。结算时一次扣，接下与出发都不扣。</summary>
public sealed record ExpeditionCost
{
    /// <summary>哪一类委托。</summary>
    public required CommissionType Type
    {
        get;
        init => field = Enum.IsDefined(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Type), $"{CommissionConfig.ContentPath} 里一趟用掉的 Type 认不出：{value}");
    }

    /// <summary>用掉几小时，至少 1。</summary>
    public required int Hours
    {
        get;
        init => field = value >= 1
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Hours), $"{CommissionConfig.ContentPath} 里一趟用掉的 Hours 至少 1，实际 {value}");
    }

    /// <summary>去了的每个人扣几点精力。</summary>
    public required int Energy
    {
        get;
        init => field = value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Energy), $"{CommissionConfig.ContentPath} 里一趟扣的 Energy 不得为负，实际 {value}");
    }
}

/// <summary>冒险评级的一档：叫什么、要攒到多少点、这一档能接到哪一档难度（工作区根 desc/战斗规则.md 的「冒险评级与押金」）。</summary>
public sealed record AdventureRank
{
    /// <summary>稳定标识。</summary>
    public required string Id
    {
        get;
        init => field = string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException($"{CommissionConfig.ContentPath} 里一档冒险评级的 Id 不得为空", nameof(Id))
            : value;
    }

    /// <summary>显示名在文本表里的键。</summary>
    public required string NameKey
    {
        get;
        init => field = TextKey.Require(value, $"{CommissionConfig.ContentPath} 里冒险评级的 {nameof(NameKey)}");
    }

    /// <summary>点数攒到这么多就到这一档。</summary>
    public required int MinPoints { get; init; }

    /// <summary>这一档最多能接到哪一档难度。无门槛的那一条不看评级。</summary>
    public required string MaxDifficultyId
    {
        get;
        init => field = string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException($"{CommissionConfig.ContentPath} 里冒险评级的 {nameof(MaxDifficultyId)} 不得为空", nameof(MaxDifficultyId))
            : value;
    }
}

/// <summary>委托板跟着学生等级那张表的一档：名册里学生平均到几级，板上出到哪一档难度为止。</summary>
public sealed record BoardTier
{
    /// <summary>学生的平均等级到了这么多就是这一档，至少 1。</summary>
    public required int MinAverageLevel
    {
        get;
        init => field = value >= 1
            ? value
            : throw new ArgumentOutOfRangeException(
                nameof(MinAverageLevel), $"{CommissionConfig.ContentPath} 里委托板那一档的 MinAverageLevel 至少 1，实际 {value}");
    }

    /// <summary>这一档板上最多出到哪一档难度。无门槛的那一条照旧每天保底。</summary>
    public required string MaxDifficultyId
    {
        get;
        init => field = string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException($"{CommissionConfig.ContentPath} 里委托板那一档的 {nameof(MaxDifficultyId)} 不得为空", nameof(MaxDifficultyId))
            : value;
    }
}

/// <summary>委托的一个特性：上板那天按种子定，之后不变（工作区根 desc/战斗规则.md 的「特性与传言」）。</summary>
/// <remarks>现在只有「平常」，它什么都不改；特性改资源点、敌人、事件与报酬那几样随它们各自那一侧做。</remarks>
public sealed record CommissionTrait
{
    /// <summary>稳定标识，存档里板上那几条按它找回特性。</summary>
    public required string Id
    {
        get;
        init => field = string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException($"{CommissionConfig.ContentPath} 里一个特性的 Id 不得为空", nameof(Id))
            : value;
    }

    /// <summary>显示名在文本表里的键。</summary>
    public required string NameKey
    {
        get;
        init => field = TextKey.Require(value, $"{CommissionConfig.ContentPath} 里特性的 {nameof(NameKey)}");
    }

    /// <summary>
    /// 讨伐那一屏左上角那一块画不画它的图标：「平常」什么都不改，不画，那一块换成第三个空格填上了的那一张。
    /// 缺了载入被拒，不悄悄当成画或不画。
    /// </summary>
    public required bool ShownInBattle { get; init; }
}
