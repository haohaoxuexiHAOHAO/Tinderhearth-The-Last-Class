using System.Globalization;

namespace Tinderhearth.Rules.UI;

/// <summary>输入动作名。玩法代码只认这些名字，不认具体按键，所以它与设备无关。</summary>
/// <remarks>
/// 写成常量而不是各处写字符串字面量，是因为拼错一个动作名不报错，只表现为「这个键没反应」，
/// 排查时分不清是没绑、绑错还是名字打错。常量让拼错变成编译失败。
///
/// 移动拆成四个动作而不是一个二维量，因为引擎输入映射的单位就是动作。
///
/// 这里没有施放技能的动作：技能格不绑按键，点技能栏上的技能来放（工作区根 desc/按键操作.md 的「规则」）。
///
/// 面板里头的界面动作不在这里。返回、确认与焦点移动用引擎内置的 <c>ui_*</c>，再定义一套只会多一份要维护
/// 的东西。打开游戏菜单那几个在这里：引擎内置的那一套里没有「打开某个面板」。
/// </remarks>
public static class InputActions
{
    /// <summary>四向移动。</summary>
    public const string MoveLeft = "move_left";
    public const string MoveRight = "move_right";
    public const string MoveUp = "move_up";
    public const string MoveDown = "move_down";

    /// <summary>交互：经营侧那些逐格动作（锄、播、浇、收）用它执行。</summary>
    public const string Interact = "interact";

    /// <summary>点一下建筑的门，进或出它的室内场景。它不带读条。</summary>
    /// <remarks>
    /// 进和出是同一个动作，方向由「现在人在里面还是外面」推出来。拆成两个动作就要回答「两者
    /// 不一致时听谁的」。
    ///
    /// 它不复用 <see cref="Interact"/>，因为键鼠上 Interact 的第一条绑定是鼠标左键，而左键是
    /// 经营侧那些逐格动作的执行位。塞进同一次点击就要回答「这一格既是门又是一格地时点的是哪个」。
    /// 所以键鼠上门另给鼠标右键。
    ///
    /// 手柄上它没有绑定，那是登记过的豁免、不是漏绑（见 <see cref="InputBindings.Exemptions"/>）。
    /// 手柄没有指针，靠站位和朝向决定对象，一个交互键就够。
    /// </remarks>
    public const string EnterInterior = "enter_interior";

    /// <summary>
    /// 随身栏那几格，顺序就是编号。条数是 <see cref="CarrySlotBar.SlotCount"/>，名字照编号推出来。
    /// </summary>
    /// <remarks>
    /// 键鼠上一格一个数字键，绑定也照格数推（见 <see cref="InputBindings.Table"/>）。
    ///
    /// 手柄上它们一个都没有绑定，那是登记过的豁免（见 <see cref="InputBindings.Exemptions"/>）。
    /// 手柄上的键已经很紧，改用 <see cref="CarryPrev"/> 和 <see cref="CarryNext"/> 挪选中位。
    /// </remarks>
    public static readonly IReadOnlyList<string> CarrySlots =
        [.. Enumerable.Range(1, CarrySlotBar.SlotCount).Select(n => "carry_" + n.ToString(CultureInfo.InvariantCulture))];

    /// <summary>把随身栏的选中位往前、往后挪一格。手柄那一侧用这两个。</summary>
    /// <remarks>
    /// 手柄上没给每格各一个键，因为凑不出那么多空位（哪个键归谁看 <see cref="InputBindings.Table"/>）。
    /// 挪选中位只要两个键，代价是切到最远那一格要按几下（会绕一圈，见 <see cref="CarrySlotBar.SelectNext"/>），
    /// 而经营侧不赶时间。
    ///
    /// 被放弃的做法：按住某个键加右摇杆直选。格数映射八方向会留下空位，而空位按下去没反应。
    ///
    /// 键鼠上这两个动作没有绑定，那是登记过的豁免：那边数字键直接对应，不需要挪。
    /// </remarks>
    public const string CarryPrev = "carry_prev";
    public const string CarryNext = "carry_next";

    /// <summary>打开游戏菜单。开着时再按一下关上。</summary>
    /// <remarks>按下去游戏菜单怎么变判在 <see cref="GameMenuKeys"/>，与下面三个直达键是同一处。</remarks>
    public const string OpenGameMenu = "open_game_menu";

    /// <summary>直达游戏菜单的背包、地图与角色面板那三个页签。停在那个页签上时再按一下关上。</summary>
    /// <remarks>
    /// 它们打开的是游戏菜单里的那个页签，不是第二个面板。
    /// 手柄上它们没有绑定，那是登记过的豁免（见 <see cref="InputBindings.Exemptions"/>）。
    /// </remarks>
    public const string OpenBag = "open_bag";
    public const string OpenMap = "open_map";
    public const string OpenCharacter = "open_character";

    /// <summary>本作自己定义的全部动作。引擎层照它灌输入映射。</summary>
    public static readonly IReadOnlyList<string> All =
    [
        MoveLeft, MoveRight, MoveUp, MoveDown,
        Interact,
        EnterInterior,
        .. CarrySlots,
        CarryPrev, CarryNext,
        OpenGameMenu, OpenBag, OpenMap, OpenCharacter,
    ];
}
