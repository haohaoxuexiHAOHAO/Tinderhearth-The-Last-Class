namespace Tinderhearth.Rules.UI;

/// <summary>按键算数的场合。一个动作可以在几个场合里都算数，所以是一组标记。</summary>
[Flags]
public enum InputScene
{
    /// <summary>哪个场合都不算。只用来判「没登记」。</summary>
    None = 0,

    /// <summary>基地和城区里：走动、对一格地做事、用跟前的东西。</summary>
    World = 1,

    /// <summary>界面里：弹出来接管输入的那一层开着，世界停着。</summary>
    Interface = 2,

    /// <summary>讨伐时。</summary>
    Battle = 4,
}

/// <summary>每个动作在哪几个场合里算数。同一个场合里两样操作不共用一个键，不同场合可以（工作区根 desc/按键操作.md 的「规则」）。</summary>
/// <remarks>
/// 判「两样抢一个键」要先知道它们会不会同时听。界面里的确认与基地里用跟前的东西都是手柄的下面键，可界面一开世界就停，
/// 两样不会同时听；同一个场合里共用一个键，按一下就同时干两件事。改键页（设计仓台账 UI-25）判冲突也照这一份。
///
/// 引擎内置的界面动作也登在这里（<see cref="InputBindings.BuiltinUI"/>）。返回在三个场合里都算数：基地和城区里按它开游戏菜单
/// （<see cref="GameMenuKeys.PressBack"/>），讨伐时按它取消瞄准。开游戏菜单与直达三个页签那几个键在界面里也算数：
/// 游戏菜单开着时再按是关上或换页签（<see cref="GameMenuKeys"/>）。开发期调试键都在基地里响应，算基地和城区里（<see cref="DebugKeys"/>）。
///
/// 每个动作一条，照名字逐条登记，不按「没写的就算基地里」推：推的话，新加一个讨伐时的动作会悄悄算进基地里，冲突就判错了场合。
/// </remarks>
public static class InputScenes
{
    /// <summary>三个场合，冲突各判一次。</summary>
    public static readonly IReadOnlyList<InputScene> All = [InputScene.World, InputScene.Interface, InputScene.Battle];

    private const InputScene Everywhere = InputScene.World | InputScene.Interface | InputScene.Battle;
    private const InputScene WorldAndMenu = InputScene.World | InputScene.Interface;

    private static readonly IReadOnlyDictionary<string, InputScene> Map =
        new Dictionary<string, InputScene>(
            InputActions.CarrySlots.Select(action => KeyValuePair.Create(action, InputScene.World))
                .Concat(InputActions.SkillSlots.Select(action => KeyValuePair.Create(action, InputScene.Battle))),
            StringComparer.Ordinal)
        {
            [InputActions.MoveLeft] = InputScene.World,
            [InputActions.MoveRight] = InputScene.World,
            [InputActions.MoveUp] = InputScene.World,
            [InputActions.MoveDown] = InputScene.World,
            [InputActions.Interact] = InputScene.World,
            [InputActions.ActOnCell] = InputScene.World,
            [InputActions.BattleSelect] = InputScene.Battle,
            [InputActions.BattleInspect] = InputScene.Battle,
            [InputActions.BattleCameraDrag] = InputScene.Battle,
            [InputActions.BattleCameraHome] = InputScene.Battle,
            [InputActions.SkillInfoFormula] = InputScene.Interface,
            [InputActions.ItemMenu] = InputScene.Interface,
            [InputActions.CarryPrev] = InputScene.World,
            [InputActions.CarryNext] = InputScene.World,
            [InputActions.OpenGameMenu] = WorldAndMenu,
            [InputActions.OpenBag] = WorldAndMenu,
            [InputActions.OpenMap] = WorldAndMenu,
            [InputActions.OpenCharacter] = WorldAndMenu,

            ["ui_cancel"] = Everywhere,
            ["ui_accept"] = InputScene.Interface,
            ["ui_left"] = InputScene.Interface,
            ["ui_right"] = InputScene.Interface,
            ["ui_up"] = InputScene.Interface,
            ["ui_down"] = InputScene.Interface,
            ["ui_page_up"] = InputScene.Interface,
            ["ui_page_down"] = InputScene.Interface,
            ["ui_focus_next"] = InputScene.Interface,
            ["ui_focus_prev"] = InputScene.Interface,
            ["ui_select"] = InputScene.Interface,
        };

    /// <summary>开发期调试键算哪个场合：它们都在基地里响应。</summary>
    public const InputScene DebugKeyScene = InputScene.World;

    /// <summary>这个动作在哪几个场合里算数。没登记的当场抛。</summary>
    public static InputScene Of(string action) =>
        Map.TryGetValue(action, out var scenes)
            ? scenes
            : throw new KeyNotFoundException($"这个动作没登记在哪个场合里算数：{action}（在 InputScenes 里补一条）");

    /// <summary>登记过的全部动作：本作自己的与引擎内置的那几个。</summary>
    public static IEnumerable<string> Actions => Map.Keys;
}
