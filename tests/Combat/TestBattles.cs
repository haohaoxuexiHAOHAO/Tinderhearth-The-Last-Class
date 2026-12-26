using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Progression;
using Xunit.Sdk;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>测试用的一场讨伐：一间没有墙的屋，几个人站好，敏捷、行动力、面板、技能与随机数按用例给。</summary>
/// <remarks>
/// 角色、技能与配置都写在这里，不读工程里那一份：那里的数是占位、会改，用例要的是自己定死的数。
/// 讨伐的用例都从这里开打，各处不各抄一份。
/// </remarks>
internal static class TestBattles
{
    /// <summary>走一格 1 点，贴着敌人那一步多 1 点。</summary>
    public static readonly MovementConfig Costs = new() { StepCost = 1, ExtraBesideEnemy = 1 };

    /// <summary>命中几率限制在 5%–95%；挨着时闪避乘 0.5，隔 2 格乘 0.75，隔 3 格及以上乘 1。</summary>
    public static readonly HitConfig Hit = new() { MinChance = 0.05, MaxChance = 0.95, DodgeByDistance = [0.5, 0.75, 1.0] };

    /// <summary>K 为 60，「格挡」让受到的伤害少一半。</summary>
    public static readonly DamageConfig Damage = new() { DefenseK = 60, BlockReduction = 0.5 };

    /// <summary>
    /// 普通攻击：斩击、占回合、只打挨着的那一个对面的人、冷却 1、物理、打一下、不穿透也不无视防御；式子只有常数 1，不看属性。
    /// 兵器是剑，准备页上排第一。
    /// </summary>
    public static readonly SkillDefinition BasicAttack = new()
    {
        Id = "basic_attack",
        NameKey = "skill.basic_attack.name",
        DescriptionKey = "skill.basic_attack.description",
        IsBasicAttack = true,
        BasicAttackOrder = 1,
        NatureId = "slash",
        SeriesId = null,
        TakesTurn = true,
        Target = SkillTarget.Enemy,
        Range = 1,
        Area = SkillArea.Single,
        Cooldown = 1,
        MpCost = 0,
        Damage = Hits(1),
        Heal = null,
        Barrier = null,
        SelfStatusId = null,
        TargetStatus = null,
        WeaponKind = "sword",
    };

    /// <summary>防御：占回合、对自己放、冷却 1，给自己挂「格挡」。</summary>
    public static readonly SkillDefinition Defend = new()
    {
        Id = "defend",
        NameKey = "skill.defend.name",
        DescriptionKey = "skill.defend.description",
        IsBasicAttack = false,
        BasicAttackOrder = null,
        NatureId = null,
        SeriesId = null,
        TakesTurn = true,
        Target = SkillTarget.Self,
        Range = 0,
        Area = SkillArea.Single,
        Cooldown = 1,
        MpCost = 0,
        Damage = null,
        Heal = null,
        Barrier = null,
        SelfStatusId = CombatStatusIds.Block,
        TargetStatus = null,
        WeaponKind = null,
    };

    /// <summary>
    /// 标记目标：占回合、对 5 格以内一个对面的人放、冷却 3、花 5 点 MP，必中，给他挂 1 层「标记」持续 3 回合，每层闪避率降 0.1。
    /// 我方必备。
    /// </summary>
    public static readonly SkillDefinition MarkTarget = new()
    {
        Id = "mark_target",
        NameKey = "skill.mark_target.name",
        DescriptionKey = "skill.mark_target.description",
        IsBasicAttack = false,
        BasicAttackOrder = null,
        NatureId = null,
        SeriesId = null,
        TakesTurn = true,
        Target = SkillTarget.Enemy,
        Range = 5,
        Area = SkillArea.Single,
        Cooldown = 3,
        MpCost = 5,
        Damage = null,
        Heal = null,
        Barrier = null,
        SelfStatusId = null,
        TargetStatus = Marks(),
        WeaponKind = null,
    };

