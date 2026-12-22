using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>输入映射的测试：绑定表的完整性、设备切换与网格光标。</summary>
/// <remarks>
/// 这些要有测试，因为失效方式全都不报错。少绑一个动作表现为「这个键没反应」；两个动作抢一个键表现为
/// 「按一下同时干两件事」；设备判定没阈值表现为「图标自己跳」。这些在实机上都要碰巧才撞见，写在文档里
/// 管不住，断言管得住。
///
/// 多数测的是绑定表内部的关系和输入判定，不是「某个键应该是哪个」，所以改键位时该失败的是关系被破坏的那一条，
/// 而不是全部。钉住具体键的那几条对着工作区根 desc/按键操作.md 的按键表，desc 改了才跟着改。也不含任何玩法数值。
///
/// 引擎那一侧测不到，因为规则层不引用 Godot：符号有没有翻译成对的引擎枚举，现在靠作者实机按一遍。
/// </remarks>
public class InputMappingTests
{
    [Fact]
    public void 动作名不重复()
    {
        // 重复的动作名会让后一条绑定静默覆盖前一条。
        Assert.Equal(InputActions.All.Count, InputActions.All.Distinct().Count());
    }

    [Fact]
    public void 每个动作在两个设备族上都有绑定或有写明理由的豁免()
    {
        // 这条是本文件最重要的一条：它让「忘了绑手柄」与「手柄上故意不绑」区分得开。
        foreach (var action in InputActions.All)
        {
            foreach (var device in new[] { InputDeviceKind.KeyboardMouse, InputDeviceKind.Gamepad })
            {
                var bound = InputBindings.For(action, device).Count > 0;
                var exempt = InputBindings.Exemptions.TryGetValue((action, device), out var why);
                Assert.True(bound || exempt,
                    $"{action} 在 {device} 上既没有绑定也没有登记豁免");
                Assert.False(bound && exempt,
                    $"{action} 在 {device} 上既有绑定又登记了豁免：{why}");
                if (exempt)
                {
                    Assert.False(string.IsNullOrWhiteSpace(why), $"{action}／{device} 的豁免没写理由");
                }
            }
        }
    }

    [Fact]
    public void 绑定表覆盖动作清单且不多不少()
    {
        Assert.Equal(InputActions.All.Count, InputBindings.Table.Count);
        foreach (var action in InputActions.All)
        {
            Assert.True(InputBindings.Table.ContainsKey(action), $"绑定表缺 {action}");
        }
    }

    /// <summary>本作的动作与引擎内置的那几个界面动作，连同各自的绑定。</summary>
    private static IEnumerable<KeyValuePair<string, IReadOnlyList<InputBinding>>> AllBindings =>
        InputBindings.Table.Concat(InputBindings.BuiltinUI);

    /// <summary>
    /// 这个场合里哪几个物理位有不止一个主人：在这个场合里算数的每一条绑定算它那个动作一个主人，
    /// 每个调试键也算一个（它们都在基地里响应）。一个动作在同一个位上绑了两条，也算两个主人。
    /// </summary>
    private static List<string> SharedSymbols(InputScene scene, IEnumerable<DebugKey> debugKeys) =>
        [.. AllBindings
            .Where(entry => InputScenes.Of(entry.Key).HasFlag(scene))
            .SelectMany(entry => entry.Value.Select(b => (b.Symbol, Owner: entry.Key)))
            .Concat(debugKeys
                .Where(_ => InputScenes.DebugKeyScene.HasFlag(scene))
                .Select(k => (k.Symbol, Owner: $"调试键（{k.Scene}：{k.Does}）")))
            .GroupBy(o => o.Symbol)
            .Where(g => g.Count() > 1)
            .Select(g => $"{g.Key} 被 {string.Join("、", g.Select(o => o.Owner))} 同时占用")];

    [Fact]
    public void 同一个场合里一个物理位不被两个动作抢()
    {
        // 抢同一个键的表现是「按一下同时干两件事」，而且只有一件是你想要的（工作区根 desc/按键操作.md 的「规则」）。
        // 不同场合可以用同一个键：界面一开世界就停，讨伐时基地里那几样也不听。
        // 开发期调试键直接读按键、不进绑定表，可它们占的也是物理位，所以一起判。
        foreach (var scene in InputScenes.All)
        {
            var shared = SharedSymbols(scene, DebugKeys.All);
            Assert.True(shared.Count == 0, $"{scene}：{string.Join("；", shared)}");
        }
    }

