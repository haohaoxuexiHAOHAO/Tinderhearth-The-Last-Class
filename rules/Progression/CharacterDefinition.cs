using Tinderhearth.Rules.Foundation.Content;

namespace Tinderhearth.Rules.Progression;

/// <summary>
/// 一个角色的定义，来自数据文件而不是代码。主角、学生与敌人都是它，一份文件一个角色。
/// </summary>
/// <remarks>
/// 全部内容一律数据外置，是 mod 与 DLC 的公共地基，角色是其中第一项（设计仓 README.md 的
/// 「mod 的扩展边界」与「发行与平台」）。
///
/// 注意 <see cref="DisplayNameKey"/> 是键不是名字：角色的显示名走文本表，所以数据外置与文本
/// 外置这两条预留在这里是同一件事的两半。谁往这里塞一个中文名字面量，就等于同时破了两条。
///
/// 讨伐要的那几格是四项属性、行动力、会哪几个技能、战斗智慧与掉落，面板怎么从属性算在 <see cref="Combat.CombatPanel"/>。
/// 敌我不在定义上，是站位那一侧的事：同一个角色可以这一场在对面、那一场是帮手。
///
/// 除了标识，每一格都用 <c>required</c>，缺了载入被拒，理由同 <see cref="ItemDefinition"/>。标识照旧在 <see cref="Parse"/>
/// 里核：没写与写法不对走同一条报错，那一条要指出取法在哪。
/// </remarks>
public sealed record CharacterDefinition
{
    public const string ContentDirectory = "characters";

    /// <summary>主角烬的标识。玩家给主角起的假名只改显示名，不改它（工作区根 desc/经营规则.md 的「开局」）。</summary>
    public const string ProtagonistId = "jin";

    /// <summary>稳定标识：存档、站位与名册都按它引用。没写时是空串，由 <see cref="Parse"/> 拒掉。</summary>
    public string Id { get; init; } = "";

    /// <summary>显示名在文本表里的键。</summary>
    public required string DisplayNameKey
    {
        get;
        init => field = NonEmpty(value, nameof(DisplayNameKey));
    }

