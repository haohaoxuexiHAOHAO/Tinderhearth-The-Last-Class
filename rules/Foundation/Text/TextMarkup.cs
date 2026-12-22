namespace Tinderhearth.Rules.Foundation.Text;

/// <summary>文案里标出来的一段是什么。画的时候照它换颜色，颜色由引擎层查，文案里不写色值。</summary>
public enum MarkupTag
{
    /// <summary>技能的名字，文案里写成 <c>[skill]凝聚屏障[/skill]</c>。</summary>
    Skill,

    /// <summary>状态的名字，文案里写成 <c>[status]屏障[/status]</c>。</summary>
    Status,
}

/// <summary>一句话拆出来的一段字。</summary>
/// <param name="Text">这一段的字，不带标记。</param>
/// <param name="Tag">这一段标的是什么；没标的是 <c>null</c>。</param>
public sealed record MarkupRun(string Text, MarkupTag? Tag);

/// <summary>
/// 文案里的语义标记：<c>[skill]</c> 与 <c>[/skill]</c> 这样一对包住一段，说这一段是什么，不说它什么颜色
/// （设计仓 decisions/ADR-0028-文案里的强调写成语义标记.md）。
/// </summary>
/// <remarks>
/// 标记的种类是结构型取值集：加一种要在代码里给它配一个颜色，所以 mod 只用得了这里有的那几种。
/// 认不出的、没关上的、关错了的、套在另一对里面的、多出一个方括号的，一律当场报错，不吞掉，也不原样显示：
/// 不报错的降级在画面上只是「这句话好像没有强调」，分不清是没标还是标错了。
///
/// 方括号只用来写标记，文案里要一个方括号本身现在写不出来。标记包在文本表那一句的占位外面（<c>[skill]{1}[/skill]</c>），
/// 填进去的名字里要是带方括号，拆的时候也当成写错了的标记报出来。
/// </remarks>
public static class TextMarkup
{
    private static readonly Dictionary<string, MarkupTag> Names = new(StringComparer.Ordinal)
    {
        ["skill"] = MarkupTag.Skill,
        ["status"] = MarkupTag.Status,
    };

    /// <summary>认得的标记名，照写法排。</summary>
    public static IReadOnlyList<string> KnownNames { get; } = [.. Names.Keys.Order(StringComparer.Ordinal)];

    /// <summary>这一句里有没有方括号：没有就是一整段没标的字。</summary>
    public static bool HasMarkup(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Contains('[', StringComparison.Ordinal) || text.Contains(']', StringComparison.Ordinal);
    }

    /// <summary>拆成一段一段，照先后；空的那几段不要。</summary>
    /// <param name="source">带标记的那一句。</param>
    /// <exception cref="FormatException">标记写错了：报出是哪一处，原句也在里面。</exception>
    public static IReadOnlyList<MarkupRun> Parse(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var runs = new List<MarkupRun>();
        var pending = new System.Text.StringBuilder();
        string? open = null;

        void Flush()
        {
            if (pending.Length > 0)
            {
                runs.Add(new MarkupRun(pending.ToString(), open is null ? null : Names[open]));
                pending.Clear();
            }
        }

        var at = 0;
        while (at < source.Length)
        {
            var ch = source[at];
            if (ch == ']')
            {
                throw Wrong(source, $"第 {at} 个字是一个多出来的「]」");
            }

            if (ch != '[')
            {
                pending.Append(ch);
                at++;
                continue;
            }

            var close = source.IndexOf(']', at + 1);
            if (close < 0)
            {
                throw Wrong(source, $"第 {at} 个字的「[」没有配上「]」");
            }

            var inside = source[(at + 1)..close];
            if (inside.StartsWith('/'))
            {
                var name = inside[1..];
                if (open is null)
                {
                    throw Wrong(source, $"「[/{name}]」前面没有「[{name}]」");
                }

                if (name != open)
                {
                    throw Wrong(source, $"「[{open}]」用「[/{name}]」关上了，要用「[/{open}]」");
                }

                Flush();
                open = null;
            }
            else
            {
                if (!Names.ContainsKey(inside))
                {
                    throw Wrong(source, $"认不出「[{inside}]」：认得的只有 {string.Join("、", KnownNames)}");
                }

                if (open is not null)
                {
                    throw Wrong(source, $"「[{inside}]」套在「[{open}]」里面：标记不许套着写");
                }

                Flush();
                open = inside;
            }

            at = close + 1;
        }

        if (open is not null)
        {
            throw Wrong(source, $"「[{open}]」没有关上");
        }

        Flush();
        return runs;
    }

    /// <summary>去掉标记，只留字。标记只是包装：去掉之后，字一个不多、一个不少。</summary>
    /// <exception cref="FormatException">标记写错了。</exception>
    public static string Strip(string source) => string.Concat(Parse(source).Select(run => run.Text));

    /// <summary>这一句的标记哪里写错了；没写错是 <c>null</c>。</summary>
    public static string? ProblemOf(string source)
    {
        try
        {
            Parse(source);
            return null;
        }
        catch (FormatException e)
        {
            return e.Message;
        }
    }

    private static FormatException Wrong(string source, string what) => new($"标记写错了：{what}（原句「{source}」）");
}
