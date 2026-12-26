using System.Globalization;

namespace Tinderhearth.Rules.UI;

/// <summary>输入动作名。玩法代码只认这些名字，不认具体按键，所以它与设备无关。</summary>
/// <remarks>
/// 写成常量而不是各处写字符串字面量，是因为拼错一个动作名不报错，只表现为「这个键没反应」，
/// 排查时分不清是没绑、绑错还是名字打错。常量让拼错变成编译失败。
///
/// 移动拆成四个动作而不是一个二维量，因为引擎输入映射的单位就是动作。
///
/// 每样操作一个动作，一个动作在每种设备上只绑一个键（工作区根 desc/按键操作.md 的「规则」）。两样操作不并成一个动作：
/// 并成一个就是一个键挑两样，而玩家改键时要的是一样一样地改。
///
/// 技能栏那几格的数字键是 <see cref="SkillSlots"/>，按的是格子、不是哪一个技能：按下去跟点那一格一样，再点目标才放出去
/// （工作区根 desc/战斗规则.md 的「技能栏与操作」）。所以带几个技能照旧不受键位限制。
///
/// 面板里头的界面动作不在这里。返回、确认与焦点移动用引擎内置的 <c>ui_*</c>，再定义一套只会多一份要维护
/// 的东西；它们绑哪几个键在 <see cref="InputBindings.BuiltinUI"/>。打开游戏菜单那几个在这里：引擎内置的那一套里
/// 没有「打开某个面板」。每个动作在哪几个场合里算数在 <see cref="InputScenes"/>。
/// </remarks>
public static class InputActions
{
    /// <summary>四向移动。</summary>
    public const string MoveLeft = "move_left";
    public const string MoveRight = "move_right";
    public const string MoveUp = "move_up";
    public const string MoveDown = "move_down";

    /// <summary>用跟前的东西：进出门、用委托板、睡觉这类走到跟前就用的东西都是它。</summary>
    /// <remarks>
    /// 只用跟前的东西，不对地做事：跟前一样都没有时按了什么都不发生（工作区根 desc/按键操作.md 的「在基地和城区里」）。
    /// 用哪一样判在规则层的 <c>InteractPick</c>，按键提示上写的就是它。
    /// 进门也是这一个键、不另设一键，理由在设计仓 decisions/ADR-0027-进出室内改成点一下门.md 开头那段。
    /// </remarks>
    public const string Interact = "interact";

    /// <summary>对一格地做事：人面前那一格，键鼠上鼠标点着人身边那一格时是那一格（当前操作格）；照那一格的状态开荒、锄、播、浇、收或清枯株。</summary>
    /// <remarks>它不用门、委托板、床：站在床边点一格地，做的是那一格（工作区根 desc/按键操作.md 的「在基地和城区里」）。</remarks>
    public const string ActOnCell = "act_on_cell";

    /// <summary>讨伐时点一格：走过去、施放瞄着的技能，或者打开够得着的包裹，照那一格上有什么。</summary>
    /// <remarks>
    /// 不与对一格地做事并成一个：键鼠上两样都是鼠标左键，手柄上却不是同一个键，基地里对一格地做事是左面键，
    /// 讨伐时是格子光标加下面键。手柄上它现在没有绑定，那是登记过的豁免（见 <see cref="InputBindings.Exemptions"/>）。
    /// </remarks>
    public const string BattleSelect = "battle_select";

    /// <summary>讨伐时看说明：右键格子上的人，弹他的角色信息面板（工作区根 desc/按键操作.md 的「讨伐时」）。</summary>
    /// <remarks>
    /// 技能栏上的技能右键看说明不经它，是技能栏那一格自己接的右键：不可用的按钮也收得到。地形、地面效果与采集物的说明
    /// 等它们各自落地时也走它（设计仓台账 UI-77）。手柄上它现在没有绑定，理由同 <see cref="BattleSelect"/>。
    /// </remarks>
    public const string BattleInspect = "battle_inspect";