    /// <summary>
    /// 凝聚屏障：占回合、对自己或 3 格以内的自己人放、冷却 3、花 20 点 MP，给他挂能挡「10 + 体质 × 100%」点的「屏障」。我方必备。
    /// 面板不给 MP 时上限只有 1 点，放不起：别的用例里没人操作的学生不会去放它。
    /// </summary>
    public static readonly SkillDefinition CondenseBarrier = new()
    {
        Id = "condense_barrier",
        NameKey = "skill.condense_barrier.name",
        DescriptionKey = "skill.condense_barrier.description",
        IsBasicAttack = false,
        BasicAttackOrder = null,
        NatureId = null,
        SeriesId = null,
        TakesTurn = true,
        Target = SkillTarget.Ally,
        Range = 3,
        Area = SkillArea.Single,
        Cooldown = 3,
        MpCost = 20,
        Damage = null,
        Heal = null,
        Barrier = new SkillBarrier
        {
            Base = 10,
            Terms = [new DamageTerm { Attribute = AttributeKind.Constitution, Of = AttributeOf.Caster, Coefficient = 1 }],
        },
        SelfStatusId = null,
        TargetStatus = null,
        WeaponKind = null,
    };

    /// <summary>
    /// 紧急治疗：占回合、对自己或 3 格以内的自己人放、冷却 3、花 20 点 MP，回他 HP 上限的 25%、MP 上限的 10%。我方必备。
    /// 面板不给 MP 时放不起，理由同 <see cref="CondenseBarrier"/>。
    /// </summary>
    public static readonly SkillDefinition EmergencyTreatment = new()
    {
        Id = "emergency_treatment",
        NameKey = "skill.emergency_treatment.name",
        DescriptionKey = "skill.emergency_treatment.description",
        IsBasicAttack = false,
        BasicAttackOrder = null,
        NatureId = null,
        SeriesId = null,
        TakesTurn = true,
        Target = SkillTarget.Ally,
        Range = 3,
        Area = SkillArea.Single,
        Cooldown = 3,
        MpCost = 20,
        Damage = null,
        Heal = new SkillHeal { HpRatio = 0.25, MpRatio = 0.1 },
        Barrier = null,
        SelfStatusId = null,
        TargetStatus = null,
        WeaponKind = null,
    };

    /// <summary>指挥：不占回合、对友方学生一人放、距离不限、冷却 1、不耗 MP，做的只有接管。主角必备。</summary>
    public static readonly SkillDefinition Command = new()
    {
        Id = "command",
        NameKey = "skill.command.name",
        DescriptionKey = "skill.command.description",
        IsBasicAttack = false,
        BasicAttackOrder = null,
        NatureId = null,
        SeriesId = null,
        TakesTurn = false,
        Target = SkillTarget.Student,
        Range = null,
        Area = SkillArea.Single,
        Cooldown = 1,
        MpCost = 0,
        Damage = null,
        Heal = null,
        Barrier = null,
        SelfStatusId = null,
        TargetStatus = null,
        WeaponKind = null,
    };

    /// <summary>
    /// 叠加的折算比例 0.9，「标记」与掉血那四种最多叠 999 层：照 desc 的起步值与上限。被麻痹电到的几率 0.3，
    /// 掷出的数小于它就电到。
    /// </summary>
    public static readonly StatusConfig Statuses = new()
    {
        StackRatio = 0.9,
        MaxLayers = new Dictionary<string, int>
        {
            [CombatStatusIds.Marked] = 999,
            [CombatStatusIds.Burn] = 999,
            [CombatStatusIds.Bleed] = 999,
            [CombatStatusIds.Poison] = 999,
            [CombatStatusIds.Paralysis] = 999,
        },
        ParalysisChance = 0.3,
    };

    /// <summary>开打时挂着的一条：挂哪个、几层、几回合、每层的数；不给就是 1 层、10 回合、每层 4 点。</summary>
    public static StatusApplication Holding(string statusId, int layers = 1, int turns = 10, double perLayer = 4) =>
        new() { StatusId = statusId, Layers = layers, Turns = turns, PerLayer = perLayer };

    /// <summary>挂几层「标记」、持续几回合、每层闪避率降多少；不给就是 1 层、3 回合、0.1。</summary>
    public static StatusApplication Marks(int layers = 1, int turns = 3, double perLayer = 0.1) =>
        new() { StatusId = CombatStatusIds.Marked, Layers = layers, Turns = turns, PerLayer = perLayer };

    /// <summary>
    /// 只有常数、不看属性的一份伤害：这个技能每一下的伤害就是给的数，之后照常过攻击、防御、暴击与「格挡」。
    /// 不给的话打一下、不穿透、不无视防御。
    /// </summary>
    public static SkillDamage Hits(
        double amount, DamageKind kind = DamageKind.Physical, int penetration = 0, int times = 1, double defenseIgnored = 0) =>
        new()
        {
            Kind = kind,
            Base = amount,
            Terms = [],
            DefenseIgnored = defenseIgnored,
            Penetration = penetration,
            Hits = times,
        };