    /// <summary>
    /// 出生特质的标识列表。条数没有上限，限制靠互斥组（同一组最多一条），具体校验归特质系统。
    /// </summary>
    public required IReadOnlyList<string> TraitIds
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(TraitIds), "角色定义的 TraitIds 不得为 null，没有就写 []");
    }

    /// <summary>四项属性。</summary>
    public required CharacterAttributes Attributes
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(Attributes), "角色定义的 Attributes 不得为 null");
    }

    /// <summary>行动力起步值：每回合回满到这个数（工作区根 desc/角色面板.md 的「面板上的每一项」）。</summary>
    public required int ActionPoints
    {
        get;
        init => field = value > 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(ActionPoints), $"角色定义的 ActionPoints 必须为正，实际 {value}");
    }

    /// <summary>
    /// 他开局会的技能，每一项指一份技能定义：恰好一个兵器攻击（普通攻击），别的是他另外会的。我方必备的那几个
    /// （<see cref="Combat.AllySkillsConfig"/>）站到我方时自带，不用写；敌人只会这里写的，要防御就写上防御。
    /// 在不在册、普通攻击是不是恰好一个由 <see cref="Combat.CombatContent"/> 核。
    /// </summary>
    /// <remarks>主角和学生的那一个兵器攻击是第一趟的默认，出征前在准备页上换得了；敌人与别的友军用的就是这一个。</remarks>
    public required IReadOnlyList<string> SkillIds
    {
        get;
        init => field = NonEmptyIds(value);
    }

    /// <summary>战斗智慧在哪一档。主角写 <see cref="Progression.CombatWisdom.Unpredictable"/>。</summary>
    public required CombatWisdom CombatWisdom { get; init; }

    /// <summary>
    /// 几级：主角与学生是开局那一级，经验从 0 起（<see cref="CharacterGrowth.Start"/>）；敌人是这一种的基础等级。
    /// 从 1 起，最高几级在 <see cref="GrowthConfig.MaxLevel"/>，由 <see cref="Combat.CombatContent"/> 核。
    /// </summary>
    public required int Level
    {
        get;
        init => field = value >= 1
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Level), $"角色定义的 Level 至少是 1，实际 {value}");
    }

    /// <summary>
    /// 打死他的人拿的击杀经验的基础值，乘上等级差修正才是拿到的（<see cref="GrowthConfig.KillExperienceByLevelsAbove"/>）。
    /// 主角与学生也写：敌人与自己人是同一种角色，站到敌方时照样用得上。不能是负数。
    /// </summary>
    public required int BaseExperience
    {
        get;
        init => field = value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(BaseExperience), $"角色定义的 BaseExperience 不能是负数，实际 {value}");
    }

    /// <summary>
    /// 我方的人打死他时掉什么，一条一样，照写的先后一条一条掷（<see cref="Combat.Battle"/>）。主角与学生也写，没有就写 <c>[]</c>：
    /// 敌人与自己人是同一种角色。每一条写得对不对要对着在册的物品核，在 <see cref="DropEntry.Problems"/>。
    /// </summary>
    public required IReadOnlyList<DropEntry> Drops
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(Drops), "角色定义的 Drops 不得为 null，没有就写 []");
    }

    /// <summary>解析一份角色定义，并核标识的写法。</summary>
    /// <remarks>
    /// 标识取名字的拼音，取法在工作区根 desc/人物.md 开头那一段：姓与名之间一条下划线，没有姓的连写，称呼单独算一段；
    /// 同音撞了的那个在末尾接数字，在设计仓 production/界面绘制约定.md 的「文件放哪、叫什么」一节。这里核的只是写法 ——
    /// 一段一段小写字母，段与段之间一条下划线，末尾可以接数字。核它是为了让「拼音相同」就等于「字符串相同」：混进大写、
    /// 声调或连字符的那一份，会和另一份同音的绕开 <see cref="ContentCatalog.ResolveById"/> 的撞名检查，而那不报错。
    ///
    /// 哪里该分段、是不是真的拼音判不了（一个英文单词也全是小写字母），那一半靠写的人。
    /// </remarks>
    public static CharacterDefinition Parse(string json, string whatForDiagnostics)
    {
        var definition = ContentJson.Parse<CharacterDefinition>(json, whatForDiagnostics);
        if (!IsWellFormedId(definition.Id))
        {
            throw new InvalidDataException(
                $"{whatForDiagnostics} 的标识「{(definition.Id.Length == 0 ? "（没写）" : definition.Id)}」写法不对：只许小写字母，"
                    + "姓与名之间一条下划线，同音撞了才在末尾接数字（例如 cui_ren、yunyi2）。取法在工作区根 desc/人物.md 开头那一段");
        }

        return definition;
    }

    /// <summary>一段一段小写字母，段与段之间一条下划线，末尾可以接数字。</summary>
    private static bool IsWellFormedId(string id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return false;
        }

        var end = id.Length;
        while (end > 0 && char.IsAsciiDigit(id[end - 1]))
        {
            end--;
        }

        return end > 0 && id[..end].Split('_').All(segment => segment.Length > 0 && segment.All(char.IsAsciiLetterLower));
    }

    private static string NonEmpty(string value, string field) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException($"角色定义的 {field} 不得为空", field)
            : value;

    private static IReadOnlyList<string> NonEmptyIds(IReadOnlyList<string> ids)
    {
        ArgumentNullException.ThrowIfNull(ids, nameof(SkillIds));
        return ids.Any(string.IsNullOrWhiteSpace)
            ? throw new ArgumentException($"角色定义的 {nameof(SkillIds)} 里有空的一项", nameof(SkillIds))
            : [.. ids];
    }
}