    [Fact]
    public void 调试键与基地里的一条绑定撞同一个物理位时判得出来()
    {
        // 反过来构造一次：一个调试键落在用跟前的东西那个 F 上，上面那条必须判得出来，否则它是在空转。
        var onInteract = new DebugKey("测试", InputSymbol.KeyF, "随便做点什么");

        var shared = SharedSymbols(InputScene.World, [.. DebugKeys.All, onInteract]);

        Assert.Single(shared);
        Assert.Contains(InputActions.Interact, shared[0]);
    }

    [Fact]
    public void 不同场合里用同一个键不算抢_手柄下面键在基地里用跟前的东西_界面里是确认()
    {
        // 按场合判要真的分得开：三个场合合成一个判的话，这一对就算抢了。
        Assert.Equal(InputSymbol.PadFaceBottom, Assert.Single(InputBindings.For(InputActions.Interact, InputDeviceKind.Gamepad)).Symbol);
        Assert.Equal(InputSymbol.PadFaceBottom, Assert.Single(InputBindings.BuiltinUI["ui_accept"]).Symbol);
        Assert.False(InputScenes.Of(InputActions.Interact).HasFlag(InputScene.Interface));
        Assert.False(InputScenes.Of("ui_accept").HasFlag(InputScene.World));
    }

    [Fact]
    public void 每个动作在每种设备上只绑一个键()
    {
        // 工作区根 desc/按键操作.md 的「规则」：每样操作只有一个默认键。玩家在设置里改键时，改的就是这一个。
        foreach (var (action, bindings) in AllBindings)
        {
            foreach (var device in new[] { InputDeviceKind.KeyboardMouse, InputDeviceKind.Gamepad })
            {
                var keys = bindings.Where(b => b.Device == device).Select(b => b.Symbol).ToList();
                Assert.True(keys.Count <= 1, $"{action} 在 {device} 上绑了 {keys.Count} 个键：{string.Join("、", keys)}");
            }
        }
    }

    [Fact]
    public void 每个动作都登记了在哪几个场合里算数_不多不少()
    {
        // 没登记的话判冲突时不知道它和谁会同时听。按「没写的就算基地里」推，会把新加的讨伐时的动作悄悄算进基地里。
        var actions = InputActions.All.Concat(InputBindings.BuiltinUI.Keys).ToList();

        Assert.All(actions, action => Assert.NotEqual(InputScene.None, InputScenes.Of(action)));
        Assert.Equal(actions.Order(StringComparer.Ordinal), InputScenes.Actions.Order(StringComparer.Ordinal));
        Assert.Throws<KeyNotFoundException>(() => InputScenes.Of("intaract"));
    }

    [Fact]
    public void 每个调试键都登在全部那一份里()
    {
        // 加了一个调试键字段却忘了放进 All，冲突测试就看不见它 —— 而那正是这份登记要防的事。
        var fields = typeof(DebugKeys)
            .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(f => f.FieldType == typeof(DebugKey))
            .Select(f => (DebugKey)f.GetValue(null)!);

        Assert.Equal(fields.OrderBy(k => k.Symbol), DebugKeys.All.OrderBy(k => k.Symbol));
    }

    [Fact]
    public void 调试键都在键盘上且写清了场景与做什么()
    {
        // 它们是作者在键盘上按的工具键；落到手柄位上，「直接读按键」那条读法就接不住了。
        Assert.All(DebugKeys.All, k =>
        {
            Assert.Equal(InputDeviceKind.KeyboardMouse, new InputBinding(k.Symbol, "").Device);
            Assert.NotEqual(InputSymbol.MouseLeft, k.Symbol);
            Assert.False(string.IsNullOrWhiteSpace(k.Scene));
            Assert.False(string.IsNullOrWhiteSpace(k.Does));
        });
    }

