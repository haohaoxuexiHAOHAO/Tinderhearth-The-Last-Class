using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Combat;

/// <summary>讨伐要读的那几样内容：角色、技能与战斗配置。读完核角色会的技能在不在册、普通攻击是不是恰好一个、技能挂的状态认不认得。</summary>
/// <remarks>
/// 启动时那一次核对与战斗场景走同一处，理由同 <see cref="ItemCatalog"/>：两处各读一份的话，坏掉的那一份要进了战斗才报错，
/// 导出冒烟判不到。对不上的一次全报，一行一处，免得改完一处重跑才看见下一处。
/// </remarks>
public sealed class CombatContent
{
    private CombatContent(
        IReadOnlyDictionary<string, CharacterDefinition> characters,
        IReadOnlyDictionary<string, SkillDefinition> skills,
        CombatConfig config)
    {
        Characters = characters;
        Skills = skills;
        Config = config;
        BasicAttacks =
        [
            .. skills.Values.Where(s => s.IsBasicAttack).OrderBy(s => s.BasicAttackOrder).ThenBy(s => s.Id, StringComparer.Ordinal),
        ];
    }

    /// <summary>全部角色定义，按标识取。</summary>
    public IReadOnlyDictionary<string, CharacterDefinition> Characters { get; }

    /// <summary>全部技能定义，按标识取。</summary>
    public IReadOnlyDictionary<string, SkillDefinition> Skills { get; }

    /// <summary>战斗那一份配置。</summary>
    public CombatConfig Config { get; }

    /// <summary>
    /// 角色、技能与讨伐认得的那几个状态要在文本表里有的那几条：状态有名字，也有技能说明里写它做什么的那一句；
    /// 「屏障」与天气、白天黑夜只有名字（<see cref="CombatStatusIds.Barrier"/>、<see cref="CombatStatusIds.Ambient"/>）。
    /// </summary>
    public IReadOnlyList<string> TextKeys =>
    [
        .. Characters.Values.OrderBy(c => c.Id, StringComparer.Ordinal).Select(c => c.DisplayNameKey),
        .. Skills.Values.OrderBy(s => s.Id, StringComparer.Ordinal).SelectMany(s => s.TextKeys),
        .. CombatStatusIds.Known
            .Order(StringComparer.Ordinal)
            .SelectMany(id => (string[])[CombatStatusIds.NameKeyOf(id), CombatStatusIds.EffectKeyOf(id)]),
        CombatStatusIds.NameKeyOf(CombatStatusIds.Barrier),
        CombatStatusIds.NameKeyOf(CombatStatusIds.Commanded),
        CombatStatusIds.EffectKeyOf(CombatStatusIds.Commanded),
        .. CombatStatusIds.Ambient.Order(StringComparer.Ordinal).Select(CombatStatusIds.NameKeyOf),
    ];

    /// <summary>从内容目录里读角色、技能与战斗配置，再核引用。</summary>
    public static CombatContent Load(ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var characters = catalog.ResolveById(
            CharacterDefinition.ContentDirectory, e => CharacterDefinition.Parse(e.Text, e.RelativePath), c => c.Id);
        var skills = catalog.ResolveById(
            SkillDefinition.ContentDirectory, e => SkillDefinition.Parse(e.Text, e.RelativePath), s => s.Id);
        return Build(characters, skills, CombatConfig.Load(catalog));
    }

