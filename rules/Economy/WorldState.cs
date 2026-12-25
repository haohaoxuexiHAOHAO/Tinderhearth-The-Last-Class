using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>
/// 每日结算推进的那一份世界：今天是哪一天、现在几点、今天报过哪几个作息时刻、那片地、主角的背包与钱包、名册里每个学生的背包、他欠的债、家旁边的货物箱、
/// 每个人用掉的精力与主角昨晚熬没熬夜、委托板与冒险评级、最近一次出征是哪一天与手上那一趟、每个人上一趟带的兵器攻击、
/// 见过哪一种敌人放过哪个技能、开成了几个宝箱，加上世界种子。
/// </summary>
/// <remarks>
/// 结算在它的一份副本上跑、写档成功才换上去（设计仓 design/每日结算系统.md 的「事务」一节），
/// 所以它必须整份复制得出来：<see cref="Clone"/> 出来的副本与原件不共用任何会变的东西。往这里加一样东西时，
/// <see cref="Clone"/> 要跟着复制它，复制那几条测试会提醒。
///
/// 现在几点、今天报过哪几个作息时刻与用掉的精力不进存档：正式存档只在睡觉时写，那时精力已经回满，读回来就是醒来那一刻，
/// 所以三样都从醒来时的值开始（设计仓 design/存档系统.md 的「进哪一侧」一节）。最近一次出征是哪一天与手上那一趟也不进：
/// 睡觉存档那一刻日期已经推到第二天，手上也是空的（设计仓 design/任务系统.md 的「存在哪」一节）。每个人上一趟带的兵器攻击进：
/// 睡一觉之后，下一趟准备页上默认的还是它（同一节）。主角昨晚熬没熬夜也进：它压的正是睡醒之后那一天的精力上限。
/// 见过哪一种敌人放过哪个技能也进：见过一次就一直记着（<see cref="SkillSightings"/>）。开成了几个宝箱也进：读档之后开宝箱接着往下掷，
/// 不从头再来一遍（<see cref="ChestsOpened"/>）。
/// </remarks>
public sealed class WorldState
{
    private readonly Dictionary<string, string> _lastBasicAttacks;
    private readonly Dictionary<string, Bag> _studentBags;
    private readonly HashSet<DayMoment> _reportedMoments;

    /// <summary>
    /// 一份醒来那一刻的世界：6:30，一个作息时刻都还没报，谁都还没用过精力，今天还没出过征。开新档与读档都从这里来。
    /// 每个人上一趟带的兵器攻击（按角色标识给技能标识）读档时从存档里来，不给就是谁都还没出过征；货物箱不给就是空的；
    /// 主角昨晚熬没熬夜读档时从存档里来，不给就是没熬。
    /// </summary>
    public WorldState(
        GameDate date,
        PlotGrid plots,
        Bag bag,
        CommissionBoard commissions,
        AdventureRating rating,
        int seed,
        Wallet wallet,
        Debt debt,
        IReadOnlyDictionary<string, string>? lastBasicAttacks = null,
        CargoBox? cargo = null,
        bool upLateLastNight = false,
        SkillSightings? sightings = null,
        PartyGrowth? growth = null,
        IReadOnlyDictionary<string, Bag>? studentBags = null,
        int chestsOpened = 0)
        : this(date, plots, bag, commissions, rating, seed, wallet, debt, cargo ?? new CargoBox(), time: ClockTime.Wake,
               reportedMoments: [], energy: new EnergyLedger(), upLateLastNight: upLateLastNight, lastDeparture: null,
               expedition: null, lastBasicAttacks: lastBasicAttacks ?? new Dictionary<string, string>(),
               sightings: sightings ?? new SkillSightings(), growth: growth ?? new PartyGrowth(),
               studentBags: studentBags ?? new Dictionary<string, Bag>(), chestsOpened: chestsOpened)
    {
    }