    [Fact]
    public void 每条绑定都登记了引擎自报名全文()
    {
        // 这是守卫的比对依据。空着等于那条绑定没人核对编号有没有写错。
        foreach (var (action, bindings) in AllBindings)
        {
            foreach (var binding in bindings)
            {
                Assert.False(string.IsNullOrWhiteSpace(binding.EngineText),
                    $"{action} 的 {binding.Symbol} 没登记引擎自报名");
            }
        }
    }

    [Fact]
    public void 手柄绑定的自报名带上了引擎的编号()
    {
        // 全文比对的价值全在这里：文本里带着 Button N／Axis N，所以「符号翻译成了错的枚举」
        // 会被守卫当场抓住。只写 Xbox RT 那种叫法是抓不住轴 4 与轴 5 弄反的。
        foreach (var (action, bindings) in AllBindings)
        {
            foreach (var binding in bindings.Where(b => b.Device == InputDeviceKind.Gamepad))
            {
                Assert.True(
                    binding.EngineText.Contains("Joypad Button ")
                        || binding.EngineText.Contains("on Axis "),
                    $"{action} 的 {binding.Symbol} 的自报名里没有引擎编号：{binding.EngineText}");
            }
        }
    }

    [Fact]
    public void 键盘绑定的自报名表明用的是物理键位()
    {
        // AZERTY 上 WASD 的物理位置是 ZQSD，按字符绑会让那批玩家的移动键散开。
        // 引擎给物理键位的自报名带 "- Physical" 后缀，所以这条能机器判。
        // 例外：Esc 引擎只打键名、不带后缀（实测 4.7.2 自报的就是 "Escape"）；
        // 鼠标按键根本不在键盘布局上，左键在 AZERTY 上还是左键，所以「物理键位」这件事对它没有意义。
        foreach (var (_, bindings) in AllBindings)
        {
            foreach (var binding in bindings)
            {
                if (binding.Symbol is InputSymbol.KeyEscape || InputHints.IsMouseButton(binding.Symbol)
                    || binding.Device == InputDeviceKind.Gamepad)
                {
                    continue;
                }

                Assert.EndsWith(" - Physical", binding.EngineText);
            }
        }
    }

    [Fact]
    public void 用跟前的东西是F与下面键_对一格地做事是鼠标左键与左面键()
    {
        // 工作区根 desc/按键操作.md 的「在基地和城区里」：F 只用跟前的东西，鼠标左键只对一格地做事，两样不共用一个键。
        // 手柄上下面键是跟前的东西、左面键是地，与星露谷、Fields of Mistria 一样分。
        Assert.Equal(InputSymbol.KeyF, Assert.Single(InputBindings.For(InputActions.Interact, InputDeviceKind.KeyboardMouse)).Symbol);
        Assert.Equal(InputSymbol.PadFaceBottom, Assert.Single(InputBindings.For(InputActions.Interact, InputDeviceKind.Gamepad)).Symbol);
        Assert.Equal(InputSymbol.MouseLeft, Assert.Single(InputBindings.For(InputActions.ActOnCell, InputDeviceKind.KeyboardMouse)).Symbol);
        Assert.Equal(InputSymbol.PadFaceLeft, Assert.Single(InputBindings.For(InputActions.ActOnCell, InputDeviceKind.Gamepad)).Symbol);
    }

    [Fact]
    public void 鼠标左键只归对一格地做事与讨伐时点格子()
    {
        // 门、委托板、床不用左键。两个主人在不同场合里算数，同一个场合里不抢由按场合判的那一条管。
        var owners = InputBindings.Table
            .Where(entry => entry.Value.Any(b => b.Symbol == InputSymbol.MouseLeft))
            .Select(entry => entry.Key)
            .Order(StringComparer.Ordinal);
        Assert.Equal(new[] { InputActions.ActOnCell, InputActions.BattleSelect }.Order(StringComparer.Ordinal), owners);
    }

    [Fact]
    public void 设备族由符号推出且键鼠与手柄分得开()
    {
        // 边界就在键盘段的最后一个与手柄段的第一个之间，所以两端各取一个盯住，再加两段各自的头尾。
        Assert.Equal(InputDeviceKind.KeyboardMouse, new InputBinding(InputSymbol.KeyW, "W").Device);
        Assert.Equal(InputDeviceKind.KeyboardMouse,
            new InputBinding(InputSymbol.MouseLeft, "Left Mouse Button").Device);
        Assert.Equal(InputDeviceKind.Gamepad,
            new InputBinding(InputSymbol.PadFaceBottom, "Xbox A").Device);
        Assert.Equal(InputDeviceKind.Gamepad,
            new InputBinding(InputSymbol.PadStickLeftYPlus, "Left Stick Down").Device);
    }

