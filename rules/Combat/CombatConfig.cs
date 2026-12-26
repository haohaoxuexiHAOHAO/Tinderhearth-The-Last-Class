using Tinderhearth.Rules.Foundation.Content;

namespace Tinderhearth.Rules.Combat;

/// <summary>战斗那一份配置（代码仓 <c>data/config/combat.json</c>）。代码里不出现这些数字的字面量。</summary>
/// <remarks>
/// 值都是占位，正式的归设计仓 design/数值模型.md。每一格都用 <c>required</c>：缺了载入被拒，没有能用的默认值，
/// 理由同 <see cref="Foundation.Config.GameConfig"/> 写的那一条静默失效。
/// </remarks>
public sealed record CombatConfig
{
    public const string ContentPath = "config/combat.json";

    /// <summary>面板每一项怎么从属性算。</summary>
    public required CombatPanelConfig Panel
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(Panel), $"{ContentPath} 的 Panel 不得为 null");
    }

    /// <summary>走一格花几点行动力。</summary>
    public required MovementConfig Movement
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(Movement), $"{ContentPath} 的 Movement 不得为 null");
    }

    /// <summary>打不打得中。</summary>
    public required HitConfig Hit
    {
        get;
        init => field = (value ?? throw new ArgumentNullException(nameof(Hit), $"{ContentPath} 的 Hit 不得为 null")).Checked();
    }

    /// <summary>打多少。</summary>
    public required DamageConfig Damage
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(Damage), $"{ContentPath} 的 Damage 不得为 null");
    }

    /// <summary>我方必备的那几个技能各指哪一份技能定义。</summary>
    public required AllySkillsConfig AllySkills
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(AllySkills), $"{ContentPath} 的 AllySkills 不得为 null");
    }

    /// <summary>主角另外必备的那几个技能各指哪一份技能定义。</summary>
    public required ProtagonistSkillsConfig ProtagonistSkills
    {
        get;
        init => field = value ?? throw new ArgumentNullException(
            nameof(ProtagonistSkills), $"{ContentPath} 的 ProtagonistSkills 不得为 null");
    }

    /// <summary>没人操作的人照最低一档打时看的那几条线。</summary>
    public required AiConfig Ai
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(Ai), $"{ContentPath} 的 Ai 不得为 null");
    }

    /// <summary>按层数算的状态怎么叠：折算比例，与各自最多叠几层。</summary>
    public required StatusConfig Statuses
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(Statuses), $"{ContentPath} 的 Statuses 不得为 null");
    }

    /// <summary>升级：最高几级、每一级要攒多少经验、升一级给几点。经验从出征来，所以放在这一份里（工作区根 desc/各类公式计算.md 的「经验」）。</summary>
    public required Progression.GrowthConfig Growth
    {
        get;
        init => field = (value ?? throw new ArgumentNullException(nameof(Growth), $"{ContentPath} 的 Growth 不得为 null")).Checked();
    }

    public static CombatConfig Parse(string json) => ContentJson.Parse<CombatConfig>(json, ContentPath);

    /// <summary>从内容目录里读这一份。缺了这一份当场抛。</summary>
    public static CombatConfig Load(ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.Resolve("config").TryGetValue(ContentPath, out var entry)
            ? Parse(entry.Text)
            : throw new FileNotFoundException($"缺少 {ContentPath}");
    }
}

/// <summary>走一格花几点行动力（工作区根 desc/各类公式计算.md 的「行动力」）。斜着走也算一格。</summary>
public sealed record MovementConfig
{
    /// <summary>走一格花几点。</summary>
    public required int StepCost
    {
        get;
        init => field = value > 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(StepCost), $"{CombatConfig.ContentPath} 的 Movement.StepCost 必须为正，实际 {value}");
    }

    /// <summary>贴着敌人走那一步多花几点：这一步走之前和走之后都挨着敌人时加上，挨着几个都只加一次。</summary>
    public required int ExtraBesideEnemy
    {
        get;
        init => field = value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(
                nameof(ExtraBesideEnemy), $"{CombatConfig.ContentPath} 的 Movement.ExtraBesideEnemy 不得为负，实际 {value}");
    }
}

