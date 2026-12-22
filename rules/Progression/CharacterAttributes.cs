namespace Tinderhearth.Rules.Progression;

/// <summary>四项属性里的哪一项。技能的伤害式子按它取数（工作区根 desc/技能.md 的「写法」）。</summary>
/// <remarks>加一项属性要连着改面板换算、存档与界面，要写代码，所以是枚举，数据里加不了。</remarks>
public enum AttributeKind
{
    /// <summary>力量。</summary>
    Strength,

    /// <summary>敏捷。</summary>
    Agility,

    /// <summary>体质。</summary>
    Constitution,

    /// <summary>智力。</summary>
    Intellect,
}

/// <summary>一个角色的四项属性：力量、敏捷、体质、智力。</summary>
/// <remarks>
/// 每一项在战斗与经营里各管什么在工作区根 desc/角色面板.md 的「四项属性」。四项都用 <c>required</c>：
/// 位置参数 record 缺字段会悄悄落成 0，而 0 是一个合法的属性值，缺了分不出来，理由同 <see cref="ItemDefinition"/>。
/// </remarks>
public sealed record CharacterAttributes
{
    /// <summary>力量。</summary>
    public required int Strength
    {
        get;
        init => field = NotNegative(value, nameof(Strength));
    }

    /// <summary>敏捷。</summary>
    public required int Agility
    {
        get;
        init => field = NotNegative(value, nameof(Agility));
    }

    /// <summary>体质。</summary>
    public required int Constitution
    {
        get;
        init => field = NotNegative(value, nameof(Constitution));
    }

    /// <summary>智力。</summary>
    public required int Intellect
    {
        get;
        init => field = NotNegative(value, nameof(Intellect));
    }

    /// <summary>这一项属性的名字在文本表里的键，例如 <c>attribute.strength.name</c>。</summary>
    public static string NameKeyOf(AttributeKind kind) => Enum.IsDefined(kind)
        ? $"attribute.{kind.ToString().ToLowerInvariant()}.name"
        : throw new ArgumentOutOfRangeException(nameof(kind), kind, "没有这一项属性");

    /// <summary>四项都是 0：一点都还没分进去的样子。</summary>
    public static CharacterAttributes Zero { get; } = new() { Strength = 0, Agility = 0, Constitution = 0, Intellect = 0 };

    /// <summary>那一项属性是多少点。</summary>
    public int Of(AttributeKind kind) => kind switch
    {
        AttributeKind.Strength => Strength,
        AttributeKind.Agility => Agility,
        AttributeKind.Constitution => Constitution,
        AttributeKind.Intellect => Intellect,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "没有这一项属性"),
    };

    /// <summary>那一项换成 <paramref name="points"/> 点，别的照旧。</summary>
    public CharacterAttributes With(AttributeKind kind, int points) => kind switch
    {
        AttributeKind.Strength => this with { Strength = points },
        AttributeKind.Agility => this with { Agility = points },
        AttributeKind.Constitution => this with { Constitution = points },
        AttributeKind.Intellect => this with { Intellect = points },
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "没有这一项属性"),
    };

    /// <summary>四项各自加上 <paramref name="other"/> 那一项：开局的加上分进去的。</summary>
    public CharacterAttributes Plus(CharacterAttributes other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return new()
        {
            Strength = checked(Strength + other.Strength),
            Agility = checked(Agility + other.Agility),
            Constitution = checked(Constitution + other.Constitution),
            Intellect = checked(Intellect + other.Intellect),
        };
    }

    private static int NotNegative(int value, string field) => value >= 0
        ? value
        : throw new ArgumentOutOfRangeException(field, $"角色定义的属性 {field} 不得为负，实际 {value}");
}
