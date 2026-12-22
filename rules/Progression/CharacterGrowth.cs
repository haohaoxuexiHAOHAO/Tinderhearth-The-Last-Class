namespace Tinderhearth.Rules.Progression;

/// <summary>分属性点为什么分不进去。</summary>
public enum AllocationRefusal
{
    /// <summary>要分的不是正数。</summary>
    NotPositive,

    /// <summary>还没分的属性点不够。</summary>
    NotEnoughPoints,

    /// <summary>分进去之后那一项会超过上限（<see cref="GrowthConfig.AttributeMax"/>）。</summary>
    OverMax,
}

/// <summary>拿到一笔经验之后：现在的样子，升了几级，各给了几点。</summary>
/// <param name="After">拿完之后的样子。</param>
/// <param name="LevelsGained">升了几级，没升是 0。</param>
/// <param name="AttributePointsGained">这一笔给了几点属性点。</param>
/// <param name="CombatTalentPointsGained">这一笔给了几点战斗天赋点。</param>
public sealed record GrowthGain(CharacterGrowth After, int LevelsGained, int AttributePointsGained, int CombatTalentPointsGained);

/// <summary>一个人练到了哪：几级、这一级攒了多少经验、还没分的属性点、分进四项属性的点、还没花的战斗天赋点。</summary>
/// <remarks>
/// 规则在工作区根 desc/角色面板.md 的「等级与点数」：每升 1 级给属性点、每升几级给 1 点战斗天赋点，点数攒着，拖着不分没有惩罚。
/// 分进去的点只能拿洗属性的物品退（设计仓 decisions/ADR-0029-加点之后只能靠稀有物品重置.md），所以这里只有往里分、没有往回退。
/// 战斗天赋点这里只攒，花的那一半归设计仓台账 GP-210。
/// </remarks>
public sealed record CharacterGrowth
{
    /// <summary>几级，从 1 起。</summary>
    public required int Level
    {
        get;
        init => field = value >= 1 ? value : throw new ArgumentOutOfRangeException(nameof(Level), $"等级至少是 1，实际 {value}");
    }

    /// <summary>这一级攒了多少经验，升一级就从这里扣掉那一级要的；到最高一级一直是 0。</summary>
    public required int Experience
    {
        get;
        init => field = NotNegative(value, nameof(Experience));
    }

    /// <summary>还没分的属性点。</summary>
    public required int UnspentAttributePoints
    {
        get;
        init => field = NotNegative(value, nameof(UnspentAttributePoints));
    }

    /// <summary>分进四项属性的点，不含角色定义上开局写的那一份。</summary>
    public required CharacterAttributes Allocated
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(Allocated));
    }

    /// <summary>还没花的战斗天赋点。</summary>
    public required int UnspentCombatTalentPoints
    {
        get;
        init => field = NotNegative(value, nameof(UnspentCombatTalentPoints));
    }

    /// <summary>开局的样子：角色定义上写的那一级，经验从 0 起，一点都还没有。</summary>
    public static CharacterGrowth Start(CharacterDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return new()
        {
            Level = definition.Level,
            Experience = 0,
            UnspentAttributePoints = 0,
            Allocated = CharacterAttributes.Zero,
            UnspentCombatTalentPoints = 0,
        };
    }

    /// <summary>这个人现在的四项属性：角色定义上开局写的加上分进去的。</summary>
    public CharacterAttributes AttributesOn(CharacterDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return definition.Attributes.Plus(Allocated);
    }

    /// <summary>离下一级还差多少经验；已经是最高一级的是 <c>null</c>。</summary>
    public int? ExperienceToNextLevel(GrowthConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return config.ExperienceToNextFrom(Level) is { } needed ? needed - Experience : null;
    }

    /// <summary>
    /// 拿到 <paramref name="experience"/> 点经验之后的样子：够升几级就升几级，每升一级给属性点，升到整数倍那一级给战斗天赋点；
    /// 升到最高一级之后多出来的经验不再记。
    /// </summary>
    public GrowthGain Gain(int experience, GrowthConfig config)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(experience);
        ArgumentNullException.ThrowIfNull(config);
        var (level, banked, attributePoints, talentPoints) = (Level, checked(Experience + experience), 0, 0);
        while (config.ExperienceToNextFrom(level) is { } needed && banked >= needed)
        {
            banked -= needed;
            level++;
            attributePoints = checked(attributePoints + config.AttributePointsPerLevel);
            talentPoints += config.GivesCombatTalentPointAt(level) ? 1 : 0;
        }

        var after = this with
        {
            Level = level,
            Experience = level == config.MaxLevel ? 0 : banked,
            UnspentAttributePoints = checked(UnspentAttributePoints + attributePoints),
            UnspentCombatTalentPoints = checked(UnspentCombatTalentPoints + talentPoints),
        };
        return new GrowthGain(after, level - Level, attributePoints, talentPoints);
    }

    /// <summary>往 <paramref name="kind"/> 那一项分 <paramref name="points"/> 点为什么不行；分得进去是 <c>null</c>。</summary>
    /// <param name="kind">分进哪一项。</param>
    /// <param name="points">分几点。</param>
    /// <param name="definition">这个人的角色定义：开局那一份属性也算进上限。</param>
    /// <param name="config">上限在这里。</param>
    public AllocationRefusal? RefusalToAllocate(AttributeKind kind, int points, CharacterDefinition definition, GrowthConfig config)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(config);
        if (points <= 0)
        {
            return AllocationRefusal.NotPositive;
        }

        if (points > UnspentAttributePoints)
        {
            return AllocationRefusal.NotEnoughPoints;
        }

        return AttributesOn(definition).Of(kind) + (long)points > config.AttributeMax ? AllocationRefusal.OverMax : null;
    }

    /// <summary>往 <paramref name="kind"/> 那一项分 <paramref name="points"/> 点之后的样子。分不进去当场抛，先问 <see cref="RefusalToAllocate"/>。</summary>
    public CharacterGrowth Allocate(AttributeKind kind, int points, CharacterDefinition definition, GrowthConfig config) =>
        RefusalToAllocate(kind, points, definition, config) is { } refusal
            ? throw new InvalidOperationException($"往{kind}分 {points} 点分不进去：{refusal}")
            : this with
            {
                UnspentAttributePoints = UnspentAttributePoints - points,
                Allocated = Allocated.With(kind, Allocated.Of(kind) + points),
            };

    private static int NotNegative(int value, string field) => value >= 0
        ? value
        : throw new ArgumentOutOfRangeException(field, $"{field} 不能是负数，实际 {value}");
}