    [Fact]
    public void 数字键那一排在基地与城区里只归随身栏_讨伐时只归技能栏()
    {
        // 键鼠上换随身栏那一格、讨伐时选技能栏那一格都用数字键（工作区根 desc/按键操作.md），两栏不在同一个场合，
        // 每个场合里这一排只有一个主人。
        //
        // 这条钉住的是「别的动作不许再往这一排里塞」：塞了就与换格抢同一个键，而抢键的表现是「按一下同时干两件事」。
        var owners = InputBindings.Table
            .Where(entry => entry.Value.Any(
                b => b.Device == InputDeviceKind.KeyboardMouse
                     && char.IsAsciiDigit(b.EngineText[0])))
            .Select(entry => entry.Key)
            .ToList();

        Assert.Equal(InputActions.CarrySlots.Count + InputActions.SkillSlots.Count, owners.Count);
        Assert.All(owners, action => Assert.True(
            InputActions.CarrySlots.Contains(action) || InputActions.SkillSlots.Contains(action), action));
        Assert.All(InputActions.CarrySlots, action => Assert.Equal(InputScene.World, InputScenes.Of(action)));
        Assert.All(InputActions.SkillSlots, action => Assert.Equal(InputScene.Battle, InputScenes.Of(action)));
    }

    [Fact]
    public void 离散按下一定切换设备提示()
    {
        var tracker = new InputDeviceTracker();

        Assert.Equal(InputDeviceKind.KeyboardMouse, tracker.Current);   // PC 首发，初始按键鼠
        Assert.True(tracker.Notice(InputDeviceKind.Gamepad, InputSignalKind.Press));
        Assert.Equal(InputDeviceKind.Gamepad, tracker.Current);

        // 同一设备再来一次不算「变了」，调用方不该白刷一遍图标。
        Assert.False(tracker.Notice(InputDeviceKind.Gamepad, InputSignalKind.Press));
    }

    [Fact]
    public void 摇杆漂移不抢走设备提示()
    {
        // 手柄搁在桌上有零点几的漂移。没阈值的话提示会自己在两个设备之间跳。
        var tracker = new InputDeviceTracker();

        Assert.False(tracker.Notice(InputDeviceKind.Gamepad, InputSignalKind.Axis, 0.3f));
        Assert.Equal(InputDeviceKind.KeyboardMouse, tracker.Current);

        Assert.True(tracker.Notice(InputDeviceKind.Gamepad, InputSignalKind.Axis, 0.8f));
        Assert.Equal(InputDeviceKind.Gamepad, tracker.Current);
    }

    [Fact]
    public void 轴的切换阈值高于摇杆死区且负方向同样算()
    {
        Assert.True(InputDeviceTracker.AxisSwitchThreshold > 0.2f);      // 高于引擎默认死区
        var tracker = new InputDeviceTracker();
        Assert.True(tracker.Notice(InputDeviceKind.Gamepad, InputSignalKind.Axis, -0.9f));
    }

    [Fact]
    public void 纯移动永远不切换设备提示()
    {
        // 鼠标被碰一下不代表玩家换了设备；真要用鼠标玩他会点下去，而点击是 Press。
        var tracker = new InputDeviceTracker();
        tracker.Notice(InputDeviceKind.Gamepad, InputSignalKind.Press);

        Assert.False(tracker.Notice(InputDeviceKind.KeyboardMouse, InputSignalKind.Motion));
        Assert.Equal(InputDeviceKind.Gamepad, tracker.Current);
    }

