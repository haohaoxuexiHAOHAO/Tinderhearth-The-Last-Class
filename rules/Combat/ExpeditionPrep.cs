using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Combat;

/// <summary>准备页上的一个人：还有几点精力、这一趟要花几点、差多少。</summary>
/// <param name="Character">这个人的角色定义。</param>
/// <param name="IsProtagonist">是不是主角：主角钉在第一个、一定去。</param>
/// <param name="EnergyLeft">现在还有几点精力。</param>
/// <param name="EnergyNeeded">这一趟要花几点：按「类型 × 难度」那张表，去了的每个人一样多。</param>
public sealed record PrepMember(CharacterDefinition Character, bool IsProtagonist, int EnergyLeft, int EnergyNeeded)
{
    /// <summary>角色的标识。</summary>
    public string Id => Character.Id;

    /// <summary>精力还差几点；够就是 0。</summary>
    public int Short => Math.Max(0, EnergyNeeded - EnergyLeft);

    /// <summary>付得起这一趟。</summary>
    public bool CanAfford => Short == 0;
}

/// <summary>出得去那一道的一个原因。几种是一个封口的家族，看到哪一种就写哪一句。</summary>
public abstract record DepartRefusal
{
    private DepartRefusal()
    {
    }

    /// <summary>主角的精力不够付这一趟：主角不够就出不了发。</summary>
    /// <param name="Short">差几点。</param>
    public sealed record ProtagonistShort(int Short) : DepartRefusal;

    /// <summary>一名学生都没带：最少是主角加一名学生，没有单人出征。</summary>
    public sealed record NoStudent : DepartRefusal;

    /// <summary>人数不在这一条支持的范围里，主角算在内。</summary>
    /// <param name="Count">现在带了几人。</param>
    /// <param name="Min">这一条最少几人。</param>
    /// <param name="Max">这一条最多几人。</param>
    public sealed record PartySize(int Count, int Min, int Max) : DepartRefusal;
}

/// <summary>出发了的这一趟：手上那一条、带了谁、各带哪一个兵器攻击、几点出发、几点回来、付了多少押金。</summary>
/// <param name="Commission">手上那一条：出发那一刻离开了委托板。</param>
/// <param name="Party">带了谁，照准备页上的先后，主角在第一个：进战斗区域时照这个先后站上我方那几格。</param>
/// <param name="BasicAttacks">
/// 带去的每个人这一趟带的兵器攻击，按角色标识给技能标识：进战斗区域时就是他的普通攻击，一趟里不换。
/// </param>
/// <param name="SetOffAt">几点出发。</param>
/// <param name="BackAt">几点回来：出发的时刻加上这一趟用掉的小时。</param>
/// <param name="DepositCopper">出发那一刻从主角的钱包付的押金，以铜计；无门槛那一条是 0。委托完成时照这个数退回。</param>
public sealed record Expedition(
    PostedCommission Commission,
    IReadOnlyList<string> Party,
    IReadOnlyDictionary<string, string> BasicAttacks,
    ClockTime SetOffAt,
    ClockTime BackAt,
    int DepositCopper);

/// <summary>
/// 准备页：一条委托接下之后挑带谁、每人带哪一个兵器攻击、看清代价。在这里退出就当没接，押金也不付；
/// 点出发那一刻付押金，那一条才离开委托板。
/// </summary>
/// <remarks>
/// 出得去那一道查的是主角在队里、去不掉，至少带一名学生，人数在这一条支持的范围里，带上的人精力够不够（设计仓 design/任务系统.md 的
/// 「接得下与出得去」一节）。精力不够的学生点不上，所以带上的人里只剩主角可能不够。精力在这一页按人查，委托板上不查：
/// 在那里还不知道带谁。押金付不付得起在委托板上那一道查（<see cref="AcceptRefusal.DepositShort"/>），出发那一刻再核一次才付。
///
/// 主角和每个学生各带一个兵器攻击，几个都能挑：默认是他上一趟带的那一个，从没出过征的是角色定义上写的那一个
/// （工作区根 desc/技能.md 的「基础技能」）。出发时记在这一趟上，也记成他上一趟带的。
///
/// 这一页开着时世界停着，所以几点、谁还有几点精力、主角有多少钱在这一页里不会变。挑了谁、换了什么只在这一页里，退出就没了。
/// </remarks>
public sealed class ExpeditionPrep
{
    private readonly WorldState _world;
    private readonly CommissionContent _content;
    private readonly CombatContent _combat;
    private readonly HashSet<string> _picked = new(StringComparer.Ordinal);
    private readonly Dictionary<string, SkillDefinition> _basicAttacks = new(StringComparer.Ordinal);

