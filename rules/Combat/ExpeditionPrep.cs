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

/// <summary>出发了的这一趟：手上那一条、带了谁、几点出发、几点回来。</summary>
/// <param name="Commission">手上那一条：出发那一刻离开了委托板。</param>
/// <param name="Party">带了谁，照准备页上的先后，主角在第一个：进战斗区域时照这个先后站上我方那几格。</param>
/// <param name="SetOffAt">几点出发。</param>
/// <param name="BackAt">几点回来：出发的时刻加上这一趟用掉的小时。</param>
public sealed record Expedition(PostedCommission Commission, IReadOnlyList<string> Party, ClockTime SetOffAt, ClockTime BackAt);

/// <summary>准备页：一条委托接下之后挑带谁、看清代价。在这里退出就当没接；点出发那一刻那一条才离开委托板。</summary>
/// <remarks>
/// 出得去那一道查的是主角在队里、去不掉，至少带一名学生，人数在这一条支持的范围里，带上的人精力够不够（设计仓 design/任务系统.md 的
/// 「接得下与出得去是两道检查」一节）。精力不够的学生点不上，所以带上的人里只剩主角可能不够。精力在这一页按人查，委托板上不查：
/// 在那里还不知道带谁。押金在出发那一刻付，钱包还没有，归设计仓台账 GP-178。
///
/// 这一页开着时世界停着，所以几点、谁还有几点精力在这一页里不会变。挑了谁只在这一页里，退出就没了。
/// </remarks>
public sealed class ExpeditionPrep
{
    private readonly WorldState _world;
    private readonly CommissionContent _content;
    private readonly HashSet<string> _picked = new(StringComparer.Ordinal);

    /// <summary>为板上这一条开一页准备页：主角钉在第一个，名册里的学生照名册的先后排在后面，一个都还没带。</summary>
    /// <param name="posted">接下的那一条。</param>
    /// <param name="world">现在的世界。</param>
    /// <param name="content">委托模板与配置。</param>
    /// <param name="protagonist">主角。</param>
    /// <param name="students">名册里的学生，照名册的先后。</param>
    /// <param name="energy">精力那一份配置：每人的精力上限从它算。</param>
    public ExpeditionPrep(
        PostedCommission posted,
        WorldState world,
        CommissionContent content,
        CharacterDefinition protagonist,
        IReadOnlyList<CharacterDefinition> students,
        EnergyConfig energy)
    {
        ArgumentNullException.ThrowIfNull(posted);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(protagonist);
        ArgumentNullException.ThrowIfNull(students);
        ArgumentNullException.ThrowIfNull(energy);
        if (students.Any(s => s is null || s.Id == protagonist.Id))
        {
            throw new ArgumentException("学生里有空的一项，或者把主角也算成了学生", nameof(students));
        }

        _world = world;
        _content = content;
        Posted = posted;
        Template = CommissionBoard.TemplateOf(posted, content);
        Hours = content.CostOf(Template).Hours;
        var needed = content.CostOf(Template).Energy;
        Members =
        [
            new PrepMember(protagonist, IsProtagonist: true, world.EnergyLeftOf(protagonist, energy), needed),
            .. students.Select(s => new PrepMember(s, IsProtagonist: false, world.EnergyLeftOf(s, energy), needed)),
        ];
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
        ArgumentNullException.ThrowIfNull(member);
        if (!Members.Contains(member))
        {
            throw new ArgumentException($"「{member.Id}」不在这一页上", nameof(member));
        }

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
    /// 出发：那一条离开委托板，记下今天出过征，这一趟变成手上那一趟，交回它。出不了发、或者这一条已经接不下了就抛，世界一点不动。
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

        var trip = new Expedition(Posted, [.. Party.Select(m => m.Id)], _world.Time, BackAt);
        _world.Commissions.Take(Posted);
        _world.RecordDeparture(trip);
        return trip;
    }
}