/// <summary>打不打得中（工作区根 desc/各类公式计算.md 的「命中」）：命中几率常规情况下的上下限，与闪避的距离倍率。几率写小数，1 就是 100%。</summary>
public sealed record HitConfig
{
    /// <summary>常规情况下命中几率最低多少。</summary>
    public required double MinChance
    {
        get;
        init => field = Probability(value, nameof(MinChance));
    }

    /// <summary>常规情况下命中几率最高多少，不得低于 <see cref="MinChance"/>。</summary>
    public required double MaxChance
    {
        get;
        init => field = Probability(value, nameof(MaxChance));
    }

    /// <summary>闪避的距离倍率：第一个数是挨着（隔 1 格）时的，每多隔一格取下一个数，比这一串还远的都取最后一个。</summary>
    /// <remarks>随距离只升不降，desc 那一节写着：降了，退开反而更好命中。</remarks>
    public required IReadOnlyList<double> DodgeByDistance
    {
        get;
        init => field = Ascending(value);
    }

    /// <summary>隔这么多格时，守方的面板闪避率乘多少。</summary>
    /// <param name="distance">隔几格，照走路的数法，至少 1。</param>
    public double DodgeMultiplierAt(int distance)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(distance, 1);
        return DodgeByDistance[Math.Min(distance, DodgeByDistance.Count) - 1];
    }

    /// <summary>上下限对不对得上。读每一格时还看不到另一格，所以整份读完再核。</summary>
    internal HitConfig Checked() => MinChance <= MaxChance
        ? this
        : throw new ArgumentOutOfRangeException(
            nameof(MaxChance), $"{CombatConfig.ContentPath} 的 Hit.MaxChance（{MaxChance}）比 Hit.MinChance（{MinChance}）还低");

    private static double Probability(double value, string field) => value is >= 0 and <= 1
        ? value
        : throw new ArgumentOutOfRangeException(field, $"{CombatConfig.ContentPath} 的 Hit.{field} 要在 0 到 1 之间，实际 {value}");

    private static IReadOnlyList<double> Ascending(IReadOnlyList<double> values)
    {
        const string where = $"{CombatConfig.ContentPath} 的 Hit.{nameof(DodgeByDistance)}";
        if (values is null || values.Count == 0)
        {
            throw new ArgumentException($"{where} 至少要写一个数：挨着时的那一个", nameof(DodgeByDistance));
        }

        if (values.Any(v => !double.IsFinite(v) || v < 0))
        {
            throw new ArgumentOutOfRangeException(nameof(DodgeByDistance), $"{where} 每个数都不得小于 0，实际 [{string.Join(", ", values)}]");
        }

        for (var i = 1; i < values.Count; i++)
        {
            if (values[i] < values[i - 1])
            {
                throw new ArgumentOutOfRangeException(
                    nameof(DodgeByDistance),
                    $"{where} 随距离只升不降，隔 {i + 1} 格的 {values[i]} 比隔 {i} 格的 {values[i - 1]} 小");
            }
        }

        return [.. values];
    }
}

/// <summary>打多少（工作区根 desc/各类公式计算.md 的「伤害」）：防御减免里的 K，与挂着「格挡」时受到的伤害降低几成。</summary>
public sealed record DamageConfig
{
    /// <summary>防御减免 = 有效防御 ÷ (有效防御 + K) 里的那个 K，物理、魔法共用，要为正。</summary>
    public required double DefenseK
    {
        get;
        init => field = double.IsFinite(value) && value > 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(DefenseK), $"{CombatConfig.ContentPath} 的 Damage.DefenseK 必须为正，实际 {value}");
    }

    /// <summary>挂着「格挡」时受到的伤害降低几成：0.5 就是少一半。在 0 到 1 之间。</summary>
    public required double BlockReduction
    {
        get;
        init => field = value is >= 0 and <= 1
            ? value
            : throw new ArgumentOutOfRangeException(
                nameof(BlockReduction), $"{CombatConfig.ContentPath} 的 Damage.BlockReduction 要在 0 到 1 之间，实际 {value}");
    }
}

/// <summary>
/// 我方必备的那几个技能（工作区根 desc/技能.md 的「基础技能」：主角和学生的防御、标记目标、凝聚屏障、紧急治疗都必备，不用挑）
/// 各指哪一份技能定义。我方上场的人都带着它们，角色定义上不用写；敌人只会自己角色定义上写的，要防御就写上防御。
/// </summary>
public sealed record AllySkillsConfig
{
    /// <summary>防御。AI 打不着人时放它；敌人角色定义上写了它的也照这样放。</summary>
    public required string Defend
    {
        get;
        init => field = Id(value, nameof(Defend));
    }

