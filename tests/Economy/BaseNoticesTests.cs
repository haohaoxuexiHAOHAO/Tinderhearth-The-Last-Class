using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>基地里被拒的那一下，即时提示那一行写哪一句。</summary>
/// <remarks>
/// 挑哪一句用一份假文本表测，每一条一眼认得出是哪个键；措辞不在这里钉，作者改字不该让这里红。
/// 真文本表只核一件事：要的那几条一条不缺。
/// </remarks>
public class BaseNoticesTests
{
    private static readonly TextCatalog Fake = new(BaseNotices.TextKeys.ToDictionary(key => key, key => $"<{key}>"));

    [Fact]
    public void 文本表里有每一种被拒要的那一句()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var table = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));

        Assert.Empty(table.MissingKeys(BaseNotices.TextKeys));
    }

    [Fact]
    public void 播下去了不出提示()
    {
        Assert.Null(BaseNotices.ForSowing(PlantResult.Planted, Fake));
    }

    [Fact]
    public void 播种被拒的每一种各是一句而且彼此不同()
    {
        // 合成一句「不能播」之后，玩家不知道该换格子、换东西还是先锄地。
        var rejected = Enum.GetValues<PlantResult>().Where(r => r != PlantResult.Planted).ToList();

        var lines = rejected.Select(r => BaseNotices.ForSowing(r, Fake)).ToList();

        Assert.All(lines, line => Assert.False(string.IsNullOrWhiteSpace(line)));
        Assert.Equal(rejected.Count, lines.Distinct().Count());
        Assert.Equal($"<{BaseNotices.SowNotASeedKey}>", BaseNotices.ForSowing(PlantResult.NotASeed, Fake));
    }

    [Fact]
    public void 调试键那一批放不下才出提示()
    {
        Assert.Null(BaseNotices.ForSeedBatch(stored: true, Fake));
        Assert.Equal($"<{BaseNotices.SeedBatchBagFullKey}>", BaseNotices.ForSeedBatch(stored: false, Fake));
    }

    [Fact]
    public void 调试键给大东西放不下时_满了与放不下这么大的各是一句()
    {
        Assert.Equal($"<{BaseNotices.BigItemBagFullKey}>", BaseNotices.ForBigItem(BagRefusal.Full, Fake));
        Assert.Equal($"<{BaseNotices.BigItemNoRoomForSizeKey}>", BaseNotices.ForBigItem(BagRefusal.NoRoomForSize, Fake));
    }

    /// <summary>键鼠上那两句填按住的那个键，键取绑定表里对一格地做事那个动作；手柄上那两句不写键。开荒与锄地各是一句。</summary>
    [Fact]
    public void 点一下没开荒没锄的格_键鼠上写按住哪个键_手柄上不写键()
    {
        var text = new TextCatalog(new Dictionary<string, string>
        {
            [BaseNotices.HoldToClearKey] = "hold {0} clear",
            [BaseNotices.HoldToTillKey] = "hold {0} till",
            [BaseNotices.HoldToClearPadKey] = "hold clear",
            [BaseNotices.HoldToTillPadKey] = "hold till",
        });

        Assert.Equal(InputSymbol.MouseLeft, BaseNotices.HoldKey);
        Assert.Equal("hold 左键 clear", BaseNotices.ForHold(PlotWork.Clear, InputDeviceKind.KeyboardMouse, text));
        Assert.Equal("hold 左键 till", BaseNotices.ForHold(PlotWork.Till, InputDeviceKind.KeyboardMouse, text));
        Assert.Equal("hold clear", BaseNotices.ForHold(PlotWork.Clear, InputDeviceKind.Gamepad, text));
        Assert.Equal("hold till", BaseNotices.ForHold(PlotWork.Till, InputDeviceKind.Gamepad, text));
    }

    [Fact]
    public void 点一下的那几样不用按住_没有那一句()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BaseNotices.ForHold(PlotWork.Plant, InputDeviceKind.KeyboardMouse, Fake));
    }

    /// <summary>工程里那一份：键鼠上那两句填进了键、没有留下花括号，手柄上那两句不带键；开荒与锄地分得开。</summary>
    [Fact]
    public void 工程里那几句按住的提示读得通()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var table = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
        var key = InputHints.LabelOf(BaseNotices.HoldKey);

        var keyboard = new[] { PlotWork.Clear, PlotWork.Till }.Select(w => BaseNotices.ForHold(w, InputDeviceKind.KeyboardMouse, table)).ToList();
        var pad = new[] { PlotWork.Clear, PlotWork.Till }.Select(w => BaseNotices.ForHold(w, InputDeviceKind.Gamepad, table)).ToList();

        Assert.All(keyboard, line => Assert.Contains(key, line, StringComparison.Ordinal));
        Assert.All(pad, line => Assert.DoesNotContain(key, line, StringComparison.Ordinal));
        Assert.All(keyboard.Concat(pad), line => Assert.DoesNotContain('{', line));
        Assert.Equal(2, keyboard.Distinct().Count());
        Assert.Equal(2, pad.Distinct().Count());
    }

    [Fact]
    public void 收获只在背包放不下时出提示()
    {
        // 不是待收的那一格到不了收获，那一下不是被拒，不出提示。
        Assert.Null(BaseNotices.ForHarvest(HarvestStatus.Stored, Fake));
        Assert.Null(BaseNotices.ForHarvest(HarvestStatus.NotHarvestable, Fake));

        // 放不下的两种各是一句：满了要先腾东西，放不下这么大的挪一挪就行。
        Assert.Equal($"<{BaseNotices.HarvestBagFullKey}>", BaseNotices.ForHarvest(HarvestStatus.BagFull, Fake));
        Assert.Equal(
            $"<{BaseNotices.HarvestNoRoomForSizeKey}>", BaseNotices.ForHarvest(HarvestStatus.NoRoomForSize, Fake));
    }
}
