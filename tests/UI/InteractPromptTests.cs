using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Maps;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 走到门、委托板、床跟前时屏上怎么说按下去会怎样：提示上画哪个键、写哪一句，鼠标指针画哪一张，当前操作格那个框画不画；
/// 以及那一行怎么排。
/// </summary>
/// <remarks>
/// 规则在工作区根 desc/按键操作.md 的「在基地和城区里」。提示、指针与框都照按下去那一下的挑法（InteractPick），
/// 所以这里只判它们读的是那一个挑法、各自翻成什么；挑法本身在 InteractPickTests。
/// </remarks>
public class InteractPromptTests
{
    private static InteractPick.Candidate Thing(string id, bool inReach, bool underPointer = false, float distance = 16f) =>
        new(id, IsDoor: false, InReach: inReach, UnderPointer: underPointer, Distance: distance);

    // ── 提示上写什么 ──────────────────────────────────────────────────

    [Fact]
    public void 提示上的键从绑定表取_是F()
    {
        // 鼠标左键也绑在交互上，可鼠标照指着的那一样，提示上画的是键盘那一个。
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

    [Fact]
    public void 门那一句填那边那张图的名字_占位写错了报出是哪一条()
    {
        var text = new TextCatalog(new Dictionary<string, string> { [InteractPrompt.DoorKey] = "进入{0}" });
        Assert.Equal("进入锈月酒馆", InteractPrompt.DoorWords(text, "锈月酒馆"));

        var broken = new TextCatalog(new Dictionary<string, string> { [InteractPrompt.DoorKey] = "去{1}" });
        var error = Assert.Throws<InvalidDataException>(() => InteractPrompt.DoorWords(broken, "锈月酒馆"));
        Assert.Contains(InteractPrompt.DoorKey, error.Message);
    }

    /// <summary>工程里的文本表：这几句都在，门那一句填得进名字，填出来没有缺文本的占位。</summary>
    [Fact]
    public void 工程里的文本表有这几句_门那一句填得进名字()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var table = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));

        Assert.Empty(table.MissingKeys(InteractPrompt.TextKeys));
        var door = InteractPrompt.DoorWords(table, "锈月酒馆");
        Assert.Contains("锈月酒馆", door);
        Assert.DoesNotContain("◆", door);
    }

    // ── 指针与框 ──────────────────────────────────────────────────────

    [Fact]
    public void 指着够得着的那一样是手形_够不着是禁止那张_没指着是箭头()
    {
        Assert.Equal(InteractPrompt.PointerShape.Hand, InteractPrompt.PointerOf([Thing("Bed", inReach: true, underPointer: true)]));
        Assert.Equal(InteractPrompt.PointerShape.Blocked, InteractPrompt.PointerOf([Thing("Bed", inReach: false, underPointer: true)]));
        Assert.Equal(InteractPrompt.PointerShape.Arrow, InteractPrompt.PointerOf([Thing("Bed", inReach: true, underPointer: false)]));
        Assert.Equal(InteractPrompt.PointerShape.Arrow, InteractPrompt.PointerOf([]));
    }

    /// <summary>键鼠上框跟着鼠标：指着能用的东西时点下去用的是它（或者什么都不做），不是它底下那一格。</summary>
    [Fact]
    public void 键鼠上指着能用的东西时框不画_站在它跟前却指着地照旧画()
    {
        var device = InputDeviceKind.KeyboardMouse;
        Assert.False(InteractPrompt.CellFrameShown([Thing("Bed", inReach: true, underPointer: true)], device));
        Assert.False(InteractPrompt.CellFrameShown([Thing("Bed", inReach: false, underPointer: true)], device));

        // 站在床边、提示写着睡觉，鼠标却指着一格地：点下去是那一格，框照旧画在那一格上。
        Assert.True(InteractPrompt.CellFrameShown([Thing("Bed", inReach: true, underPointer: false)], device));
    }

    /// <summary>手柄上框在人身前那一格：有提示时按下去用的是提示上那一样，框就不画。</summary>
    [Fact]
    public void 手柄上有提示时框不画_没有提示照旧画()
    {
        var device = InputDeviceKind.Gamepad;
        Assert.False(InteractPrompt.CellFrameShown([Thing("Bed", inReach: true)], device));
        Assert.True(InteractPrompt.CellFrameShown([Thing("Bed", inReach: false, underPointer: true)], device));
        Assert.True(InteractPrompt.CellFrameShown([], device));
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