    /// <summary>为板上这一条开一页准备页：主角钉在第一个，名册里的学生照名册的先后排在后面，一个都还没带，每人带着默认的兵器攻击。</summary>
    /// <param name="posted">接下的那一条。</param>
    /// <param name="world">现在的世界：每个人上一趟带的兵器攻击从它读。</param>
    /// <param name="content">委托模板与配置。</param>
    /// <param name="combat">讨伐要读的角色与技能：页上的每个人都要在里面，能挑的兵器攻击也从它读。</param>
    /// <param name="protagonist">主角。</param>
    /// <param name="students">名册里的学生，照名册的先后。</param>
    /// <param name="energy">精力那一份配置：每人的精力上限从它算。</param>
    public ExpeditionPrep(
        PostedCommission posted,
        WorldState world,
        CommissionContent content,
        CombatContent combat,
        CharacterDefinition protagonist,
        IReadOnlyList<CharacterDefinition> students,
        EnergyConfig energy)
    {
        ArgumentNullException.ThrowIfNull(posted);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(combat);
        ArgumentNullException.ThrowIfNull(protagonist);
        ArgumentNullException.ThrowIfNull(students);
        ArgumentNullException.ThrowIfNull(energy);
        if (students.Any(s => s is null || s.Id == protagonist.Id))
        {
            throw new ArgumentException("学生里有空的一项，或者把主角也算成了学生", nameof(students));
        }

        var unknown = students.Prepend(protagonist).Where(c => !combat.Characters.ContainsKey(c.Id)).Select(c => c.Id).ToList();
        if (unknown.Count > 0)
        {
            throw new ArgumentException($"{string.Join("、", unknown)} 不在讨伐那份内容里：上了准备页的人都要打得了", nameof(combat));
        }

        _world = world;
        _content = content;
        _combat = combat;
        Posted = posted;
        Template = CommissionBoard.TemplateOf(posted, content);
        Hours = content.CostOf(Template).Hours;
        var needed = content.CostOf(Template).Energy;
        Members =
        [
            new PrepMember(protagonist, IsProtagonist: true, world.EnergyLeftOf(protagonist, energy), needed),
            .. students.Select(s => new PrepMember(s, IsProtagonist: false, world.EnergyLeftOf(s, energy), needed)),
        ];
        foreach (var member in Members)
        {
            _basicAttacks[member.Id] = DefaultBasicAttackOf(member.Character, world, combat);
        }
    }

    /// <summary>接下的那一条。</summary>
    public PostedCommission Posted { get; }

    /// <summary>那一条的模板。</summary>
    public CommissionTemplate Template { get; }

    /// <summary>这一趟用掉几小时。</summary>
    public int Hours { get; }

    /// <summary>页上的每一个人：主角在第一个，学生照名册的先后。</summary>
    public IReadOnlyList<PrepMember> Members { get; }

    /// <summary>几点回来：现在的时刻加上这一趟用掉的小时。</summary>
    public ClockTime BackAt => _world.Time.PlusHours(Hours);

    /// <summary>这个人带上了没有。主角一直带着。</summary>
    public bool IsPicked(PrepMember member)
    {
        ArgumentNullException.ThrowIfNull(member);
        return member.IsProtagonist || _picked.Contains(member.Id);
    }

    /// <summary>带上了的人，照页上的先后，主角在第一个。</summary>
    public IReadOnlyList<PrepMember> Party => [.. Members.Where(IsPicked)];

    /// <summary>点一个人：没带的带上，带了的放下。主角去不掉、精力不够的点不上，这两种交回 <c>false</c>，什么都不变。</summary>
    public bool Toggle(PrepMember member)
    {
        RequireOnPage(member);
        if (member.IsProtagonist)
        {
            return false;
        }

        if (_picked.Remove(member.Id))
        {
            return true;
        }

        return member.CanAfford && _picked.Add(member.Id);
    }

    /// <summary>能挑的兵器攻击：讨伐那份内容里的每一个普通攻击，照各自写的排第几排（<see cref="CombatContent.BasicAttacks"/>）。</summary>
    public IReadOnlyList<SkillDefinition> BasicAttacks => _combat.BasicAttacks;

    /// <summary>这个人这一趟带的兵器攻击。</summary>
    public SkillDefinition BasicAttackOf(PrepMember member)
    {
        RequireOnPage(member);
        return _basicAttacks[member.Id];
    }