    /// <summary>标记目标。AI 照最低一档打，不放它（工作区根 desc/战斗规则.md 的「战斗智慧」）。</summary>
    public required string MarkTarget
    {
        get;
        init => field = Id(value, nameof(MarkTarget));
    }

    /// <summary>凝聚屏障。AI 照最低一档打，不放它：给队友上屏障归分档的行为。</summary>
    public required string CondenseBarrier
    {
        get;
        init => field = Id(value, nameof(CondenseBarrier));
    }

    /// <summary>紧急治疗。AI 在 HP 过低时给自己放（<see cref="AiConfig.LowHpRatio"/>）。</summary>
    public required string EmergencyTreatment
    {
        get;
        init => field = Id(value, nameof(EmergencyTreatment));
    }

    /// <summary>全部标识，照技能栏上的先后：防御、标记目标、凝聚屏障、紧急治疗。</summary>
    public IReadOnlyList<string> All => [Defend, MarkTarget, CondenseBarrier, EmergencyTreatment];

    private static string Id(string value, string field) => string.IsNullOrWhiteSpace(value)
        ? throw new ArgumentException($"{CombatConfig.ContentPath} 的 AllySkills.{field} 要写一个技能的标识", field)
        : value;
}

/// <summary>
/// 主角另外必备的那几个技能（工作区根 desc/技能.md 的「基础技能」：主角还必备「指挥」，学生与敌人没有）各指哪一份技能定义。
/// 主角上场都带着，排在我方必备那几个后面，角色定义上不用写。
/// </summary>
public sealed record ProtagonistSkillsConfig
{
    /// <summary>
    /// 指挥：对一名学生放，接管他这一轮的回合（工作区根 desc/战斗规则.md 的「玩家操作谁」）。它做的事只有接管，所以认它靠这一格，
    /// 不靠技能定义上的伤害、治疗那几格（<see cref="CombatContent.Command"/>）。
    /// </summary>
    public required string Command
    {
        get;
        init => field = string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException($"{CombatConfig.ContentPath} 的 ProtagonistSkills.{nameof(Command)} 要写一个技能的标识", nameof(Command))
            : value;
    }

    /// <summary>全部标识，照技能栏上的先后。</summary>
    public IReadOnlyList<string> All => [Command];
}

/// <summary>没人操作的人照最低一档打时看的那几条线（工作区根 desc/战斗规则.md 的「战斗智慧」所有档都会的那一张表）。</summary>
public sealed record AiConfig
{
    /// <summary>HP 过低那条线：HP 低于上限的这么多就算过低，先给自己放治疗技能。在 0 到 1 之间，0.3 就是 30%。</summary>
    public required double LowHpRatio
    {
        get;
        init => field = double.IsFinite(value) && value is >= 0 and <= 1
            ? value
            : throw new ArgumentOutOfRangeException(
                nameof(LowHpRatio), $"{CombatConfig.ContentPath} 的 Ai.LowHpRatio 要在 0 到 1 之间，实际 {value}");
    }
}

/// <summary>
/// 按层数算的状态怎么叠（工作区根 desc/各类公式计算.md 的「同一个状态再获得一次时怎么叠」）与各自最多叠几层
/// （desc/状态.md 那几张表的「最多叠加」）。
/// </summary>
public sealed record StatusConfig
{
    /// <summary>
    /// 折算比例 r：效果 = 第 1 层 + 第 2 层 × r + 第 3 层 × r² + …。在 0 到 1 之间、不含 0；desc 的起步值是 0.9。
    /// 缺了载入被拒，不悄悄当成 1。
    /// </summary>
    public required double StackRatio
    {
        get;
        init => field = double.IsFinite(value) && value is > 0 and <= 1
            ? value
            : throw new ArgumentOutOfRangeException(
                nameof(StackRatio), $"{CombatConfig.ContentPath} 的 Statuses.StackRatio 要在 0 到 1 之间、不含 0，实际 {value}");
    }