    /// <summary>
    /// 核我方与主角必备的技能在册、不是普通攻击、没写两遍，防御不耗 MP，指挥对得上它做的事；每个角色会的技能都在册、没写两遍、普通攻击恰好一个；
    /// 每个技能给自己挂的、给对方挂的状态讨伐时认得；按层数算的状态在配置里都写了最多叠几层。对不上的一次全报。
    /// </summary>
    /// <remarks>
    /// 角色定义上写必备的那几个不算错：敌人只会自己角色定义上写的，要防御就得写上；同一份角色站到我方时，写了的不再排一遍
    /// （<see cref="OtherSkillsOf"/>）。谁站哪一边看那一间屋的站位，这里不知道。
    /// </remarks>
    public static CombatContent Build(
        IReadOnlyDictionary<string, CharacterDefinition> characters,
        IReadOnlyDictionary<string, SkillDefinition> skills,
        CombatConfig config)
    {
        ArgumentNullException.ThrowIfNull(characters);
        ArgumentNullException.ThrowIfNull(skills);
        ArgumentNullException.ThrowIfNull(config);

        var problems = new List<string>();
        var essentials = config.AllySkills.All;
        var protagonists = config.ProtagonistSkills.All;
        foreach (var (ids, who) in (ValueTuple<IReadOnlyList<string>, string>[])[(essentials, "我方"), (protagonists, "主角")])
        {
            foreach (var id in ids.Distinct(StringComparer.Ordinal))
            {
                if (!skills.TryGetValue(id, out var skill))
                {
                    problems.Add($"{CombatConfig.ContentPath} 里{who}必备的技能「{id}」不在 {SkillDefinition.ContentDirectory}/ 里");
                }
                else if (skill.IsBasicAttack)
                {
                    problems.Add($"{who}必备的技能「{id}」是普通攻击：普通攻击每人各写一个，写在角色定义上");
                }
            }
        }

        foreach (var twice in essentials.GroupBy(id => id, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            problems.Add($"{CombatConfig.ContentPath} 的 allySkills 里「{twice.Key}」写了 {twice.Count()} 遍：每一格指一个不同的技能");
        }

        // 主角也站在我方，两边都写了的那一个在他的技能栏上只排一遍，另一格就白写了。
        foreach (var both in protagonists.Intersect(essentials, StringComparer.Ordinal))
        {
            problems.Add($"{CombatConfig.ContentPath} 里「{both}」在 allySkills 与 protagonistSkills 里都写了：主角也站在我方，写一处就够");
        }

        problems.AddRange(ProblemsWithCommand(skills, config.ProtagonistSkills.Command));

        // 普通攻击与防御不耗 MP（工作区根 desc/技能.md 的「基础技能」）：普通攻击那一半在每个技能自己的载入里判，
        // 哪一个是防御只有这份配置知道，所以这一半在这里判。
        if (skills.TryGetValue(config.AllySkills.Defend, out var defend) && defend.MpCost != 0)
        {
            problems.Add($"我方必备的防御「{defend.Id}」写了 {defend.MpCost} 点 MP：防御不耗 MP，mpCost 写 0");
        }

        foreach (var character in characters.Values.OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            problems.AddRange(ProblemsWithSkillsOf(character, skills));
            if (character.Level > config.Growth.MaxLevel)
            {
                problems.Add($"角色 {character.Id} 写的是 {character.Level} 级，{CombatConfig.ContentPath} 里最高只有 {config.Growth.MaxLevel} 级");
            }

            // 每项属性的上限算的是开局写的加上分进去的：开局那一份已经超了，读存档时那一行会被拒，报的却像是点分多了。
            var over = Enum.GetValues<AttributeKind>()
                .Where(kind => character.Attributes.Of(kind) > config.Growth.AttributeMax)
                .ToList();
            if (over.Count > 0)
            {
                problems.Add(
                    $"角色 {character.Id} 的{string.Join("、", over)}超过每项最多 {config.Growth.AttributeMax} 点（{CombatConfig.ContentPath} 的 growth.attributeMax）");
            }
        }

        // 给自己挂的只有一层、到自己下一回合为止的那种；按层数与回合数算的只能挂给对方，写在 targetStatus 上。
        var selfStatuses = CombatStatusIds.Known.Except(CombatStatusIds.Stacking).Order(StringComparer.Ordinal).ToList();
        var stacking = CombatStatusIds.Stacking.Order(StringComparer.Ordinal).ToList();
        foreach (var skill in skills.Values.OrderBy(s => s.Id, StringComparer.Ordinal))
        {
            if (skill.SelfStatusId is { } status && !selfStatuses.Contains(status))
            {
                problems.Add($"技能 {skill.Id} 给自己挂的状态「{status}」讨伐时认不得，现在只认 {string.Join("、", selfStatuses)}");
            }

            if (skill.TargetStatus is { } applied && !stacking.Contains(applied.StatusId))
            {
                problems.Add($"技能 {skill.Id} 给对方挂的状态「{applied.StatusId}」讨伐时认不得，现在只认 {string.Join("、", stacking)}");
            }
        }

        var maxLayers = config.Statuses.MaxLayers;
        problems.AddRange(stacking
            .Where(id => !maxLayers.ContainsKey(id))
            .Select(id => $"{CombatConfig.ContentPath} 的 statuses.maxLayers 没写「{id}」最多叠几层"));
        problems.AddRange(maxLayers.Keys
            .Where(id => !stacking.Contains(id))
            .Order(StringComparer.Ordinal)
            .Select(id => $"{CombatConfig.ContentPath} 的 statuses.maxLayers 写了讨伐认不得的「{id}」，现在只认 {string.Join("、", stacking)}"));

        return problems.Count == 0
            ? new CombatContent(characters, skills, config)
            : throw new InvalidDataException($"讨伐要读的内容有 {problems.Count} 处对不上：\n{string.Join("\n", problems)}");
    }

    /// <summary>我方必备的那几个技能，照技能栏上的先后：防御、标记目标、凝聚屏障、紧急治疗。载入时核过都在册。</summary>
    public IReadOnlyList<SkillDefinition> AllySkills => [.. Config.AllySkills.All.Select(id => Skills[id])];

    /// <summary>主角另外必备的那几个技能，照技能栏上的先后，排在 <see cref="AllySkills"/> 后面。载入时核过都在册。</summary>
    public IReadOnlyList<SkillDefinition> ProtagonistSkills => [.. Config.ProtagonistSkills.All.Select(id => Skills[id])];

    /// <summary>
    /// 指挥那一个技能：主角必备，对一名学生放就接管他这一轮（工作区根 desc/战斗规则.md 的「玩家操作谁」）。
    /// 它做的事只有接管，认它靠战斗配置里那一格，载入时核过它对友方学生一人放、不占回合、别的效果一样都没有。
    /// </summary>
    public SkillDefinition Command => Skills[Config.ProtagonistSkills.Command];

    /// <summary>防御那一个技能：我方人人都有，敌人角色定义上写了才有。</summary>
    public SkillDefinition Defend => Skills[Config.AllySkills.Defend];

    /// <summary>标记目标那一个技能：我方人人都有，敌人角色定义上写了才有。</summary>
    public SkillDefinition MarkTarget => Skills[Config.AllySkills.MarkTarget];

    /// <summary>
    /// 几个兵器攻击技能：数据里标成普通攻击的每一个，照各自写的排第几排，一样的照标识排。主角和学生出征前在准备页上
    /// 从这里挑一个，几个都能挑（工作区根 desc/技能.md 的「基础技能」）。
    /// </summary>
    public IReadOnlyList<SkillDefinition> BasicAttacks { get; }

    /// <summary>这个标识是不是这一份内容里的一个普通攻击。</summary>
    public bool IsBasicAttack(string skillId)
    {
        ArgumentNullException.ThrowIfNull(skillId);
        return Skills.TryGetValue(skillId, out var skill) && skill.IsBasicAttack;
    }

    /// <summary>这个角色开局那一份的面板，照他角色定义上的属性与配置算；分了点的人照 <see cref="PanelOf(CharacterAttributes)"/>。</summary>
    public CombatPanel PanelOf(CharacterDefinition character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return PanelOf(character.Attributes);
    }

    /// <summary>这四项属性换算出来的面板（工作区根 desc/各类公式计算.md 的「属性换算成面板」）。</summary>
    public CombatPanel PanelOf(CharacterAttributes attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        return CombatPanel.From(attributes, Config.Panel);
    }

    /// <summary>这个角色定义上写的那一个兵器攻击。角色要是这一份内容里的，载入时核过恰好一个。</summary>
    public SkillDefinition BasicAttackOf(CharacterDefinition character) => KnownBy(character).Single(s => s.IsBasicAttack);

    /// <summary>
    /// 这个角色站在这一边时，除了兵器攻击还会哪几个，照技能栏上的先后：我方先是必备的那几个（<see cref="AllySkills"/>），
    /// 主角再接上他另外必备的（<see cref="ProtagonistSkills"/>），然后是角色定义上另外写的，必备的写了也不再排一遍；
    /// 敌方只有角色定义上写的，照写的先后。
    /// </summary>
    public IReadOnlyList<SkillDefinition> OtherSkillsOf(CharacterDefinition character, CombatSide side)
    {
        var written = KnownBy(character).Where(s => !s.IsBasicAttack).ToList();
        if (side != CombatSide.Ally)
        {
            return written;
        }

        List<SkillDefinition> essentials =
        [
            .. AllySkills,
            .. character.Id == CharacterDefinition.ProtagonistId ? ProtagonistSkills : [],
        ];
        return [.. essentials, .. written.Where(s => !essentials.Contains(s))];
    }

    /// <summary>
    /// 指挥那一格指的技能对不对得上它做的事：它只接管一名学生，所以对友方学生一人放、不占回合，伤害、治疗、屏障与状态一样都没有；
    /// 对友方学生一人放的技能也只能是它，别的放了什么都不会发生。指挥不在册的那一条上面报过，这里不再报。
    /// </summary>
    /// <remarks>
    /// 不占回合要核，是因为重置不撤掉指挥（工作区根 desc/战斗规则.md 的「占回合的事」）：占回合的话，重置会把那一件还回来，
    /// 指挥了之后还能再出手一次。
    /// </remarks>
    private static IEnumerable<string> ProblemsWithCommand(IReadOnlyDictionary<string, SkillDefinition> skills, string commandId)
    {
        if (skills.TryGetValue(commandId, out var command))
        {
            if (command.Target != SkillTarget.Student)
            {
                yield return $"指挥「{commandId}」要对友方学生一人放，对谁放写 {nameof(SkillTarget.Student)}，实际 {command.Target}";
            }

            if (command.TakesTurn)
            {
                yield return $"指挥「{commandId}」不占回合，takesTurn 写 false：重置不撤掉指挥，占回合的话重置会把那一件还回来";
            }

            if (command.Damage is not null || command.Heal is not null || command.Barrier is not null
                || command.TargetStatus is not null || command.SelfStatusId is not null)
            {
                yield return $"指挥「{commandId}」做的只有接管：伤害、治疗、屏障与状态都写 null";
            }
        }

        foreach (var other in skills.Values
            .Where(s => s.Target == SkillTarget.Student && s.Id != commandId)
            .OrderBy(s => s.Id, StringComparer.Ordinal))
        {
            yield return
                $"技能 {other.Id} 对友方学生一人放，可对友方学生一人放的现在只有指挥（{CombatConfig.ContentPath} 的 protagonistSkills.command）：放了什么都不会发生";
        }
    }

    private IEnumerable<SkillDefinition> KnownBy(CharacterDefinition character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return character.SkillIds.Select(id => Skills[id]);
    }

    private static IEnumerable<string> ProblemsWithSkillsOf(
        CharacterDefinition character, IReadOnlyDictionary<string, SkillDefinition> skills)
    {
        var missing = character.SkillIds.Where(id => !skills.ContainsKey(id)).ToList();
        foreach (var id in missing)
        {
            yield return $"角色 {character.Id} 会的技能「{id}」不在 {SkillDefinition.ContentDirectory}/ 里";
        }

        foreach (var twice in character.SkillIds.GroupBy(id => id, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            yield return $"角色 {character.Id} 会的技能里「{twice.Key}」写了 {twice.Count()} 遍";
        }

        // 有不在册的就判不了哪个是兵器攻击，那一条上面已经报了。
        if (missing.Count > 0)
        {
            yield break;
        }

        var basics = character.SkillIds.Distinct(StringComparer.Ordinal).Where(id => skills[id].IsBasicAttack).ToList();
        if (basics.Count == 0)
        {
            yield return $"角色 {character.Id} 会的技能里没有普通攻击：要写恰好一个兵器攻击，例如 sword_attack";
        }
        else if (basics.Count > 1)
        {
            yield return $"角色 {character.Id} 会的技能里有 {basics.Count} 个普通攻击（{string.Join("、", basics)}）：只许一个";
        }
    }
}