    /// <summary>
    /// 给这个人换一个兵器攻击，只在这一趟里算。精力不够的人这一趟去不了，换不了，交回 <c>false</c>，什么都不变。
    /// 换的不是普通攻击就抛。
    /// </summary>
    /// <remarks>还没带上的学生也换得了：带上他时带的就是换上的那一个。</remarks>
    public bool ChooseBasicAttack(PrepMember member, SkillDefinition basicAttack)
    {
        RequireOnPage(member);
        ArgumentNullException.ThrowIfNull(basicAttack);
        if (!_combat.IsBasicAttack(basicAttack.Id))
        {
            throw new ArgumentException($"「{basicAttack.Id}」不是讨伐那份内容里的普通攻击：准备页上只挑兵器攻击", nameof(basicAttack));
        }

        if (!member.CanAfford)
        {
            return false;
        }

        _basicAttacks[member.Id] = _combat.Skills[basicAttack.Id];
        return true;
    }

    /// <summary>出得去那一道：现在点出发会被拒的原因，空的就是出得去。先后照表：主角的精力、带没带学生、人数。</summary>
    public IReadOnlyList<DepartRefusal> Refusals
    {
        get
        {
            var refusals = new List<DepartRefusal>();
            if (Members[0].Short > 0)
            {
                refusals.Add(new DepartRefusal.ProtagonistShort(Members[0].Short));
            }

            var party = Party;
            if (party.Count == 1)
            {
                refusals.Add(new DepartRefusal.NoStudent());
            }
            else if (party.Count < Template.MinParty || party.Count > Template.MaxParty)
            {
                refusals.Add(new DepartRefusal.PartySize(party.Count, Template.MinParty, Template.MaxParty));
            }

            return refusals;
        }
    }

    /// <summary>
    /// 出发：从主角的钱包付押金，那一条离开委托板，记下今天出过征与带去的每个人带的兵器攻击，这一趟变成手上那一趟，交回它。
    /// 出不了发、或者这一条已经接不下了（押金付不起也是一种）就抛，世界一点不动。之后在这一页上再换什么，都不碰交出去的这一趟。
    /// </summary>
    public Expedition Depart()
    {
        if (Refusals.Count > 0)
        {
            throw new InvalidOperationException($"出不了发：{string.Join("、", Refusals)}");
        }

        var acceptance = CommissionAcceptance.RefusalsFor(Posted, _world, _content);
        if (acceptance.Count > 0)
        {
            throw new InvalidOperationException($"「{Posted.TemplateId}」那一条已经接不下了：{string.Join("、", acceptance)}");
        }

        var deposit = _content.DepositOf(Template);
        var party = Party;
        var trip = new Expedition(
            Posted,
            [.. party.Select(m => m.Id)],
            party.ToDictionary(m => m.Id, m => _basicAttacks[m.Id].Id, StringComparer.Ordinal),
            _world.Time,
            BackAt,
            deposit);
        _world.Commissions.Take(Posted);

        // 接得下那一道刚核过钱包付得起，这一页开着时世界停着，钱不会变，所以这一下付得出。
        if (!_world.Wallet.TrySpend(deposit))
        {
            throw new InvalidOperationException(
                $"「{Posted.TemplateId}」的押金 {deposit} 铜付不起 —— 接得下那一道刚核过，这里不该变");
        }

        _world.RecordDeparture(trip);
        return trip;
    }

    /// <summary>这个人默认带的兵器攻击：他上一趟带的那一个，从没出过征的是角色定义上写的那一个。</summary>
    /// <remarks>读档时核过存档里记的都是在册的普通攻击（<see cref="LoadoutShard"/>），这里对不上是交进来的世界与内容不是一份。</remarks>
    private static SkillDefinition DefaultBasicAttackOf(CharacterDefinition character, WorldState world, CombatContent combat)
    {
        if (!world.LastBasicAttacks.TryGetValue(character.Id, out var last))
        {
            return combat.BasicAttackOf(character);
        }

        return combat.IsBasicAttack(last)
            ? combat.Skills[last]
            : throw new ArgumentException(
                $"世界里记的「{character.Id}」上一趟带的「{last}」不是讨伐那份内容里的普通攻击", nameof(world));
    }

    private void RequireOnPage(PrepMember member)
    {
        ArgumentNullException.ThrowIfNull(member);
        if (!Members.Contains(member))
        {
            throw new ArgumentException($"「{member.Id}」不在这一页上", nameof(member));
        }
    }
}