    private WorldState(
        GameDate date,
        PlotGrid plots,
        Bag bag,
        CommissionBoard commissions,
        AdventureRating rating,
        int seed,
        Wallet wallet,
        Debt debt,
        CargoBox cargo,
        ClockTime time,
        IEnumerable<DayMoment> reportedMoments,
        EnergyLedger energy,
        bool upLateLastNight,
        GameDate? lastDeparture,
        Expedition? expedition,
        IReadOnlyDictionary<string, string> lastBasicAttacks,
        SkillSightings sightings,
        PartyGrowth growth,
        IReadOnlyDictionary<string, Bag> studentBags,
        int chestsOpened)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(chestsOpened);
        ArgumentNullException.ThrowIfNull(plots);
        ArgumentNullException.ThrowIfNull(bag);
        ArgumentNullException.ThrowIfNull(studentBags);
        if (studentBags.ContainsKey(CharacterDefinition.ProtagonistId))
        {
            throw new ArgumentException(
                $"学生的背包里有「{CharacterDefinition.ProtagonistId}」：主角的背包是 {nameof(Bag)} 那一个，不在学生那几个里", nameof(studentBags));
        }

        ArgumentNullException.ThrowIfNull(commissions);
        ArgumentNullException.ThrowIfNull(wallet);
        ArgumentNullException.ThrowIfNull(debt);
        ArgumentNullException.ThrowIfNull(cargo);