    /// <summary>普通攻击换成这个技能的伤害是给的数的那一份，其余照 <see cref="BasicAttack"/>。</summary>
    public static SkillDefinition BasicAttackDealing(double amount) => BasicAttack with { Damage = Hits(amount) };

    /// <summary>
    /// 一份角色定义：敏捷与行动力按用例给，其余照 <see cref="TestCharacters"/>；会的是上面的普通攻击、防御与标记目标，
    /// 跟工程里的占位敌人一样写上防御与标记目标，所以站到敌方也会防御。站到我方时另带凝聚屏障与紧急治疗。
    /// </summary>
    public static CharacterDefinition Character(string id, int agility = 5, int actionPoints = 5)
    {
        var definition = CharacterDefinition.Parse(TestCharacters.Json(id, $"character.{id}.name"), "测试");
        return definition with
        {
            Attributes = definition.Attributes with { Agility = agility },
            ActionPoints = actionPoints,
            SkillIds = [BasicAttack.Id, Defend.Id, MarkTarget.Id],
        };
    }

    /// <summary>width × height 的一间屋，照给的先后摆站位，开打。</summary>
    /// <param name="roll">随机源；不给的话这一场一掷骰就让用例失败。</param>
    /// <param name="config">战斗配置；不给的话面板每一项都是 1，走路、命中与伤害照上面那几份。</param>
    /// <param name="skills">换掉同标识的那几个技能，比如把防御的冷却改成 2。</param>
    /// <param name="walls">哪几格是墙；不给就一格墙都没有。</param>
    /// <param name="entrance">入口那一格：给了就是出征进的战斗区域，要同时给要清的目标；不给就是讨伐那一间屋。</param>
    /// <param name="targets">要清的目标开打时站在哪几格：站在这几格上的敌人就是目标。</param>
    /// <param name="growth">每个人练到了哪；不给的话谁都在角色定义上写的那一级。</param>
    /// <param name="holding">开打时谁身上挂着什么，按站的那一格给；不给就谁都没挂。</param>
    /// <param name="loot">打死敌人掉的东西进谁的背包；不给就是讨伐那一间屋，打死敌人不掉东西、也不掷。</param>
    public static Battle Start(
        int width,
        int height,
        (CharacterDefinition Character, CombatSide Side, GridCell Cell)[] positions,
        Func<double>? roll = null,
        CombatConfig? config = null,
        IEnumerable<SkillDefinition>? skills = null,
        IReadOnlyCollection<GridCell>? walls = null,
        GridCell? entrance = null,
        IReadOnlyCollection<GridCell>? targets = null,
        PartyGrowth? growth = null,
        IReadOnlyDictionary<GridCell, StatusApplication[]>? holding = null,
        BattleLoot? loot = null)
    {
        Dictionary<string, CharacterDefinition> characters = positions.Select(p => p.Character).DistinctBy(c => c.Id).ToDictionary(c => c.Id);
        var room = BattleRoom.Create(
            Floor(width, height).Except(walls ?? []),
            walls ?? [],
            positions.Select(p => new StartingPosition(
                p.Cell, p.Character.Id, p.Side, targets?.Contains(p.Cell) ?? false, Statuses: holding?.GetValueOrDefault(p.Cell))),
            characters,
            entrance);
        return Battle.Start(room, Content(characters, config, skills), roll ?? NoRolls, growth ?? new PartyGrowth(), loot);
    }

    /// <summary>width × height 的地面：第 0 到 width − 1 列，第 0 到 height − 1 行。</summary>
    public static IReadOnlyList<GridCell> Floor(int width, int height) =>
        [.. Enumerable.Range(0, width).SelectMany(x => Enumerable.Range(0, height).Select(y => new GridCell(x, y)))];

    /// <summary>
    /// 讨伐那份内容：给的这几个角色，加上普通攻击、我方必备的那四个与主角必备的指挥（可以换掉）和配置（不给就用 <see cref="Config"/>）。
    /// </summary>
    public static CombatContent Content(
        IReadOnlyDictionary<string, CharacterDefinition> characters,
        CombatConfig? config = null,
        IEnumerable<SkillDefinition>? skills = null)
    {
        var all = new Dictionary<string, SkillDefinition>
        {
            [BasicAttack.Id] = BasicAttack,
            [Defend.Id] = Defend,
            [MarkTarget.Id] = MarkTarget,
            [CondenseBarrier.Id] = CondenseBarrier,
            [EmergencyTreatment.Id] = EmergencyTreatment,
            [Command.Id] = Command,
        };
        foreach (var skill in skills ?? [])
        {
            all[skill.Id] = skill;
        }

        return CombatContent.Build(characters, all, config ?? Config());
    }

