using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>倍速：点一下换下一档，一倍、二倍、三倍再回一倍；播多久按倍数缩短；三档各有一个名字，指着那个按钮弹的那一句填得进去。</summary>
public class BattleSpeedTests
{
    [Fact]
    public void 点一下换下一档_三倍之后回到一倍()
    {
        Assert.Equal(BattleSpeed.Double, BattleSpeeds.Next(BattleSpeed.Normal));
        Assert.Equal(BattleSpeed.Triple, BattleSpeeds.Next(BattleSpeed.Double));
        Assert.Equal(BattleSpeed.Normal, BattleSpeeds.Next(BattleSpeed.Triple));
        Assert.Equal([1, 2, 3], BattleSpeeds.All.Select(BattleSpeeds.Factor));
    }

    [Fact]
    public void 播多久按倍数缩短()
    {
        Assert.Equal(0.3, BattleSpeeds.Scale(BattleSpeed.Normal, 0.3), 9);
        Assert.Equal(0.15, BattleSpeeds.Scale(BattleSpeed.Double, 0.3), 9);
        Assert.Equal(0.1, BattleSpeeds.Scale(BattleSpeed.Triple, 0.3), 9);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void 倍数不在那几档里当场抛(int factor)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BattleSpeeds.FromFactor(factor));
    }

    [Fact]
    public void 每一档都有名字_指着那个按钮弹的那一句写现在几倍与点了换成几倍()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var text = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
        foreach (var speed in BattleSpeeds.All)
        {
            Assert.Empty(text.MissingKeys([BattleSpeeds.NameKeyOf(speed)]));
        }

        Assert.Equal(
            "现在一倍速，点一下换成二倍速",
            string.Format(text[BattleScreenText.SpeedHintKey], text[BattleSpeeds.NameKeyOf(BattleSpeed.Normal)], text[BattleSpeeds.NameKeyOf(BattleSpeed.Double)]));
    }

    [Fact]
    public void 倍速按钮那九张与开关一样大()
    {
        foreach (var speed in BattleSpeeds.All)
        {
            foreach (var state in (string[])["normal", "focus", "pressed"])
            {
                Assert.Equal(
                    new PixelSize(BattleScreenLayout.SpeedSide, BattleScreenLayout.SpeedSide),
                    UIArtManifest.Find("hud", $"speed{BattleSpeeds.Factor(speed)}_{state}").Size);
            }
        }

        Assert.Equal(BattleScreenLayout.ToggleSide, BattleScreenLayout.SpeedSide);
    }
}