    /// <summary>按层数算的状态各自最多叠几层，按状态标识给，每个至少 1。认得哪几个、写全没有，由 <see cref="CombatContent"/> 核。</summary>
    public required IReadOnlyDictionary<string, int> MaxLayers
    {
        get;
        init => field = AtLeastOne(value);
    }

    /// <summary>
    /// 挂着「麻痹」的人每放完一个技能，被电到的几率：0 到 1，0.3 就是三成。desc 只写「可能受到伤害」，没写几成，这里是起步值，
    /// 正式的归设计仓 design/数值模型.md。缺了载入被拒。
    /// </summary>
    public required double ParalysisChance
    {
        get;
        init => field = double.IsFinite(value) && value is >= 0 and <= 1
            ? value
            : throw new ArgumentOutOfRangeException(
                nameof(ParalysisChance), $"{CombatConfig.ContentPath} 的 Statuses.ParalysisChance 要在 0 到 1 之间，实际 {value}");
    }

    private static IReadOnlyDictionary<string, int> AtLeastOne(IReadOnlyDictionary<string, int> values)
    {
        ArgumentNullException.ThrowIfNull(values, nameof(MaxLayers));
        var wrong = values.Where(p => p.Value < 1).Select(p => $"「{p.Key}」写了 {p.Value}").ToList();
        return wrong.Count == 0
            ? new Dictionary<string, int>(values, StringComparer.Ordinal)
            : throw new ArgumentOutOfRangeException(
                nameof(MaxLayers), $"{CombatConfig.ContentPath} 的 Statuses.MaxLayers 每个至少叠 1 层：{string.Join("、", wrong)}");
    }
}

/// <summary>面板上一项怎么从属性算：初始值 + 每点属性给的 × 那一项属性。</summary>
public sealed record PanelConversion
{
    /// <summary>初始值。</summary>
    public required double Base
    {
        get;
        init => field = NotNegative(value, nameof(Base));
    }

    /// <summary>每点属性给多少。</summary>
    public required double PerPoint
    {
        get;
        init => field = NotNegative(value, nameof(PerPoint));
    }

    /// <summary>那一项属性是这么多点时，这一项是多少。</summary>
    public double At(int points) => Base + (PerPoint * points);

    private static double NotNegative(double value, string field) => double.IsFinite(value) && value >= 0
        ? value
        : throw new ArgumentOutOfRangeException(field, $"面板换算的 {field} 必须是不小于 0 的数，实际 {value}");
}

/// <summary>面板每一项各自怎么换算。哪一项看哪一项属性是规则，写在 <see cref="CombatPanel.From"/>，不在配置里。</summary>
/// <remarks>那张表在工作区根 desc/各类公式计算.md 的「属性换算成面板」。物理攻击与魔法攻击不换算、都从 100% 起，所以这里没有它们。</remarks>
public sealed record CombatPanelConfig
{
    public required PanelConversion HpMax { get; init => field = Present(value, nameof(HpMax)); }

    public required PanelConversion MpMax { get; init => field = Present(value, nameof(MpMax)); }

    public required PanelConversion HpRegen { get; init => field = Present(value, nameof(HpRegen)); }

    public required PanelConversion MpRegen { get; init => field = Present(value, nameof(MpRegen)); }

    public required PanelConversion PhysicalDefense { get; init => field = Present(value, nameof(PhysicalDefense)); }

    public required PanelConversion MagicDefense { get; init => field = Present(value, nameof(MagicDefense)); }

    public required PanelConversion ToughnessMax { get; init => field = Present(value, nameof(ToughnessMax)); }

    public required PanelConversion HitRate { get; init => field = Present(value, nameof(HitRate)); }

    public required PanelConversion DodgeRate { get; init => field = Present(value, nameof(DodgeRate)); }

    public required PanelConversion PhysicalCritChance { get; init => field = Present(value, nameof(PhysicalCritChance)); }

    public required PanelConversion MagicCritChance { get; init => field = Present(value, nameof(MagicCritChance)); }

    public required PanelConversion PhysicalCritMultiplier { get; init => field = Present(value, nameof(PhysicalCritMultiplier)); }

    public required PanelConversion MagicCritMultiplier { get; init => field = Present(value, nameof(MagicCritMultiplier)); }

    private static PanelConversion Present(PanelConversion value, string field) =>
        value ?? throw new ArgumentNullException(field, $"{CombatConfig.ContentPath} 的 Panel.{field} 不得为 null");
}