    /// <summary>讨伐时按住它拖镜头看别处：主角或被接管的学生那一回合里才拖得开（工作区根 desc/战斗规则.md 的「镜头」）。</summary>
    /// <remarks>拖开以后镜头不自己回去，按 <see cref="BattleCameraHome"/> 回来。手柄上的右摇杆跟设计仓台账 UI-54。</remarks>
    public const string BattleCameraDrag = "battle_camera_drag";

    /// <summary>讨伐时镜头回到正轮到的那个人（工作区根 desc/按键操作.md 的「讨伐时」）。手柄上按下右摇杆跟设计仓台账 UI-54。</summary>
    public const string BattleCameraHome = "battle_camera_home";

    /// <summary>技能说明框开着时按住它：效果那一段由算好的数换成式子，松开换回来（工作区根 desc/按键操作.md 的「讨伐时」）。</summary>
    /// <remarks>按住的状态由说明框每帧读（<c>SkillInfoDialog</c>）。手柄上现在没有绑定，理由同 <see cref="BattleSelect"/>。</remarks>
    public const string SkillInfoFormula = "skill_info_formula";

    /// <summary>
    /// 界面里右键网格里的一样东西：弹出对它能做的那几项（工作区根 desc/按键操作.md 的「界面里」，背包里的东西那一行）。
    /// 现在只有宝箱的「打开」（<c>ChestMenu</c>），使用、投掷、转移、丢弃那几项跟设计仓台账 UI-69。
    /// </summary>
    /// <remarks>手柄上是左面键，与基地里对一格地做事同一个键：界面一开世界就停，两样不会同时听（<see cref="InputScenes"/>）。</remarks>
    public const string ItemMenu = "item_menu";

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

    /// <summary>
    /// 讨伐时技能栏那几格，从左数，按下去跟点那一格一样（工作区根 desc/战斗规则.md 的「技能栏与操作」）。
    /// 条数是一页的格数（<see cref="BattleScreenLayout.SkillsPerPage"/>），名字照编号推出来。
    /// </summary>
    /// <remarks>
    /// 键鼠上一格一个数字键，与随身栏用同一排：随身栏只在基地与城区里、技能栏只在讨伐时，不在同一个场合（<see cref="InputScenes"/>）。
    /// 手柄上它们一个都没有绑定，那是登记过的豁免（见 <see cref="InputBindings.Exemptions"/>）。
    /// </remarks>
    public static readonly IReadOnlyList<string> SkillSlots =
        [.. Enumerable.Range(1, BattleScreenLayout.SkillsPerPage).Select(n => "skill_" + n.ToString(CultureInfo.InvariantCulture))];

    /// <summary>把随身栏的选中位往前、往后挪一格。手柄那一侧用这两个。</summary>
    /// <remarks>
    /// 手柄上没给每格各一个键，因为凑不出那么多空位（哪个键归谁看 <see cref="InputBindings.Table"/>）。
    /// 挪选中位只要两个键，代价是切到最远那一格要按几下（会绕一圈，见 <see cref="CarrySlotBar.SelectNext"/>），
    /// 而经营侧不赶时间。
    ///
    /// 被放弃的做法：按住某个键加右摇杆直选。要多按住一个键，右摇杆在界面里还要拿来滚字（设计仓台账 UI-54）。
    ///
    /// 键鼠上这两个动作没有绑定，那是登记过的豁免：那边数字键直接对应，不需要挪。
    /// </remarks>
    public const string CarryPrev = "carry_prev";
    public const string CarryNext = "carry_next";

    /// <summary>打开游戏菜单。开着时再按一下关上。</summary>
    /// <remarks>
    /// 按下去游戏菜单怎么变判在 <see cref="GameMenuKeys"/>，与下面三个直达键是同一处。
    /// 键鼠上它没有绑定，那是登记过的豁免：键鼠上开游戏菜单的是返回那个键（见 <see cref="InputBindings.Exemptions"/>）。
    /// </remarks>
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
        Interact, ActOnCell,
        BattleSelect, BattleInspect, BattleCameraDrag, BattleCameraHome, SkillInfoFormula,
        ItemMenu,
        .. SkillSlots,
        .. CarrySlots,
        CarryPrev, CarryNext,
        OpenGameMenu, OpenBag, OpenMap, OpenCharacter,
    ];
}
