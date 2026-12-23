namespace Tinderhearth.Rules.Progression;

/// <summary>
/// 升级那一份配置：最高几级、每一级要攒多少经验、升一级给几点、击杀经验怎么按等级差折、没出战的学生补多少。
/// 在讨伐那一份配置的 growth 那一格（代码仓 <c>data/config/combat.json</c>），规则在工作区根 desc/角色面板.md 的「等级与点数」
/// 与「四项属性」、desc/各类公式计算.md 的「经验」。
/// </summary>
/// <remarks>
/// 每一格都用 <c>required</c>，缺了载入被拒；数不对、经验表与最高几级对不上，当场一次全报（<see cref="Checked"/>）。
/// 经验表、等级差修正与补多少都是起步值，正式的归设计仓 design/数值模型.md。
/// </remarks>
public sealed record GrowthConfig
{
    /// <summary>最高几级。</summary>
    public required int MaxLevel { get; init; }

    /// <summary>从 1 级升到 2 级起，每升一级要攒多少经验：第 n 个数是从 n 级升到 n + 1 级要的，一共比最高几级少一个，每个都大于 0。</summary>
    public required IReadOnlyList<int> ExperienceToNext
    {
        get;
        init => field = value is null ? throw new ArgumentNullException(nameof(ExperienceToNext)) : [.. value];
    }

    /// <summary>每升 1 级给几点属性点。</summary>
    public required int AttributePointsPerLevel { get; init; }

    /// <summary>每升几级给 1 点战斗天赋点：升到这个数的整数倍那一级时给。</summary>
    public required int CombatTalentPointEveryLevels { get; init; }

    /// <summary>每项属性最多几点：开局写在角色定义上的与分进去的加起来。</summary>
    public required int AttributeMax { get; init; }

    /// <summary>
    /// 击杀经验的等级差修正：第 n 个数（从 0 数起）是打死他的人比他高 n 级时乘的那个数，不比他高的取第一个，
    /// 比这一串还高的乘 0（工作区根 desc/各类公式计算.md 的「经验」：高得越多拿得越少，高出很多拿 0）。每个在 0 到 1 之间，只降不升。
    /// </summary>
    public required IReadOnlyList<double> KillExperienceByLevelsAbove
    {
        get;
        init => field = value is null ? throw new ArgumentNullException(nameof(KillExperienceByLevelsAbove)) : [.. value];
    }

    /// <summary>没出战的学生补多少：这一趟去了的人平均拿的经验乘这个数（工作区根 desc/经营规则.md 的「没出战」），0 到 1 之间。</summary>
    public required double StayHomeShare { get; init; }

    /// <summary>比敌人高 <paramref name="levelsAbove"/> 级时击杀经验乘几；不比他高（0 或负数）取第一个。</summary>
    public double KillModifierAt(int levelsAbove) => levelsAbove switch
    {
        <= 0 => KillExperienceByLevelsAbove[0],
        _ when levelsAbove < KillExperienceByLevelsAbove.Count => KillExperienceByLevelsAbove[levelsAbove],
        _ => 0,
    };

    /// <summary>从 <paramref name="level"/> 级升到下一级要攒多少经验；已经是最高一级的是 <c>null</c>。</summary>
    public int? ExperienceToNextFrom(int level)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(level, MaxLevel);
        return level == MaxLevel ? null : ExperienceToNext[level - 1];
    }

    /// <summary>升到 <paramref name="level"/> 级那一下给不给 1 点战斗天赋点。</summary>
    public bool GivesCombatTalentPointAt(int level) => level % CombatTalentPointEveryLevels == 0;

    /// <summary>核一遍：哪一格不对一次全报，全对原样返回。</summary>
    public GrowthConfig Checked()
    {
        const string where = "data/config/combat.json 的 growth";
        var problems = new List<string>();
        if (MaxLevel < 2)
        {
            problems.Add($"{where}.maxLevel 至少是 2，实际 {MaxLevel}");
        }
        else if (ExperienceToNext.Count != MaxLevel - 1)
        {
            problems.Add($"{where}.experienceToNext 要写 {MaxLevel - 1} 个数（从 1 级升到 2 级起，到升到 {MaxLevel} 级为止），实际 {ExperienceToNext.Count} 个");
        }

        problems.AddRange(ExperienceToNext
            .Select((value, index) => (value, index))
            .Where(entry => entry.value <= 0)
            .Select(entry => $"{where}.experienceToNext 第 {entry.index + 1} 个（从 {entry.index + 1} 级升到 {entry.index + 2} 级）要大于 0，实际 {entry.value}"));
        if (AttributePointsPerLevel < 0)
        {
            problems.Add($"{where}.attributePointsPerLevel 不能是负数，实际 {AttributePointsPerLevel}");
        }

        if (CombatTalentPointEveryLevels < 1)
        {
            problems.Add($"{where}.combatTalentPointEveryLevels 至少是 1，实际 {CombatTalentPointEveryLevels}");
        }

        if (AttributeMax < 1)
        {
            problems.Add($"{where}.attributeMax 至少是 1，实际 {AttributeMax}");
        }

        const string killKey = "killExperienceByLevelsAbove";
        if (KillExperienceByLevelsAbove.Count == 0)
        {
            problems.Add($"{where}.{killKey} 至少要写一个数（不比敌人高时乘几）");
        }

        for (var i = 0; i < KillExperienceByLevelsAbove.Count; i++)
        {
            var modifier = KillExperienceByLevelsAbove[i];
            if (modifier is < 0 or > 1 || double.IsNaN(modifier))
            {
                problems.Add($"{where}.{killKey} 第 {i + 1} 个（高 {i} 级）要在 0 到 1 之间，实际 {modifier}");
            }
            else if (i > 0 && modifier > KillExperienceByLevelsAbove[i - 1])
            {
                problems.Add($"{where}.{killKey} 只降不升，高 {i} 级的 {modifier} 比高 {i - 1} 级的 {KillExperienceByLevelsAbove[i - 1]} 大");
            }
        }

        if (StayHomeShare is < 0 or > 1 || double.IsNaN(StayHomeShare))
        {
            problems.Add($"{where}.stayHomeShare 要在 0 到 1 之间，实际 {StayHomeShare}");
        }

        return problems.Count == 0
            ? this
            : throw new InvalidDataException($"{where} 有 {problems.Count} 处不对：\n{string.Join("\n", problems)}");
    }
}