        Date = date;
        Plots = plots;
        Bag = bag;
        Wallet = wallet;
        Debt = debt;
        Cargo = cargo;
        Commissions = commissions;
        Rating = rating;
        Seed = seed;
        Time = time;
        _reportedMoments = [.. reportedMoments];
        Energy = energy;
        UpLateLastNight = upLateLastNight;
        LastDepartureDay = lastDeparture;
        Expedition = expedition;
        _lastBasicAttacks = new Dictionary<string, string>(lastBasicAttacks, StringComparer.Ordinal);
        Sightings = sightings ?? throw new ArgumentNullException(nameof(sightings));
        Growth = growth ?? throw new ArgumentNullException(nameof(growth));
        _studentBags = new Dictionary<string, Bag>(studentBags, StringComparer.Ordinal);
        ChestsOpened = chestsOpened;
    }

    /// <summary>今天是哪一天。</summary>
    public GameDate Date { get; private set; }

    /// <summary>
    /// 现在几点。醒来时置成 6:30；在基地与城区里，日内时钟照现实过去的秒数往后推（<see cref="DayClock"/>）；一趟出征结算时按任务一次往后推。
    /// </summary>
    public ClockTime Time { get; private set; }

    /// <summary>今天报过了哪几个作息时刻。只有日内时钟往里记（<see cref="DayClock"/>），醒来时清空。</summary>
    public IReadOnlySet<DayMoment> ReportedMoments => _reportedMoments;

    /// <summary>每个人今天用掉了几点精力。还剩几点照 <see cref="EnergyLeftOf"/> 算。</summary>
    public EnergyLedger Energy { get; }

    /// <summary>主角昨晚熬没熬夜：熬了，今天他的精力上限压低熬夜那一项（<see cref="EnergyCapOf"/>）。</summary>
    /// <remarks>
    /// 它是精力上限里各自存的那几项之一，存的是熬没熬、不存压低了几点：压低几点照配置算，存了就是一个派生量
    /// （设计仓 design/存档系统.md 的「派生量」一节）。学生不熬夜（工作区根 desc/经营规则.md 的「作息与熬夜」），所以只记主角。
    /// </remarks>
    public bool UpLateLastNight { get; private set; }

    /// <summary>那片地。</summary>
    public PlotGrid Plots { get; }

    /// <summary>主角的背包。</summary>
    public Bag Bag { get; }

    /// <summary>名册里每个学生的背包，按角色标识给。网格与主角的同一档，没有随身栏那一排；开新档时个个是空的。</summary>
    /// <remarks>
    /// 每个角色都有自己的背包（工作区根 desc/经营规则.md 的「背包与仓库」），学生拿到的进他自己的，不进主角的。
    /// 全队一个背包等级，所以网格照主角那一个的大小（设计仓 design/背包系统.md 的「为什么这样定」）。随身栏那一排是屏幕上主角那一排，学生没有。
    /// </remarks>
    public IReadOnlyDictionary<string, Bag> StudentBags => _studentBags;

    /// <summary>主角的钱包。</summary>
    public Wallet Wallet { get; }

    /// <summary>主角欠鲨鱼商会的债。</summary>
    public Debt Debt { get; }

    /// <summary>家旁边的货物箱：订的货落在这里，等人来拿。</summary>
    public CargoBox Cargo { get; }

    /// <summary>锈月酒馆那块委托板。</summary>
    public CommissionBoard Commissions { get; }

    /// <summary>冒险评级，整支队伍一个。只在一趟出征结算时变（<see cref="ExpeditionSettlement"/>）。</summary>
    public AdventureRating Rating { get; private set; }

    /// <summary>世界种子：开新档时定下，之后不变。按种子掷的东西（委托板每天补满）都从它与日期掷。</summary>
    public int Seed { get; }

    /// <summary>最近一次出征是哪一天；还没出过征是 <c>null</c>。</summary>
    public GameDate? LastDepartureDay { get; private set; }

    /// <summary>今天出过征没有：与今天一比就知道。一天只出一趟（工作区根 desc/战斗规则.md 的「一天一趟」）。</summary>
    public bool DepartedToday => LastDepartureDay == Date;

    /// <summary>手上那一趟：出发了、还没结算的那一趟。不在出征时是 <c>null</c>。</summary>
    public Expedition? Expedition { get; private set; }

    /// <summary>
    /// 每个人上一趟带的兵器攻击，按角色标识给技能标识；从没出过征的人不在里面。准备页上默认带的就是它（<see cref="ExpeditionPrep"/>），
    /// 出发那一刻换成这一趟带的（<see cref="RecordDeparture"/>）。
    /// </summary>
    public IReadOnlyDictionary<string, string> LastBasicAttacks => _lastBasicAttacks;

    /// <summary>
    /// 见过哪一种敌人放过哪个技能：出征时交给战斗区域，敌人放一个技能就记一对，他的角色信息面板照它写出见过的那几个。
    /// 开新档时什么都没见过。
    /// </summary>
    public SkillSightings Sightings { get; }

    /// <summary>每个人练到了哪：几级、攒了多少经验、还没分的点。开新档时谁都在角色定义上写的那一级。</summary>
    public PartyGrowth Growth { get; }

    /// <summary>
    /// 这一局开成了几个宝箱。开下一个时掷的那一串从世界种子与它定下（<see cref="ChestOpening"/>），开成了才多一个：
    /// 放不下被拒之后再开，开出来的还是那些。进存档，读档之后接着往下掷。开新档时是 0。
    /// </summary>
    public int ChestsOpened { get; private set; }

    /// <summary>记下又开成了一个宝箱。只有开宝箱那一下调它（<see cref="ChestOpening.Open"/>）。</summary>
    public void RecordChestOpened() => ChestsOpened = checked(ChestsOpened + 1);

    /// <summary>
    /// 开新档：日期是开局那一天，地是场景里那片地的起始状态，主角的背包与货物箱是空的，名册里每个学生一个空背包、网格与主角的一样大，
    /// 钱包里是起始资金，债是配置里的本金、还没有利息，冒险评级在最低那一档，委托板照开局那一天补满。
    /// </summary>
    /// <remarks>
    /// 开局时背包里什么都没有：起始资金只够买第一批种子，债务本金已经记在账上（工作区根 desc/经营规则.md 的「开局」一节）。
    /// 交进来的背包装着东西就抛。委托板走的是每日结算里那同一个补满，不另写一条开局的路。
    /// </remarks>
    /// <param name="plots">场景里那片地的起始状态。</param>
    /// <param name="bag">开新档时的背包，空的。</param>
    /// <param name="commissions">委托模板与配置。</param>
    /// <param name="economy">起始资金与债务本金从这里读。</param>
    /// <param name="seed">这一局的世界种子。</param>
    /// <param name="students">开局名册里的学生：每人一个背包；委托板出到哪一档难度照他们开局那一级查。同一个人写了两遍就抛。</param>
    public static WorldState NewGame(
        PlotGrid plots, Bag bag, CommissionContent commissions, EconomyConfig economy, int seed, IReadOnlyCollection<CharacterDefinition> students)
    {
        ArgumentNullException.ThrowIfNull(bag);
        ArgumentNullException.ThrowIfNull(commissions);
        ArgumentNullException.ThrowIfNull(economy);
        ArgumentNullException.ThrowIfNull(students);
        if (!bag.IsEmpty)
        {
            throw new ArgumentException("开新档时背包是空的，交进来的那一份装着东西", nameof(bag));
        }

        var twice = students.GroupBy(s => s.Id, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (twice.Count > 0)
        {
            throw new ArgumentException($"开局名册里「{string.Join("」「", twice)}」写了不止一遍", nameof(students));
        }

        var growth = new PartyGrowth();
        var board = new CommissionBoard();
        board.Refill(commissions, seed, Calendar.StartDate, growth.AverageLevelOf(students));
        return new(
            Calendar.StartDate, plots, bag, commissions: board, rating: AdventureRating.Start, seed: seed,
            wallet: new Wallet(economy.StartCopper), debt: new Debt(economy.DebtPrincipalCopper, interestCopper: 0), growth: growth,
            studentBags: students.ToDictionary(s => s.Id, _ => new Bag(bag.GridWidth, bag.GridHeight, bag.Items), StringComparer.Ordinal));
    }

    /// <summary>日期往前推一天。只有每日结算的「日期推进」那一步调它。</summary>
    public void AdvanceDate() => Date = Date.Next();

    /// <summary>时刻往后推几小时。一趟出征结算时用掉的时间从这里扣。</summary>
    public void AdvanceHours(int hours) => Time = Time.PlusHours(hours);

    /// <summary>时刻往后推几分钟。只有日内时钟调它（<see cref="DayClock"/>）。</summary>
    public void AdvanceMinutes(int minutes) => Time = Time.PlusMinutes(minutes);

    /// <summary>记下今天报过了这一个作息时刻。只有日内时钟调它；今天已经报过还要记，是哪里漏了一道，当场抛。</summary>
    public void MarkReported(DayMoment moment)
    {
        if (!_reportedMoments.Add(moment))
        {
            throw new InvalidOperationException($"作息时刻「{moment}」今天已经报过了");
        }
    }

    /// <summary>醒来：时刻置成 6:30，今天报过的作息时刻清空。只有每日结算的「次日 6:30 醒来」那一步调它。</summary>
    public void WakeUp()
    {
        Time = ClockTime.Wake;
        _reportedMoments.Clear();
    }

    /// <summary>
    /// 记下今天出过征、带去的每个人这一趟带的兵器攻击，这一趟变成手上那一趟。准备页上点出发那一刻调它（<see cref="ExpeditionPrep.Depart"/>），
    /// 那一条同时离开委托板。没带去的人上一趟带的照旧。
    /// 手上已经有一趟就抛：那一趟结算完才拿得掉。带去的人与带的兵器攻击对不上也抛。抛的时候一样都不记。
    /// </summary>
    public void RecordDeparture(Expedition trip)
    {
        ArgumentNullException.ThrowIfNull(trip);
        if (Expedition is { } underway)
        {
            throw new InvalidOperationException($"手上那一趟（「{underway.Commission.TemplateId}」）还没结算，出不了第二趟");
        }

        List<string> mismatched =
        [
            .. trip.Party.Where(id => !trip.BasicAttacks.ContainsKey(id)).Select(id => $"「{id}」没写带哪一个兵器攻击"),
            .. trip.BasicAttacks.Keys.Where(id => !trip.Party.Contains(id)).Select(id => $"「{id}」写了兵器攻击却没带去"),
        ];
        if (mismatched.Count > 0)
        {
            throw new ArgumentException($"这一趟带的人与带的兵器攻击对不上：{string.Join("；", mismatched)}", nameof(trip));
        }

        LastDepartureDay = Date;
        Expedition = trip;
        foreach (var id in trip.Party)
        {
            _lastBasicAttacks[id] = trip.BasicAttacks[id];
        }
    }

    /// <summary>冒险评级换成这一份。只有一趟出征的结算调它（<see cref="ExpeditionSettlement"/>）。</summary>
    public void SetRating(AdventureRating rating) => Rating = rating;

    /// <summary>手上那一趟结算完了，拿掉它。只有一趟出征的结算调它；手上没有就抛。</summary>
    public void FinishExpedition()
    {
        if (Expedition is null)
        {
            throw new InvalidOperationException("手上没有出发了的那一趟，拿不掉");
        }

        Expedition = null;
    }

    /// <summary>这个人现在的四项属性：角色定义上开局写的，加上他分进去的那几点（<see cref="Growth"/>）。</summary>
    public CharacterAttributes AttributesOf(CharacterDefinition character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return Growth.Of(character).AttributesOn(character);
    }

    /// <summary>这个人现在的精力上限：照配置从他现在的体质算（<see cref="AttributesOf"/>），他是主角、昨晚熬了夜就再压低熬夜那一项。</summary>
    public int EnergyCapOf(CharacterDefinition character, EnergyConfig config)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(config);
        return config.CapOf(AttributesOf(character), UpLateLastNight && character.Id == CharacterDefinition.ProtagonistId);
    }

    /// <summary>这个人还剩几点精力：他现在的上限（<see cref="EnergyCapOf"/>）减去他今天用掉的。</summary>
    public int EnergyLeftOf(CharacterDefinition character, EnergyConfig config)
    {
        var cap = EnergyCapOf(character, config);
        return Energy.RemainingOf(character.Id, cap);
    }

    /// <summary>扣这个人几点精力。一趟出征结算时扣去了的人，从这里扣；扣的比剩下的多就抛，一点都不扣。</summary>
    public void SpendEnergy(CharacterDefinition character, int points, EnergyConfig config)
    {
        var cap = EnergyCapOf(character, config);
        Energy.Spend(character.Id, points, cap);
    }

    /// <summary>扣这个人几点精力，不够就扣到 0 为止，返回真扣了几点。主角亲自干活从这里扣（<see cref="HandWork"/>）。</summary>
    public int SpendEnergyUpTo(CharacterDefinition character, int points, EnergyConfig config)
    {
        var cap = EnergyCapOf(character, config);
        return Energy.SpendUpTo(character.Id, points, cap);
    }

    /// <summary>记下主角今晚熬没熬夜，明天的精力上限照它算。只有每日结算的「精力上限计算」那一步调它。</summary>
    public void SetUpLateLastNight(bool upLate) => UpLateLastNight = upLate;

    /// <summary>整份复制。</summary>
    /// <remarks>手上那一趟一经出发就不变，副本与原件共用它不碍事。</remarks>
    public WorldState Clone() =>
        new(Date, Plots.Clone(), Bag.Clone(), Commissions.Clone(), Rating, Seed, Wallet.Clone(), Debt.Clone(), Cargo.Clone(),
            time: Time, reportedMoments: _reportedMoments, energy: Energy.Clone(), upLateLastNight: UpLateLastNight,
            lastDeparture: LastDepartureDay, expedition: Expedition, lastBasicAttacks: _lastBasicAttacks,
            sightings: Sightings.Clone(), growth: Growth.Clone(),
            studentBags: _studentBags.ToDictionary(p => p.Key, p => p.Value.Clone(), StringComparer.Ordinal),
            chestsOpened: ChestsOpened);
}