    /// <summary>HP 低于上限的 30% 算过低：照工程里那一份的起步值。</summary>
    public static readonly AiConfig Ai = new() { LowHpRatio = 0.3 };

    /// <summary>
    /// 一份战斗配置：面板不给就每一项都是 1；走路、命中、伤害、状态怎么叠与 AI 的线不给就照上面那几份；
    /// 我方必备的是上面那四个，主角另外必备指挥。
    /// </summary>
    public static CombatConfig Config(
        CombatPanelConfig? panel = null,
        HitConfig? hit = null,
        DamageConfig? damage = null,
        StatusConfig? statuses = null,
        AiConfig? ai = null) => new()
    {
        Panel = panel ?? FlatPanel(),
        Movement = Costs,
        Hit = hit ?? Hit,
        Damage = damage ?? Damage,
        AllySkills = new AllySkillsConfig
        {
            Defend = Defend.Id,
            MarkTarget = MarkTarget.Id,
            CondenseBarrier = CondenseBarrier.Id,
            EmergencyTreatment = EmergencyTreatment.Id,
        },
        ProtagonistSkills = new ProtagonistSkillsConfig { Command = Command.Id },
        Ai = ai ?? Ai,
        Statuses = statuses ?? Statuses,
        Growth = Growth,
    };

    /// <summary>
    /// 升级：最高 5 级，每一级要 100 经验，每升 1 级 2 点属性点、每升 2 级 1 点战斗天赋点，每项最多 20 点；
    /// 击杀经验不比敌人高拿满、高 1 级拿一半、高 2 级以上拿 0；没出战的学生补平均的一半。
    /// </summary>
    public static readonly GrowthConfig Growth = new()
    {
        MaxLevel = 5,
        ExperienceToNext = [100, 100, 100, 100],
        AttributePointsPerLevel = 2,
        CombatTalentPointEveryLevels = 2,
        AttributeMax = 20,
        KillExperienceByLevelsAbove = [1, 0.5],
        StayHomeShare = 0.5,
    };

    /// <summary>
    /// 不看属性的面板：每一项都是给定的数，物理与魔法同一个数。攻击不在配置里，都是 100%。自然恢复不给就是 0：
    /// 自己的回合开始时回不回血只在要看它的用例里给，别的用例打掉多少就是多少。
    /// </summary>
    public static CombatPanelConfig FlatPanel(
        double hp = 1,
        double defense = 1,
        double hitRate = 1,
        double dodgeRate = 1,
        double critChance = 1,
        double critMultiplier = 1,
        double mp = 1,
        double hpRegen = 0,
        double mpRegen = 0)
    {
        static PanelConversion Flat(double value) => new() { Base = value, PerPoint = 0 };
        return new CombatPanelConfig
        {
            HpMax = Flat(hp),
            MpMax = Flat(mp),
            HpRegen = Flat(hpRegen),
            MpRegen = Flat(mpRegen),
            PhysicalDefense = Flat(defense),
            MagicDefense = Flat(defense),
            ToughnessMax = Flat(1),
            HitRate = Flat(hitRate),
            DodgeRate = Flat(dodgeRate),
            PhysicalCritChance = Flat(critChance),
            MagicCritChance = Flat(critChance),
            PhysicalCritMultiplier = Flat(critMultiplier),
            MagicCritMultiplier = Flat(critMultiplier),
        };
    }

    /// <summary>轮到的烬对这名学生用指挥，接管他这一轮；放不出来就让用例失败，并写明为什么。</summary>
    public static void CommandOn(Battle battle, Combatant student)
    {
        var use = battle.UseSkill(battle.Current.Skills.Single(s => s.Id == Command.Id), student);
        if (!use.Used)
        {
            throw new XunitException($"烬对 {student} 用指挥被拒：{use.Refusal}");
        }
    }

    /// <summary>照给的先后一个一个吐的随机数；吐完了还要就让用例失败。</summary>
    public static Func<double> Rolls(params double[] values)
    {
        var queue = new Queue<double>(values);
        return () => queue.TryDequeue(out var value) ? value : throw new XunitException("随机数用完了：这一场掷骰的次数比用例给的多");
    }

    /// <summary>一个数都不给的随机源：这一场一掷骰就让用例失败。</summary>
    public static Func<double> NoRolls { get; } = () => throw new XunitException("这一场不该掷骰");
}
