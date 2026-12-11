using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 走到门、委托板、床、货物箱、星空补给队跟前时屏上怎么说按下去会怎样：提示上画哪个键、写哪一句，以及那一行怎么排。
/// </summary>
/// <remarks>
/// 规则在工作区根 desc/按键操作.md 的「在基地和城区里」。提示出在哪一样上与按 F 用哪一样是同一个挑法，挑法在 InteractPickTests；
/// 两样串起来在 WalkUpPromptE2ETests。
/// </remarks>
public class InteractPromptTests
{
    // ── 提示上写什么 ──────────────────────────────────────────────────

    [Fact]
    public void 提示上的键从绑定表取_是F()
    {
        // 用跟前的东西那个动作在键鼠上只绑了 F；鼠标键不画进提示，所以这一条也钉住鼠标键认得出来。
        Assert.Equal(InputSymbol.KeyF, InteractPrompt.Key);
        Assert.Equal("F", InputHints.LabelOf(InteractPrompt.Key));
        Assert.True(InputHints.IsMouseButton(InputSymbol.MouseLeft));
        Assert.False(InputHints.IsMouseButton(InputSymbol.KeyF));
    }

    [Fact]
    public void 键鼠上写键_手柄上先只写那一句()
    {
        Assert.True(InteractPrompt.ShowsKey(InputDeviceKind.KeyboardMouse));
        Assert.False(InteractPrompt.ShowsKey(InputDeviceKind.Gamepad));
    }

    /// <summary>工程里的文本表：委托板、床、货物箱与星空补给队那几句都在。门那一句在 PassageWordsTests。</summary>
    [Fact]
    public void 工程里的文本表有委托板床货物箱与补给队那几句()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var table = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));

        Assert.Empty(table.MissingKeys(InteractPrompt.TextKeys));
    }

    // ── 那一行怎么排 ──────────────────────────────────────────────────

    [Fact]
    public void 提示一行高_底边落在提示点上_键帽那张件一样高()
    {
        Assert.Equal(UIMetrics.LineHeight, WorldUILayout.PromptHeight);
        Assert.Equal(0, WorldUILayout.PromptTopY + WorldUILayout.PromptHeight);
        Assert.Equal(WorldUILayout.PromptHeight, UIArtManifest.Find("glyph", "keycap").Size.Height);
    }

    [Fact]
    public void 键与那一句隔一个组内间距()
    {
        Assert.Equal(UIMetrics.ItemGap, WorldUILayout.PromptKeyGap);
        Assert.Equal(14 + UIMetrics.ItemGap + 24, WorldUILayout.PromptWidth(14, 24));
        Assert.Equal(24, WorldUILayout.PromptWidth(0, 24));
    }

    [Fact]
    public void 键帽照键名拉宽_两头是那张件的左右边距()
    {
        var nine = UIArtManifest.Find("glyph", "keycap").Nine!.Value;
        Assert.Equal(nine.Left + 6 + nine.Right, WorldUILayout.KeycapWidth(6, nine.Left, nine.Right));
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldUILayout.KeycapWidth(0, nine.Left, nine.Right));
    }

    /// <summary>键名落在浅色的键面上，上下各空出一行，不压到下面那一条深色的边。</summary>
    [Fact]
    public void 键名的墨迹落在键面上_上下各空一行()
    {
        var top = WorldUILayout.KeyLabelTopY + WorldUILayout.CapInkTop;
        var bottom = WorldUILayout.KeyLabelTopY + WorldUILayout.CapInkBottom;

        Assert.Equal(WorldUILayout.KeycapFaceTop + 1, top);
        Assert.Equal(WorldUILayout.KeycapFaceBottom - 1, bottom);
    }
}
