using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 走到作息时刻时屏上说什么：22:00 与 25:00 各一句即时提示，几点照屏上的写法填；25:30 主角自语那一句从几句里挑；
/// 上床那一问写着现在几点。
/// </summary>
/// <remarks>挑哪一句、填哪个数用一份假文本表测，措辞不在这里钉；真文本表只核要的那几条一条不缺。</remarks>
public class DayNoticesTests
{
    private static readonly TextCatalog Fake = new(new Dictionary<string, string>
    {
        [DayNotices.LateNightKey] = "late:{0}",
        [DayNotices.HalfHourLeftKey] = "half:{0}",
        ["bubble.forced_end.1"] = "one",
        ["bubble.forced_end.2"] = "two",
        ["bubble.forced_end.3"] = "three",
        [DayNotices.BedQuestionKey] = "ask:{0}",
    });

    /// <summary>上床那一问写的是屏上的写法：十分钟一跳，过了午夜照钟面写。</summary>
    [Theory]
    [InlineData(14, 27, "ask:14:20")]
    [InlineData(25, 10, "ask:1:10")]
    public void 上床那一问写着现在几点(int hour, int minute, string expected)
    {
        Assert.Equal(expected, DayNotices.BedQuestion(ClockTime.At(hour, minute), Fake));
    }

    [Fact]
    public void 文本表里有要的每一条()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var table = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));

        Assert.Empty(table.MissingKeys(DayNotices.TextKeys));
    }

    /// <summary>25:00 那一句填的是屏上的写法 1:00；25:30 那一刻不出即时提示。</summary>
    [Theory]
    [InlineData(DayMoment.LateNight, "late:22:00")]
    [InlineData(DayMoment.HalfHourLeft, "half:1:00")]
    [InlineData(DayMoment.ForcedEnd, null)]
    public void 走到哪一刻说哪一句(DayMoment moment, string? expected)
    {
        Assert.Equal(expected, DayNotices.NoticeFor(moment, Fake));
    }

    [Theory]
    [InlineData(0, "one")]
    [InlineData(1, "two")]
    [InlineData(2, "three")]
    public void 到点自语那一句照掷出来的挑(int pick, string expected)
    {
        Assert.Equal(expected, DayNotices.ForcedEndLine(Fake, pick));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void 掷出来的不在句数之内当场报错(int pick)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DayNotices.ForcedEndLine(Fake, pick));
    }
}