    [Fact]
    public void 内置界面动作_确认是下面键_返回是Esc与右面键_四个方向只有十字键()
    {
        // 工作区根 desc/按键操作.md 的「界面里」。实测 Godot 4.7.2 的默认值里确认与返回一条手柄事件都没有：
        // 不换的话手柄能挪焦点却按不下去也退不出来，而 UIRoot 的返回键就是 ui_cancel。
        Assert.Equal(InputSymbol.PadFaceBottom, Assert.Single(InputBindings.BuiltinUI["ui_accept"]).Symbol);
        Assert.Equal(
            new[] { InputSymbol.KeyEscape, InputSymbol.PadFaceRight },
            InputBindings.BuiltinUI["ui_cancel"].Select(b => b.Symbol));
        Assert.Equal(InputSymbol.PadDpadLeft, Assert.Single(InputBindings.BuiltinUI["ui_left"]).Symbol);
        Assert.Equal(InputSymbol.PadDpadRight, Assert.Single(InputBindings.BuiltinUI["ui_right"]).Symbol);
        Assert.Equal(InputSymbol.PadDpadUp, Assert.Single(InputBindings.BuiltinUI["ui_up"]).Symbol);
        Assert.Equal(InputSymbol.PadDpadDown, Assert.Single(InputBindings.BuiltinUI["ui_down"]).Symbol);
    }

    [Fact]
    public void 键鼠上内置界面动作只有返回绑了键()
    {
        // 键鼠上界面只用鼠标：方向键、回车、空格、Tab 与翻页键都不管界面（工作区根 desc/按键操作.md 的「界面里」）。
        // 点按钮、滚字是控件自己收的鼠标，不经这几个动作。引擎默认绑的那些由引擎层整条擦掉，这里只管换上的是什么。
        var keyboard = InputBindings.BuiltinUI
            .SelectMany(entry => entry.Value
                .Where(b => b.Device == InputDeviceKind.KeyboardMouse)
                .Select(b => (Action: entry.Key, b.Symbol)))
            .ToList();

        Assert.Equal(("ui_cancel", InputSymbol.KeyEscape), Assert.Single(keyboard));
    }

    [Fact]
    public void 列表与标签页走焦点网格摆放走光标()
    {
        Assert.Equal(PanelNavigationMode.Cursor, PanelNavigation.ModeFor("build"));
        Assert.Equal(PanelNavigationMode.Focus, PanelNavigation.ModeFor("codex_treasure"));
        Assert.Equal(PanelNavigationMode.Focus, PanelNavigation.ModeFor("assign"));
    }

    [Fact]
    public void 走光标的子页每个都真的是游戏菜单的子页()
    {
        // 拼错 id 会静默退回焦点导航，实机上只表现为「有点难用」。
        foreach (var pageId in PanelNavigation.CursorNavigatedPages)
        {
            Assert.Contains(pageId, GameMenu.Pages.Select(p => p.Id));
        }
    }

    [Fact]
    public void 网格光标钳制在边界内而不环绕()
    {
        // 环绕会让镜头突然横跨整张地图，相机行为就没法预期（desc 里没有写这一条）。
        var cursor = new GridCursor(40, 30);

        Assert.Equal(0, cursor.Column);
        Assert.Equal(0, cursor.Row);

        Assert.False(cursor.Move(-1, 0));           // 贴着左边界推，没动
        Assert.Equal(0, cursor.Column);

        Assert.True(cursor.Move(1, 1));
        Assert.Equal((1, 1), (cursor.Column, cursor.Row));

        cursor.MoveTo(39, 29);
        Assert.False(cursor.Move(1, 1));            // 贴着右下角推，没动
        Assert.Equal((39, 29), (cursor.Column, cursor.Row));
    }

    [Fact]
    public void 网格尺寸必须由调用方给且不接受非正数()
    {
        // 可建造区尺寸从配置读，不写死。连默认值都不给，给了就会有人省掉传参。
        Assert.Throws<ArgumentOutOfRangeException>(() => new GridCursor(0, 30));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GridCursor(40, -1));
    }

    [Fact]
    public void 跳到越界的格子要抛而不是静默钳制()
    {
        // 静默钳制会把「坐标算错了」藏起来。
        var cursor = new GridCursor(40, 30);
        Assert.Throws<ArgumentOutOfRangeException>(() => cursor.MoveTo(40, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => cursor.MoveTo(0, -1));
    }

    [Fact]
    public void 绑定表里问不存在的动作要抛()
    {
        Assert.Throws<KeyNotFoundException>(
            () => InputBindings.For("intaract", InputDeviceKind.KeyboardMouse));
    }
}
