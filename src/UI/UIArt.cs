// 本文件由 tools/ui_art_resource.py 照生成器清单（tools/ui_art.py）写出，别手改：改清单之后重跑那个入口。

using Godot;

namespace Tinderhearth.UI;

/// <summary>
/// 素材资源：界面件一律从这一份取。一件一格，格名就是文件名，按 <c>assets/self-drawn/ui/</c> 下的目录分组。
/// </summary>
/// <remarks>
/// 九宫格件那一格是一个 <see cref="NinePiece"/>：图与它四边的边距放在一起；羊皮纸那一格是一个
/// <see cref="ParchmentPiece"/>：图、四个角多大与边上每一段的范围。每一格该多大、用在哪，在
/// <see cref="Tinderhearth.Rules.UI.UIArtManifest"/>；载入时缺哪几格、哪张尺寸不对，由
/// <see cref="UIArtGuard"/> 一次全报。按文件名填好的那一份在 <c>assets/self-drawn/ui/ui_art.tres</c>，
/// 作者在检查器里换图，换上去的那张要保持原尺寸。
/// </remarks>
[GlobalClass]
public partial class UIArt : Resource
{
    /// <summary>面板外壳：游戏菜单与几个大页的外框，那一套顶层页签就搭在它顶边上</summary>
    /// <remarks>32×32；九宫格 左 8 上 9 右 8 下 8；来源：作者件。</remarks>
    [ExportGroup("kit", "Kit")]
    [Export]
    public NinePiece? KitFrameThickDark { get; set; }

    /// <summary>羊皮纸：子页签下面的内容区、压在面板上的弹窗；浅底，字用深色</summary>
    /// <remarks>32×32；四个角原样、边上的装饰随机撒，角多大与每一段的范围填在这一格里；来源：作者件。</remarks>
    [Export]
    public ParchmentPiece? KitParchment { get; set; }

    /// <summary>装格子的底板，不放字：背包、货物箱、订货与收购页上格子那一片</summary>
    /// <remarks>32×32；九宫格 左 8 上 8 右 8 下 8；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitInnerPanel { get; set; }

    /// <summary>名字带：金底，字用 outline 1；角色名、小标题</summary>
    /// <remarks>24×22；九宫格 左 3 上 3 右 3 下 3；放一行字至少高 22；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitBoxTitle { get; set; }

    /// <summary>说明框，浅底深字：战斗日志、技能说明、角色信息面板、角色面板左栏的个人介绍与数值区；分区用 divider_h_light／divider_v_light</summary>
    /// <remarks>32×32；九宫格 左 8 上 8 右 8 下 8；放一行字至少高 32；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitFrameThinLight { get; set; }

    /// <summary>HUD 各块的深色底：资源块、讨伐那一屏左上角第几轮那一块与右上角的目标</summary>
    /// <remarks>32×32；九宫格 左 8 上 8 右 8 下 8；放一行字至少高 32；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitFrameThinDark { get; set; }

    /// <summary>深色的小弹层：顶层页签的名字</summary>
    /// <remarks>32×32；九宫格 左 8 上 8 右 8 下 8；放一行字至少高 32；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitPopupDark { get; set; }

    /// <summary>标题绸带：页标题、升档提示</summary>
    /// <remarks>34×26；九宫格 左 15 上 0 右 15 下 0；来源：切。</remarks>
    [Export]
    public NinePiece? KitRibbon { get; set; }

    /// <summary>深底上的细分隔线：横的</summary>
    /// <remarks>8×2；九宫格 左 2 上 0 右 2 下 0；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitDividerH { get; set; }

    /// <summary>深底上的细分隔线：竖的</summary>
    /// <remarks>1×8；九宫格 左 0 上 2 右 0 下 2；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitDividerV { get; set; }

    /// <summary>浅底上的细分隔线：横的</summary>
    /// <remarks>8×2；九宫格 左 2 上 0 右 2 下 0；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitDividerHLight { get; set; }

    /// <summary>浅底上的细分隔线：竖的</summary>
    /// <remarks>1×8；九宫格 左 0 上 2 右 0 下 2；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitDividerVLight { get; set; }

    /// <summary>标题下面、两组之间的装饰线：左段，拉自己那截杆子</summary>
    /// <remarks>26×6；九宫格 左 6 上 0 右 12 下 0；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitDividerLineLeft { get; set; }

    /// <summary>装饰线中间那块菱形：原样放正中，左右各压住两段的一列</summary>
    /// <remarks>10×10；来源：作者件。</remarks>
    [Export]
    public Texture2D? KitDividerLineCenter { get; set; }

    /// <summary>装饰线：右段，拉自己那截杆子</summary>
    /// <remarks>26×6；九宫格 左 12 上 0 右 6 下 0；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitDividerLineRight { get; set; }

    /// <summary>带字的按钮：常态；字摆在按钮面上，字色 outline 1</summary>
    /// <remarks>24×24；九宫格 左 2 上 2 右 2 下 6；放一行字至少高 24；同一件的几态：normal、focus、pressed、disabled；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitButtonNormal { get; set; }

    /// <summary>带字的按钮：悬停与焦点同一张</summary>
    /// <remarks>24×24；九宫格 左 2 上 2 右 2 下 6；放一行字至少高 24；同一件的几态：normal、focus、pressed、disabled；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitButtonFocus { get; set; }

    /// <summary>带字的按钮：按下；面多出底下三行，字往下挪一像素</summary>
    /// <remarks>24×24；九宫格 左 2 上 2 右 2 下 6；放一行字至少高 24；同一件的几态：normal、focus、pressed、disabled；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitButtonPressed { get; set; }

    /// <summary>带字的按钮与图标按钮：不可用</summary>
    /// <remarks>24×24；九宫格 左 2 上 2 右 2 下 6；放一行字至少高 24；同一件的几态：normal、focus、pressed、disabled；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitButtonDisabled { get; set; }

    /// <summary>图标按钮的底：常态；图标放在 (4,2)</summary>
    /// <remarks>24×24；同一件的几态：normal、focus、pressed；来源：作者件。</remarks>
    [Export]
    public Texture2D? KitIconbuttonNormal { get; set; }

    /// <summary>图标按钮的底：悬停与焦点同一张</summary>
    /// <remarks>24×24；同一件的几态：normal、focus、pressed；来源：作者件。</remarks>
    [Export]
    public Texture2D? KitIconbuttonFocus { get; set; }

    /// <summary>图标按钮的底：按下；图标往下挪一像素</summary>
    /// <remarks>24×24；同一件的几态：normal、focus、pressed；来源：作者件。</remarks>
    [Export]
    public Texture2D? KitIconbuttonPressed { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconArrowLeft { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconArrowRight { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconClose { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconConfirm { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconPause { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconMail { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconMenu { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconSettings { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；同一件的几态：off、on；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconSoundOff { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；同一件的几态：off、on；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconSoundOn { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconHelp { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconMinus { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconPlus { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconLock { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconUnlock { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconStar { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconArrowUp { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconArrowDown { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconAlert { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconPlay { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconRefresh { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconFastForward { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconMusic { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconTrash { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconShop { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconEnergy { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconTrophy { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconCamera { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconGift { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconStats { get; set; }

    /// <summary>叠在图标按钮底上的那一层</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconBattery { get; set; }

    /// <summary>对话的「跳过」；与快进分得开</summary>
    /// <remarks>16×16；来源：誊。</remarks>
    [Export]
    public Texture2D? KitButtonIconSkip { get; set; }

    /// <summary>勾选框：没勾</summary>
    /// <remarks>16×16；同一件的几态：off、on；来源：作者件。</remarks>
    [Export]
    public Texture2D? KitCheckOff { get; set; }

    /// <summary>勾选框：勾上</summary>
    /// <remarks>16×16；同一件的几态：off、on；来源：作者件。</remarks>
    [Export]
    public Texture2D? KitCheckOn { get; set; }

    /// <summary>起名那一页的输入框：平常；浅底深字，光标那一竖由代码画</summary>
    /// <remarks>24×22；九宫格 左 3 上 3 右 3 下 3；放一行字至少高 22；同一件的几态：text_field、focus；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitTextField { get; set; }

    /// <summary>输入框：正在输入</summary>
    /// <remarks>24×22；九宫格 左 3 上 3 右 3 下 3；放一行字至少高 22；同一件的几态：text_field、focus；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitTextFieldFocus { get; set; }

    /// <summary>背包、仓库、宝物栏与背包页上随身栏那一排的一格；图标放在 (3,3)；大东西那几格按九宫格拉成一个大框</summary>
    /// <remarks>22×22；九宫格 左 2 上 3 右 2 下 2；同一件的几态：normal、disabled、locked、focus；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitSlotNormal { get; set; }

    /// <summary>格子：暂时用不了</summary>
    /// <remarks>22×22；九宫格 左 2 上 3 右 2 下 2；同一件的几态：normal、disabled、locked、focus；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitSlotDisabled { get; set; }

    /// <summary>格子：拿起来的那一堆、选着的那一样；指着它时不换成悬停那一张</summary>
    /// <remarks>22×22；九宫格 左 2 上 3 右 2 下 2；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitSlotHeld { get; set; }

    /// <summary>格子：还没开的格（背包下一级才开的那几格），不拉</summary>
    /// <remarks>22×22；同一件的几态：normal、disabled、locked、focus；来源：作者件。</remarks>
    [Export]
    public Texture2D? KitSlotLocked { get; set; }

    /// <summary>格子：悬停与焦点，一整张盖在格子框上、压在图下面</summary>
    /// <remarks>22×22；九宫格 左 2 上 3 右 2 下 2；同一件的几态：normal、disabled、locked、focus；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitSlotFocus { get; set; }

    /// <summary>稀有度：紧贴图标那一圈，纯白、代码按档染</summary>
    /// <remarks>22×22；九宫格 左 3 上 3 右 3 下 3；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitRarityEdge { get; set; }

    /// <summary>宝石孔：圆的，外圈上半亮、下半暗，与装物品的方格分得开</summary>
    /// <remarks>22×22；同一件的几态：open、locked；来源：作者件。</remarks>
    [Export]
    public Texture2D? KitSocketOpen { get; set; }

    /// <summary>宝石孔：还没开，孔里是格子上那把锁</summary>
    /// <remarks>22×22；同一件的几态：open、locked；来源：作者件。</remarks>
    [Export]
    public Texture2D? KitSocketLocked { get; set; }

    /// <summary>品质点：纯白、代码染，落在格子左下角</summary>
    /// <remarks>2×2；来源：手画。</remarks>
    [Export]
    public Texture2D? KitPip { get; set; }

    /// <summary>品质点：纯白、代码染，落在格子左下角</summary>
    /// <remarks>3×3；来源：手画。</remarks>
    [Export]
    public Texture2D? KitPipLarge { get; set; }

    /// <summary>品质星的填充：纯白、代码染；取线稿围住的格</summary>
    /// <remarks>8×8；来源：派生。</remarks>
    [Export]
    public Texture2D? KitStarFill { get; set; }

    /// <summary>品质星的线稿：叠在填充上，不染</summary>
    /// <remarks>8×8；来源：手画。</remarks>
    [Export]
    public Texture2D? KitStarLine { get; set; }

    /// <summary>关系爱心／托付／强化点；每一对外轮廓一样</summary>
    /// <remarks>8×8；同一件的几态：empty、full；来源：手画。</remarks>
    [Export]
    public Texture2D? KitHeartEmpty { get; set; }

    /// <summary>关系爱心／托付／强化点；每一对外轮廓一样</summary>
    /// <remarks>8×8；同一件的几态：empty、full；来源：手画。</remarks>
    [Export]
    public Texture2D? KitHeartFull { get; set; }

    /// <summary>关系爱心／托付／强化点；每一对外轮廓一样</summary>
    /// <remarks>8×8；同一件的几态：empty、full；来源：手画。</remarks>
    [Export]
    public Texture2D? KitHeartEntrustEmpty { get; set; }

    /// <summary>关系爱心／托付／强化点；每一对外轮廓一样</summary>
    /// <remarks>8×8；同一件的几态：empty、full；来源：手画。</remarks>
    [Export]
    public Texture2D? KitHeartEntrustFull { get; set; }

    /// <summary>关系爱心／托付／强化点；每一对外轮廓一样</summary>
    /// <remarks>8×8；同一件的几态：empty、full；来源：手画。</remarks>
    [Export]
    public Texture2D? KitPipEnhanceEmpty { get; set; }

    /// <summary>关系爱心／托付／强化点；每一对外轮廓一样</summary>
    /// <remarks>8×8；同一件的几态：empty、full；来源：手画。</remarks>
    [Export]
    public Texture2D? KitPipEnhanceFull { get; set; }

    /// <summary>页签：没选中；顶层页签图标放 (2,2)，子页签横着拉宽、字色 soil 8</summary>
    /// <remarks>20×21；九宫格 左 2 上 2 右 2 下 2；放一行字至少高 20；同一件的几态：normal、selected、disabled、focus；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitTabNormal { get; set; }

    /// <summary>页签：选中；子页签的字色 outline 1</summary>
    /// <remarks>20×21；九宫格 左 2 上 2 右 2 下 2；放一行字至少高 20；同一件的几态：normal、selected、disabled、focus；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitTabSelected { get; set; }

    /// <summary>页签：不可用</summary>
    /// <remarks>20×21；九宫格 左 2 上 2 右 2 下 2；放一行字至少高 20；同一件的几态：normal、selected、disabled、focus；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitTabDisabled { get; set; }

    /// <summary>页签：悬停与焦点同一张；子页签的字色 highlight 2</summary>
    /// <remarks>20×21；九宫格 左 2 上 2 右 2 下 2；放一行字至少高 20；同一件的几态：normal、selected、disabled、focus；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitTabFocus { get; set; }

    /// <summary>列表里选中的那一行；字是深色</summary>
    /// <remarks>12×16；九宫格 左 4 上 1 右 4 下 1；同一件的几态：selected、focus；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitRowSelected { get; set; }

    /// <summary>列表里悬停与焦点的那一行：只有一圈边，可以叠在选中行上</summary>
    /// <remarks>12×16；九宫格 左 4 上 1 右 4 下 1；同一件的几态：selected、focus；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitRowFocus { get; set; }

    /// <summary>横滑条：空槽</summary>
    /// <remarks>17×9；九宫格 左 3 上 0 右 3 下 0；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitSliderTrack { get; set; }

    /// <summary>横滑条：钮左边的金色段</summary>
    /// <remarks>17×9；九宫格 左 3 上 0 右 0 下 0；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitSliderFill { get; set; }

    /// <summary>横滑条的钮</summary>
    /// <remarks>6×11；来源：作者件。</remarks>
    [Export]
    public Texture2D? KitSliderKnob { get; set; }

    /// <summary>竖滑条：空槽</summary>
    /// <remarks>9×18；九宫格 左 0 上 3 右 0 下 3；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitVsliderTrack { get; set; }

    /// <summary>竖滑条：钮下面的金色段</summary>
    /// <remarks>9×15；九宫格 左 0 上 0 右 0 下 3；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitVsliderFill { get; set; }

    /// <summary>竖滑条的钮</summary>
    /// <remarks>13×6；来源：作者件。</remarks>
    [Export]
    public Texture2D? KitVsliderKnob { get; set; }

    /// <summary>列表的竖滚动条：上箭头</summary>
    /// <remarks>13×10；来源：作者件。</remarks>
    [Export]
    public Texture2D? KitScrollUp { get; set; }

    /// <summary>竖滚动条：下箭头</summary>
    /// <remarks>13×10；来源：作者件。</remarks>
    [Export]
    public Texture2D? KitScrollDown { get; set; }

    /// <summary>竖滚动条：槽，每一行一样，竖着拉</summary>
    /// <remarks>13×6；九宫格 左 0 上 1 右 0 下 1；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitScrollTrack { get; set; }

    /// <summary>竖滚动条的滑块：中段每 3 行一道纹，竖着平铺</summary>
    /// <remarks>9×14；九宫格 左 0 上 2 右 0 下 3；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitScrollKnob { get; set; }

    /// <summary>文字区的细滚动条：槽；只在字超出那一块时出现，位置一直留着</summary>
    /// <remarks>6×8；九宫格 左 0 上 3 右 0 下 3；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitScrollSlimTrack { get; set; }

    /// <summary>细滚动条的钮：长短按看得见的那一段占全文多少拉</summary>
    /// <remarks>6×8；九宫格 左 0 上 3 右 0 下 3；来源：作者件。</remarks>
    [Export]
    public NinePiece? KitScrollSlimKnob { get; set; }

    /// <summary>迷你字：一格 5×7（字形 3×5 加一圈描边），顺序 0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ；格子角上的件数与键名</summary>
    /// <remarks>180×7；来源：手画。</remarks>
    [Export]
    public Texture2D? KitFontMini { get; set; }

    /// <summary>面板上的大数字（属性值、等级）：一格 10×12，顺序 0–9</summary>
    /// <remarks>100×12；来源：切。</remarks>
    [Export]
    public Texture2D? KitFontDigits { get; set; }

    /// <summary>鼠标指针，1× 原图，代码按整数倍放大；热点 (4,0)</summary>
    /// <remarks>16×16；来源：手画。</remarks>
    [Export]
    public Texture2D? KitCursorArrow { get; set; }

    /// <summary>鼠标指针，1× 原图，代码按整数倍放大；热点 (5,0)</summary>
    /// <remarks>16×16；来源：手画。</remarks>
    [Export]
    public Texture2D? KitCursorHand { get; set; }

    /// <summary>鼠标指针，1× 原图，代码按整数倍放大；热点 (7,7)</summary>
    /// <remarks>16×16；来源：手画。</remarks>
    [Export]
    public Texture2D? KitCursorBlocked { get; set; }

    /// <summary>迷你记号</summary>
    /// <remarks>8×8；来源：手画。</remarks>
    [Export]
    public Texture2D? KitMiniCursor { get; set; }

    /// <summary>迷你记号</summary>
    /// <remarks>8×8；来源：手画。</remarks>
    [Export]
    public Texture2D? KitMiniRight { get; set; }

    /// <summary>迷你记号</summary>
    /// <remarks>8×8；来源：手画。</remarks>
    [Export]
    public Texture2D? KitMiniLeft { get; set; }

    /// <summary>迷你记号</summary>
    /// <remarks>8×8；来源：手画。</remarks>
    [Export]
    public Texture2D? KitMiniUp { get; set; }

    /// <summary>迷你记号</summary>
    /// <remarks>8×8；来源：手画。</remarks>
    [Export]
    public Texture2D? KitMiniDown { get; set; }

    /// <summary>迷你记号</summary>
    /// <remarks>8×8；来源：手画。</remarks>
    [Export]
    public Texture2D? KitMiniMore { get; set; }

    /// <summary>迷你记号</summary>
    /// <remarks>8×8；来源：手画。</remarks>
    [Export]
    public Texture2D? KitMiniPlus { get; set; }

    /// <summary>迷你记号</summary>
    /// <remarks>8×8；来源：手画。</remarks>
    [Export]
    public Texture2D? KitMiniMinus { get; set; }

    /// <summary>迷你记号</summary>
    /// <remarks>8×8；来源：手画。</remarks>
    [Export]
    public Texture2D? KitMiniLock { get; set; }

    /// <summary>迷你记号</summary>
    /// <remarks>8×8；来源：手画。</remarks>
    [Export]
    public Texture2D? KitMiniDone { get; set; }

    /// <summary>迷你记号</summary>
    /// <remarks>8×8；来源：手画。</remarks>
    [Export]
    public Texture2D? KitMiniFree { get; set; }

    /// <summary>迷你记号</summary>
    /// <remarks>8×8；来源：手画。</remarks>
    [Export]
    public Texture2D? KitMiniUnpaid { get; set; }

    /// <summary>迷你记号</summary>
    /// <remarks>8×8；来源：手画。</remarks>
    [Export]
    public Texture2D? KitMiniIrreversible { get; set; }

    /// <summary>随身栏与技能栏的一格：常态；中间 16×16 透明，图标放在 (8,8)；一排就是这一格挨着排、不垫底</summary>
    /// <remarks>32×32；同一件的几态：normal、focus、selected、disabled；来源：作者件。</remarks>
    [ExportGroup("hud", "Hud")]
    [Export]
    public Texture2D? HudSlotNormal { get; set; }

    /// <summary>随身栏与技能栏的一格：鼠标指着</summary>
    /// <remarks>32×32；同一件的几态：normal、focus、selected、disabled；来源：作者件。</remarks>
    [Export]
    public Texture2D? HudSlotFocus { get; set; }

    /// <summary>随身栏与技能栏的一格：选中（手上那一格、正在瞄准的技能）；指着它时照旧是这一张</summary>
    /// <remarks>32×32；同一件的几态：normal、focus、selected、disabled；来源：作者件。</remarks>
    [Export]
    public Texture2D? HudSlotSelected { get; set; }

    /// <summary>随身栏与技能栏的一格：不可用（这一回合放不了的技能）</summary>
    /// <remarks>32×32；同一件的几态：normal、focus、selected、disabled；来源：作者件。</remarks>
    [Export]
    public Texture2D? HudSlotDisabled { get; set; }

    /// <summary>讨伐那一屏左下角的开关：常态；点一下藏起或显示每个人头顶的血条与蓝条</summary>
    /// <remarks>24×24；同一件的几态：normal、focus、pressed；来源：作者件。</remarks>
    [Export]
    public Texture2D? HudBarsToggleNormal { get; set; }

    /// <summary>那个开关：悬停与焦点同一张</summary>
    /// <remarks>24×24；同一件的几态：normal、focus、pressed；来源：作者件。</remarks>
    [Export]
    public Texture2D? HudBarsToggleFocus { get; set; }

    /// <summary>那个开关：按下；头顶的条藏起来的时候一直是这一张</summary>
    /// <remarks>24×24；同一件的几态：normal、focus、pressed；来源：作者件。</remarks>
    [Export]
    public Texture2D? HudBarsTogglePressed { get; set; }

    /// <summary>讨伐那一屏左下角的倍速按钮：1 倍速时的常态；点一下换下一档</summary>
    /// <remarks>24×24；同一件的几态：normal、focus、pressed；来源：作者件。</remarks>
    [Export]
    public Texture2D? HudSpeed1Normal { get; set; }

    /// <summary>倍速按钮：1 倍速时悬停与焦点同一张</summary>
    /// <remarks>24×24；同一件的几态：normal、focus、pressed；来源：作者件。</remarks>
    [Export]
    public Texture2D? HudSpeed1Focus { get; set; }

    /// <summary>倍速按钮：1 倍速时按下</summary>
    /// <remarks>24×24；同一件的几态：normal、focus、pressed；来源：作者件。</remarks>
    [Export]
    public Texture2D? HudSpeed1Pressed { get; set; }

    /// <summary>讨伐那一屏左下角的倍速按钮：2 倍速时的常态；点一下换下一档</summary>
    /// <remarks>24×24；同一件的几态：normal、focus、pressed；来源：作者件。</remarks>
    [Export]
    public Texture2D? HudSpeed2Normal { get; set; }

    /// <summary>倍速按钮：2 倍速时悬停与焦点同一张</summary>
    /// <remarks>24×24；同一件的几态：normal、focus、pressed；来源：作者件。</remarks>
    [Export]
    public Texture2D? HudSpeed2Focus { get; set; }

    /// <summary>倍速按钮：2 倍速时按下</summary>
    /// <remarks>24×24；同一件的几态：normal、focus、pressed；来源：作者件。</remarks>
    [Export]
    public Texture2D? HudSpeed2Pressed { get; set; }

    /// <summary>讨伐那一屏左下角的倍速按钮：3 倍速时的常态；点一下换下一档</summary>
    /// <remarks>24×24；同一件的几态：normal、focus、pressed；来源：作者件。</remarks>
    [Export]
    public Texture2D? HudSpeed3Normal { get; set; }

    /// <summary>倍速按钮：3 倍速时悬停与焦点同一张</summary>
    /// <remarks>24×24；同一件的几态：normal、focus、pressed；来源：作者件。</remarks>
    [Export]
    public Texture2D? HudSpeed3Focus { get; set; }

    /// <summary>倍速按钮：3 倍速时按下</summary>
    /// <remarks>24×24；同一件的几态：normal、focus、pressed；来源：作者件。</remarks>
    [Export]
    public Texture2D? HudSpeed3Pressed { get; set; }

    /// <summary>16 高那几条资源条与基地精力条的槽：放填充的那一片是 rust 2，从 (4,3) 起；横条横着拉、精力条竖着拉</summary>
    /// <remarks>24×24；九宫格 左 4 上 3 右 4 下 3；来源：作者件。</remarks>
    [Export]
    public NinePiece? HudGaugeTrack { get; set; }

    /// <summary>16 高那条生命条的填充：每一列一样，按数值从左往右露出；槽是 gauge_track 横着拉开；还没有地方用</summary>
    /// <remarks>56×10；来源：作者件切出。</remarks>
    [Export]
    public Texture2D? HudGaugeFillHp { get; set; }

    /// <summary>16 高那条法力条的填充：每一列一样，按数值从左往右露出；槽是 gauge_track 横着拉开；还没有地方用</summary>
    /// <remarks>56×10；来源：作者件切出。</remarks>
    [Export]
    public Texture2D? HudGaugeFillMp { get; set; }

    /// <summary>16 高那条行动力条的填充：每一列一样，按数值从左往右露出；槽是 gauge_track 横着拉开；还没有地方用</summary>
    /// <remarks>56×10；来源：作者件切出。</remarks>
    [Export]
    public Texture2D? HudGaugeFillAp { get; set; }

    /// <summary>16 高那条经验条的填充：每一列一样，按数值从左往右露出；槽是 gauge_track 横着拉开；属性页的经验条用它</summary>
    /// <remarks>56×10；来源：作者件切出。</remarks>
    [Export]
    public Texture2D? HudGaugeFillXp { get; set; }

    /// <summary>基地精力条的液面：每一行一样，按数值从下往上露出；槽是 gauge_track 竖着拉高</summary>
    /// <remarks>8×58；来源：作者件切出。</remarks>
    [Export]
    public Texture2D? HudVigorTubeFill { get; set; }

    /// <summary>小号生命条的填充：每一列一样，按数值从左往右露出；头顶的血条与讨伐时技能栏上面那一排的生命条用它</summary>
    /// <remarks>56×4；来源：作者件切出。</remarks>
    [Export]
    public Texture2D? HudBarFillHp { get; set; }

    /// <summary>小号法力条的填充：每一列一样，按数值从左往右露出；头顶的蓝条与讨伐时技能栏上面那一排的法力条用它</summary>
    /// <remarks>56×4；来源：作者件切出。</remarks>
    [Export]
    public Texture2D? HudBarFillMp { get; set; }

    /// <summary>小号行动力条的填充：每一列一样，按数值从左往右露出；讨伐时技能栏上面那一排的行动力条用它</summary>
    /// <remarks>56×4；来源：作者件切出。</remarks>
    [Export]
    public Texture2D? HudBarFillAp { get; set; }

    /// <summary>小号经验条的填充：每一列一样，按数值从左往右露出；讨伐时技能栏上面那一排的经验条用它</summary>
    /// <remarks>56×4；来源：作者件切出。</remarks>
    [Export]
    public Texture2D? HudBarFillXp { get; set; }

    /// <summary>小号横条的槽（头顶的血条与蓝条，两根上下叠一行描边）：放填充的那一片是 rust 2，从 (4,3) 起；左右各 4，只横着拉，高定在 10</summary>
    /// <remarks>64×10；九宫格 左 4 上 0 右 4 下 0；来源：作者件切出。</remarks>
    [Export]
    public NinePiece? HudBarTrack { get; set; }

    /// <summary>讨伐时技能栏上面那一排四根条的底：生命、法力、行动力、经验四根小号槽一根挨一根、叠一列描边，接缝上的小钉与圆角外的底照作者那一张；每根放填充的那一片是 rust 2，从那一根的 (4,3) 起；下边与九格的上边叠一行</summary>
    /// <remarks>253×10；来源：作者件切出。</remarks>
    [Export]
    public Texture2D? HudSkillBars { get; set; }

    /// <summary>讨伐时技能栏翻页钮，往上翻：常态；挂在第 9 格右边，往上翻那个在上、往下翻那个叠在它下面；技能超过一页才画，现在还不画</summary>
    /// <remarks>16×16；同一件的几态：normal、focus、pressed；来源：作者件切出。</remarks>
    [Export]
    public Texture2D? HudPageUpNormal { get; set; }

    /// <summary>讨伐时技能栏翻页钮，往上翻：指着；挂在第 9 格右边，往上翻那个在上、往下翻那个叠在它下面；技能超过一页才画，现在还不画</summary>
    /// <remarks>16×16；同一件的几态：normal、focus、pressed；来源：作者件切出。</remarks>
    [Export]
    public Texture2D? HudPageUpFocus { get; set; }

    /// <summary>讨伐时技能栏翻页钮，往上翻：按下；挂在第 9 格右边，往上翻那个在上、往下翻那个叠在它下面；技能超过一页才画，现在还不画</summary>
    /// <remarks>16×16；同一件的几态：normal、focus、pressed；来源：作者件切出。</remarks>
    [Export]
    public Texture2D? HudPageUpPressed { get; set; }

    /// <summary>讨伐时技能栏翻页钮，往下翻：常态；挂在第 9 格右边，往上翻那个在上、往下翻那个叠在它下面；技能超过一页才画，现在还不画</summary>
    /// <remarks>16×16；同一件的几态：normal、focus、pressed；来源：作者件切出。</remarks>
    [Export]
    public Texture2D? HudPageDownNormal { get; set; }

    /// <summary>讨伐时技能栏翻页钮，往下翻：指着；挂在第 9 格右边，往上翻那个在上、往下翻那个叠在它下面；技能超过一页才画，现在还不画</summary>
    /// <remarks>16×16；同一件的几态：normal、focus、pressed；来源：作者件切出。</remarks>
    [Export]
    public Texture2D? HudPageDownFocus { get; set; }

    /// <summary>讨伐时技能栏翻页钮，往下翻：按下；挂在第 9 格右边，往上翻那个在上、往下翻那个叠在它下面；技能超过一页才画，现在还不画</summary>
    /// <remarks>16×16；同一件的几态：normal、focus、pressed；来源：作者件切出。</remarks>
    [Export]
    public Texture2D? HudPageDownPressed { get; set; }

    /// <summary>小号竖条的槽：放填充的那一片是 rust 2，从 (4,3) 起；上下各 3，只竖着拉，宽定在 12；还没有地方用</summary>
    /// <remarks>12×64；九宫格 左 0 上 3 右 0 下 3；来源：作者件切出。</remarks>
    [Export]
    public NinePiece? HudVbarTrack { get; set; }

    /// <summary>小号竖条的填充：每一行一样，按数值从下往上露出；还没有地方用</summary>
    /// <remarks>4×58；来源：作者件切出。</remarks>
    [Export]
    public Texture2D? HudVbarFill { get; set; }

    /// <summary>资源条前面的标签</summary>
    /// <remarks>8×8；来源：手画。</remarks>
    [Export]
    public Texture2D? HudGaugeIconHp { get; set; }

    /// <summary>资源条前面的标签</summary>
    /// <remarks>8×8；来源：手画。</remarks>
    [Export]
    public Texture2D? HudGaugeIconMp { get; set; }

    /// <summary>资源条前面的标签</summary>
    /// <remarks>8×8；来源：手画。</remarks>
    [Export]
    public Texture2D? HudGaugeIconVigor { get; set; }

    /// <summary>任务目标那一行打头</summary>
    /// <remarks>16×16；来源：手画。</remarks>
    [Export]
    public Texture2D? HudObjective { get; set; }

    /// <summary>倒地：盖在小头像上</summary>
    /// <remarks>16×16；来源：手画。</remarks>
    [Export]
    public Texture2D? HudDownMark { get; set; }

    /// <summary>头像框：出手顺序那一排原尺寸用，小头像 16×16 放在 (8,8)，盖在框中间那一块上；拉到 80×80 是角色面板的立绘框，放 64×64 立绘</summary>
    /// <remarks>32×32；九宫格 左 9 上 9 右 9 下 9；来源：作者件。</remarks>
    [Export]
    public NinePiece? HudPortraitFrame { get; set; }

    /// <summary>右上角那一块：季节、天气、第几天与时刻、钱；原样用、不拉，各格在哪在 rules/UI/DayPanelLayout.cs</summary>
    /// <remarks>151×52；来源：作者件。</remarks>
    [Export]
    public Texture2D? HudDayPanel { get; set; }

    /// <summary>讨伐那一屏左上角那一块：天气、白天黑夜、委托特性与第几轮；原样用、不拉，各格在哪在 rules/UI/BattleInfoPanelLayout.cs</summary>
    /// <remarks>131×32；来源：作者件。</remarks>
    [Export]
    public Texture2D? HudBattleInfoPanel { get; set; }

    /// <summary>讨伐那一屏左上角那一块，不画委托特性时那一张：第三个空格填上了；别的与 battle_info_panel 一样</summary>
    /// <remarks>131×32；来源：作者件。</remarks>
    [Export]
    public Texture2D? HudBattleInfoPanelNoTrait { get; set; }

    /// <summary>读条底环：打断就没了的那一种</summary>
    /// <remarks>14×16；来源：切。</remarks>
    [ExportGroup("world", "World")]
    [Export]
    public Texture2D? WorldRingCast { get; set; }

    /// <summary>读条那一圈：叠在底环上，代码按角度露出</summary>
    /// <remarks>14×16；来源：切。</remarks>
    [Export]
    public Texture2D? WorldRingCastFill { get; set; }

    /// <summary>当前操作格：够得到；比一格地大一圈，左上角对齐格子往外 1 像素</summary>
    /// <remarks>18×18；九宫格 左 4 上 4 右 4 下 4；来源：切。</remarks>
    [Export]
    public NinePiece? WorldCellUsable { get; set; }

    /// <summary>当前操作格：够不到；背包页上也画放不下的那一块</summary>
    /// <remarks>18×18；九宫格 左 4 上 4 右 4 下 4；来源：手画。</remarks>
    [Export]
    public NinePiece? WorldCellBlocked { get; set; }

    /// <summary>气泡框：浅底深字、方角，一圈 1 像素的描边</summary>
    /// <remarks>32×26；九宫格 左 1 上 1 右 1 下 1；放一行字至少高 18；来源：作者件。</remarks>
    [Export]
    public NinePiece? WorldBubble { get; set; }

    /// <summary>气泡尾巴：最上面一行压在框最下面那一行上，尖对着说话的人，左右挪、不压到框的两个角</summary>
    /// <remarks>7×6；来源：作者件。</remarks>
    [Export]
    public Texture2D? WorldBubbleTail { get; set; }

    /// <summary>引导提示框：浅底深字、圆角、没尾巴，与气泡分得开</summary>
    /// <remarks>16×16；九宫格 左 4 上 4 右 4 下 4；放一行字至少高 24；来源：作者件。</remarks>
    [Export]
    public NinePiece? WorldHintFrame { get; set; }

    /// <summary>引导提示左边那个记号</summary>
    /// <remarks>16×16；来源：手画。</remarks>
    [Export]
    public Texture2D? WorldHintIcon { get; set; }

    /// <summary>这个技能对它没反应</summary>
    /// <remarks>16×16；来源：手画。</remarks>
    [Export]
    public Texture2D? WorldImmune { get; set; }

    /// <summary>设备头上的状态：缺料</summary>
    /// <remarks>16×16；来源：手画。</remarks>
    [Export]
    public Texture2D? WorldDeviceNofuel { get; set; }

    /// <summary>设备头上的状态：在产</summary>
    /// <remarks>16×16；来源：手画。</remarks>
    [Export]
    public Texture2D? WorldDeviceWorking { get; set; }

    /// <summary>设备头上的状态：产完了</summary>
    /// <remarks>16×16；来源：手画。</remarks>
    [Export]
    public Texture2D? WorldDeviceDone { get; set; }

    /// <summary>建造预览，一格一张：可摆；中间透明</summary>
    /// <remarks>16×16；来源：手画。</remarks>
    [Export]
    public Texture2D? WorldPlaceOk { get; set; }

    /// <summary>建造预览，一格一张：被拒；中间透明</summary>
    /// <remarks>16×16；来源：手画。</remarks>
    [Export]
    public Texture2D? WorldPlaceBlocked { get; set; }

    /// <summary>建造预览，一格一张：门前那一格；中间透明</summary>
    /// <remarks>16×16；来源：手画。</remarks>
    [Export]
    public Texture2D? WorldPlaceDoor { get; set; }

    /// <summary>建造预览，一格一张：施工中已被占；中间透明</summary>
    /// <remarks>16×16；来源：手画。</remarks>
    [Export]
    public Texture2D? WorldPlaceOccupied { get; set; }

    /// <summary>属性页：等级</summary>
    /// <remarks>16×16；来源：切。</remarks>
    [ExportGroup("panel", "Panel")]
    [Export]
    public Texture2D? PanelAttrLevel { get; set; }

    /// <summary>属性页：力量</summary>
    /// <remarks>16×16；来源：切。</remarks>
    [Export]
    public Texture2D? PanelAttrStr { get; set; }

    /// <summary>属性页：智力</summary>
    /// <remarks>16×16；来源：切。</remarks>
    [Export]
    public Texture2D? PanelAttrInt { get; set; }

    /// <summary>属性页：敏捷</summary>
    /// <remarks>16×16；来源：切。</remarks>
    [Export]
    public Texture2D? PanelAttrAgi { get; set; }

    /// <summary>属性页：体质</summary>
    /// <remarks>16×16；来源：切。</remarks>
    [Export]
    public Texture2D? PanelAttrCon { get; set; }

    /// <summary>属性页：属性点</summary>
    /// <remarks>16×16；来源：切。</remarks>
    [Export]
    public Texture2D? PanelAttrPoint { get; set; }

    /// <summary>地图页：当前在这张图</summary>
    /// <remarks>8×8；来源：手画。</remarks>
    [Export]
    public Texture2D? PanelMapHere { get; set; }

    /// <summary>地图页：进不去的图</summary>
    /// <remarks>8×8；来源：手画。</remarks>
    [Export]
    public Texture2D? PanelMapBlocked { get; set; }

    /// <summary>出征结束那一屏：成功</summary>
    /// <remarks>32×32；来源：手画。</remarks>
    [Export]
    public Texture2D? PanelResultSuccess { get; set; }

    /// <summary>出征结束那一屏：撤退</summary>
    /// <remarks>32×32；来源：手画。</remarks>
    [Export]
    public Texture2D? PanelResultRetreat { get; set; }

    /// <summary>出征结束那一屏：失败</summary>
    /// <remarks>32×32；来源：手画。</remarks>
    [Export]
    public Texture2D? PanelResultFail { get; set; }

    /// <summary>主线页：这个节点派出一条任务</summary>
    /// <remarks>16×16；来源：手画。</remarks>
    [Export]
    public Texture2D? PanelNodeQuest { get; set; }

    /// <summary>主线页：这个节点是一段演出</summary>
    /// <remarks>16×16；来源：手画。</remarks>
    [Export]
    public Texture2D? PanelNodeCutscene { get; set; }

    /// <summary>图鉴里还没收录的那一条</summary>
    /// <remarks>16×16；来源：手画。</remarks>
    [Export]
    public Texture2D? PanelCodexUnknown { get; set; }

    /// <summary>钱（背包里那一栏）</summary>
    /// <remarks>16×16；来源：手画。</remarks>
    [Export]
    public Texture2D? PanelCoin { get; set; }

    /// <summary>顶层页签图标：角色面板</summary>
    /// <remarks>16×16；同一件的几态：character、disabled；来源：切。</remarks>
    [ExportGroup("tab", "Tab")]
    [Export]
    public Texture2D? TabCharacter { get; set; }

    /// <summary>顶层页签图标：角色面板（不可用）</summary>
    /// <remarks>16×16；同一件的几态：character、disabled；来源：派生。</remarks>
    [Export]
    public Texture2D? TabCharacterDisabled { get; set; }

    /// <summary>顶层页签图标：学生列表</summary>
    /// <remarks>16×16；同一件的几态：students、disabled；来源：切。</remarks>
    [Export]
    public Texture2D? TabStudents { get; set; }

    /// <summary>顶层页签图标：学生列表（不可用）</summary>
    /// <remarks>16×16；同一件的几态：students、disabled；来源：派生。</remarks>
    [Export]
    public Texture2D? TabStudentsDisabled { get; set; }

    /// <summary>顶层页签图标：背包</summary>
    /// <remarks>16×16；同一件的几态：backpack、disabled；来源：切。</remarks>
    [Export]
    public Texture2D? TabBackpack { get; set; }

    /// <summary>顶层页签图标：背包（不可用）</summary>
    /// <remarks>16×16；同一件的几态：backpack、disabled；来源：派生。</remarks>
    [Export]
    public Texture2D? TabBackpackDisabled { get; set; }

    /// <summary>顶层页签图标：任务列表</summary>
    /// <remarks>16×16；同一件的几态：quests、disabled；来源：切。</remarks>
    [Export]
    public Texture2D? TabQuests { get; set; }

    /// <summary>顶层页签图标：任务列表（不可用）</summary>
    /// <remarks>16×16；同一件的几态：quests、disabled；来源：派生。</remarks>
    [Export]
    public Texture2D? TabQuestsDisabled { get; set; }

    /// <summary>顶层页签图标：地图</summary>
    /// <remarks>16×16；同一件的几态：map、disabled；来源：切。</remarks>
    [Export]
    public Texture2D? TabMap { get; set; }

    /// <summary>顶层页签图标：地图（不可用）</summary>
    /// <remarks>16×16；同一件的几态：map、disabled；来源：派生。</remarks>
    [Export]
    public Texture2D? TabMapDisabled { get; set; }

    /// <summary>顶层页签图标：关系列表</summary>
    /// <remarks>16×16；同一件的几态：relations、disabled；来源：切。</remarks>
    [Export]
    public Texture2D? TabRelations { get; set; }

    /// <summary>顶层页签图标：关系列表（不可用）</summary>
    /// <remarks>16×16；同一件的几态：relations、disabled；来源：派生。</remarks>
    [Export]
    public Texture2D? TabRelationsDisabled { get; set; }

    /// <summary>顶层页签图标：图鉴</summary>
    /// <remarks>16×16；同一件的几态：codex、disabled；来源：切。</remarks>
    [Export]
    public Texture2D? TabCodex { get; set; }

    /// <summary>顶层页签图标：图鉴（不可用）</summary>
    /// <remarks>16×16；同一件的几态：codex、disabled；来源：派生。</remarks>
    [Export]
    public Texture2D? TabCodexDisabled { get; set; }

    /// <summary>顶层页签图标：经营</summary>
    /// <remarks>16×16；同一件的几态：business、disabled；来源：切。</remarks>
    [Export]
    public Texture2D? TabBusiness { get; set; }

    /// <summary>顶层页签图标：经营（不可用）</summary>
    /// <remarks>16×16；同一件的几态：business、disabled；来源：派生。</remarks>
    [Export]
    public Texture2D? TabBusinessDisabled { get; set; }

    /// <summary>主菜单那一列的外框；里面每一项左右各让 4、上下各让 2，项与项之间空 3 行</summary>
    /// <remarks>26×26；九宫格 左 11 上 11 右 11 下 11；来源：切（按模板重画）。</remarks>
    [ExportGroup("menu", "Menu")]
    [Export]
    public NinePiece? MenuMenuFrame { get; set; }

    /// <summary>主菜单的一项：载入游戏、新的游戏、设置；字由字体画</summary>
    /// <remarks>16×16；九宫格 左 6 上 6 右 6 下 6；放一行字至少高 28；同一件的几态：normal、focus、pressed、disabled；来源：切。</remarks>
    [Export]
    public NinePiece? MenuMenuItemNormal { get; set; }

    /// <summary>主菜单的一项：载入游戏、新的游戏、设置；字由字体画</summary>
    /// <remarks>16×16；九宫格 左 6 上 6 右 6 下 6；放一行字至少高 28；同一件的几态：normal、focus、pressed、disabled；来源：派生。</remarks>
    [Export]
    public NinePiece? MenuMenuItemFocus { get; set; }

    /// <summary>主菜单的一项：载入游戏、新的游戏、设置；字由字体画</summary>
    /// <remarks>16×16；九宫格 左 6 上 6 右 6 下 6；放一行字至少高 28；同一件的几态：normal、focus、pressed、disabled；来源：派生。</remarks>
    [Export]
    public NinePiece? MenuMenuItemPressed { get; set; }

    /// <summary>主菜单的一项：载入游戏、新的游戏、设置；字由字体画</summary>
    /// <remarks>16×16；九宫格 左 6 上 6 右 6 下 6；放一行字至少高 28；同一件的几态：normal、focus、pressed、disabled；来源：派生。</remarks>
    [Export]
    public NinePiece? MenuMenuItemDisabled { get; set; }

    /// <summary>键盘上任何一个键：框是这张，键名由字体写在里面</summary>
    /// <remarks>12×16；九宫格 左 4 上 0 右 4 下 0；来源：手画。</remarks>
    [ExportGroup("glyph", "Glyph")]
    [Export]
    public NinePiece? GlyphKeycap { get; set; }

    /// <summary>鼠标键</summary>
    /// <remarks>16×16；来源：手画。</remarks>
    [Export]
    public Texture2D? GlyphMouseLeft { get; set; }

    /// <summary>鼠标键</summary>
    /// <remarks>16×16；来源：手画。</remarks>
    [Export]
    public Texture2D? GlyphMouseRight { get; set; }

    /// <summary>鼠标键</summary>
    /// <remarks>16×16；来源：手画。</remarks>
    [Export]
    public Texture2D? GlyphMouseMiddle { get; set; }

    /// <summary>数字键（随身栏换格那一排）</summary>
    /// <remarks>16×16；来源：切。</remarks>
    [Export]
    public Texture2D? GlyphKeyDigit0 { get; set; }

    /// <summary>数字键（随身栏换格那一排）</summary>
    /// <remarks>16×16；来源：切。</remarks>
    [Export]
    public Texture2D? GlyphKeyDigit1 { get; set; }

    /// <summary>数字键（随身栏换格那一排）</summary>
    /// <remarks>16×16；来源：切。</remarks>
    [Export]
    public Texture2D? GlyphKeyDigit2 { get; set; }

    /// <summary>数字键（随身栏换格那一排）</summary>
    /// <remarks>16×16；来源：切。</remarks>
    [Export]
    public Texture2D? GlyphKeyDigit3 { get; set; }

    /// <summary>数字键（随身栏换格那一排）</summary>
    /// <remarks>16×16；来源：切。</remarks>
    [Export]
    public Texture2D? GlyphKeyDigit4 { get; set; }

    /// <summary>数字键（随身栏换格那一排）</summary>
    /// <remarks>16×16；来源：切。</remarks>
    [Export]
    public Texture2D? GlyphKeyDigit5 { get; set; }

    /// <summary>数字键（随身栏换格那一排）</summary>
    /// <remarks>16×16；来源：切。</remarks>
    [Export]
    public Texture2D? GlyphKeyDigit6 { get; set; }

    /// <summary>数字键（随身栏换格那一排）</summary>
    /// <remarks>16×16；来源：切。</remarks>
    [Export]
    public Texture2D? GlyphKeyDigit7 { get; set; }

    /// <summary>数字键（随身栏换格那一排）</summary>
    /// <remarks>16×16；来源：切。</remarks>
    [Export]
    public Texture2D? GlyphKeyDigit8 { get; set; }

    /// <summary>数字键（随身栏换格那一排）</summary>
    /// <remarks>16×16；来源：切。</remarks>
    [Export]
    public Texture2D? GlyphKeyDigit9 { get; set; }

    /// <summary>每一格填了什么，给载入核对用：分组、名字、那张图、九宫格那一格（不是九宫格件的是 <c>null</c>）。</summary>
    internal IEnumerable<(string Group, string Name, Texture2D? Texture, NinePiece? Nine)> Cells()
    {
        yield return ("kit", "frame_thick_dark", KitFrameThickDark?.Texture, KitFrameThickDark);
        yield return ("kit", "parchment", KitParchment?.Texture, null);
        yield return ("kit", "inner_panel", KitInnerPanel?.Texture, KitInnerPanel);
        yield return ("kit", "box_title", KitBoxTitle?.Texture, KitBoxTitle);
        yield return ("kit", "frame_thin_light", KitFrameThinLight?.Texture, KitFrameThinLight);
        yield return ("kit", "frame_thin_dark", KitFrameThinDark?.Texture, KitFrameThinDark);
        yield return ("kit", "popup_dark", KitPopupDark?.Texture, KitPopupDark);
        yield return ("kit", "ribbon", KitRibbon?.Texture, KitRibbon);
        yield return ("kit", "divider_h", KitDividerH?.Texture, KitDividerH);
        yield return ("kit", "divider_v", KitDividerV?.Texture, KitDividerV);
        yield return ("kit", "divider_h_light", KitDividerHLight?.Texture, KitDividerHLight);
        yield return ("kit", "divider_v_light", KitDividerVLight?.Texture, KitDividerVLight);
        yield return ("kit", "divider_line_left", KitDividerLineLeft?.Texture, KitDividerLineLeft);
        yield return ("kit", "divider_line_center", KitDividerLineCenter, null);
        yield return ("kit", "divider_line_right", KitDividerLineRight?.Texture, KitDividerLineRight);
        yield return ("kit", "button_normal", KitButtonNormal?.Texture, KitButtonNormal);
        yield return ("kit", "button_focus", KitButtonFocus?.Texture, KitButtonFocus);
        yield return ("kit", "button_pressed", KitButtonPressed?.Texture, KitButtonPressed);
        yield return ("kit", "button_disabled", KitButtonDisabled?.Texture, KitButtonDisabled);
        yield return ("kit", "iconbutton_normal", KitIconbuttonNormal, null);
        yield return ("kit", "iconbutton_focus", KitIconbuttonFocus, null);
        yield return ("kit", "iconbutton_pressed", KitIconbuttonPressed, null);
        yield return ("kit", "button_icon_arrow_left", KitButtonIconArrowLeft, null);
        yield return ("kit", "button_icon_arrow_right", KitButtonIconArrowRight, null);
        yield return ("kit", "button_icon_close", KitButtonIconClose, null);
        yield return ("kit", "button_icon_confirm", KitButtonIconConfirm, null);
        yield return ("kit", "button_icon_pause", KitButtonIconPause, null);
        yield return ("kit", "button_icon_mail", KitButtonIconMail, null);
        yield return ("kit", "button_icon_menu", KitButtonIconMenu, null);
        yield return ("kit", "button_icon_settings", KitButtonIconSettings, null);
        yield return ("kit", "button_icon_sound_off", KitButtonIconSoundOff, null);
        yield return ("kit", "button_icon_sound_on", KitButtonIconSoundOn, null);
        yield return ("kit", "button_icon_help", KitButtonIconHelp, null);
        yield return ("kit", "button_icon_minus", KitButtonIconMinus, null);
        yield return ("kit", "button_icon_plus", KitButtonIconPlus, null);
        yield return ("kit", "button_icon_lock", KitButtonIconLock, null);
        yield return ("kit", "button_icon_unlock", KitButtonIconUnlock, null);
        yield return ("kit", "button_icon_star", KitButtonIconStar, null);
        yield return ("kit", "button_icon_arrow_up", KitButtonIconArrowUp, null);
        yield return ("kit", "button_icon_arrow_down", KitButtonIconArrowDown, null);
        yield return ("kit", "button_icon_alert", KitButtonIconAlert, null);
        yield return ("kit", "button_icon_play", KitButtonIconPlay, null);
        yield return ("kit", "button_icon_refresh", KitButtonIconRefresh, null);
        yield return ("kit", "button_icon_fast_forward", KitButtonIconFastForward, null);
        yield return ("kit", "button_icon_music", KitButtonIconMusic, null);
        yield return ("kit", "button_icon_trash", KitButtonIconTrash, null);
        yield return ("kit", "button_icon_shop", KitButtonIconShop, null);
        yield return ("kit", "button_icon_energy", KitButtonIconEnergy, null);
        yield return ("kit", "button_icon_trophy", KitButtonIconTrophy, null);
        yield return ("kit", "button_icon_camera", KitButtonIconCamera, null);
        yield return ("kit", "button_icon_gift", KitButtonIconGift, null);
        yield return ("kit", "button_icon_stats", KitButtonIconStats, null);
        yield return ("kit", "button_icon_battery", KitButtonIconBattery, null);
        yield return ("kit", "button_icon_skip", KitButtonIconSkip, null);
        yield return ("kit", "check_off", KitCheckOff, null);
        yield return ("kit", "check_on", KitCheckOn, null);
        yield return ("kit", "text_field", KitTextField?.Texture, KitTextField);
        yield return ("kit", "text_field_focus", KitTextFieldFocus?.Texture, KitTextFieldFocus);
        yield return ("kit", "slot_normal", KitSlotNormal?.Texture, KitSlotNormal);
        yield return ("kit", "slot_disabled", KitSlotDisabled?.Texture, KitSlotDisabled);
        yield return ("kit", "slot_held", KitSlotHeld?.Texture, KitSlotHeld);
        yield return ("kit", "slot_locked", KitSlotLocked, null);
        yield return ("kit", "slot_focus", KitSlotFocus?.Texture, KitSlotFocus);
        yield return ("kit", "rarity_edge", KitRarityEdge?.Texture, KitRarityEdge);
        yield return ("kit", "socket_open", KitSocketOpen, null);
        yield return ("kit", "socket_locked", KitSocketLocked, null);
        yield return ("kit", "pip", KitPip, null);
        yield return ("kit", "pip_large", KitPipLarge, null);
        yield return ("kit", "star_fill", KitStarFill, null);
        yield return ("kit", "star_line", KitStarLine, null);
        yield return ("kit", "heart_empty", KitHeartEmpty, null);
        yield return ("kit", "heart_full", KitHeartFull, null);
        yield return ("kit", "heart_entrust_empty", KitHeartEntrustEmpty, null);
        yield return ("kit", "heart_entrust_full", KitHeartEntrustFull, null);
        yield return ("kit", "pip_enhance_empty", KitPipEnhanceEmpty, null);
        yield return ("kit", "pip_enhance_full", KitPipEnhanceFull, null);
        yield return ("kit", "tab_normal", KitTabNormal?.Texture, KitTabNormal);
        yield return ("kit", "tab_selected", KitTabSelected?.Texture, KitTabSelected);
        yield return ("kit", "tab_disabled", KitTabDisabled?.Texture, KitTabDisabled);
        yield return ("kit", "tab_focus", KitTabFocus?.Texture, KitTabFocus);
        yield return ("kit", "row_selected", KitRowSelected?.Texture, KitRowSelected);
        yield return ("kit", "row_focus", KitRowFocus?.Texture, KitRowFocus);
        yield return ("kit", "slider_track", KitSliderTrack?.Texture, KitSliderTrack);
        yield return ("kit", "slider_fill", KitSliderFill?.Texture, KitSliderFill);
        yield return ("kit", "slider_knob", KitSliderKnob, null);
        yield return ("kit", "vslider_track", KitVsliderTrack?.Texture, KitVsliderTrack);
        yield return ("kit", "vslider_fill", KitVsliderFill?.Texture, KitVsliderFill);
        yield return ("kit", "vslider_knob", KitVsliderKnob, null);
        yield return ("kit", "scroll_up", KitScrollUp, null);
        yield return ("kit", "scroll_down", KitScrollDown, null);
        yield return ("kit", "scroll_track", KitScrollTrack?.Texture, KitScrollTrack);
        yield return ("kit", "scroll_knob", KitScrollKnob?.Texture, KitScrollKnob);
        yield return ("kit", "scroll_slim_track", KitScrollSlimTrack?.Texture, KitScrollSlimTrack);
        yield return ("kit", "scroll_slim_knob", KitScrollSlimKnob?.Texture, KitScrollSlimKnob);
        yield return ("kit", "font_mini", KitFontMini, null);
        yield return ("kit", "font_digits", KitFontDigits, null);
        yield return ("kit", "cursor_arrow", KitCursorArrow, null);
        yield return ("kit", "cursor_hand", KitCursorHand, null);
        yield return ("kit", "cursor_blocked", KitCursorBlocked, null);
        yield return ("kit", "mini_cursor", KitMiniCursor, null);
        yield return ("kit", "mini_right", KitMiniRight, null);
        yield return ("kit", "mini_left", KitMiniLeft, null);
        yield return ("kit", "mini_up", KitMiniUp, null);
        yield return ("kit", "mini_down", KitMiniDown, null);
        yield return ("kit", "mini_more", KitMiniMore, null);
        yield return ("kit", "mini_plus", KitMiniPlus, null);
        yield return ("kit", "mini_minus", KitMiniMinus, null);
        yield return ("kit", "mini_lock", KitMiniLock, null);
        yield return ("kit", "mini_done", KitMiniDone, null);
        yield return ("kit", "mini_free", KitMiniFree, null);
        yield return ("kit", "mini_unpaid", KitMiniUnpaid, null);
        yield return ("kit", "mini_irreversible", KitMiniIrreversible, null);
        yield return ("hud", "slot_normal", HudSlotNormal, null);
        yield return ("hud", "slot_focus", HudSlotFocus, null);
        yield return ("hud", "slot_selected", HudSlotSelected, null);
        yield return ("hud", "slot_disabled", HudSlotDisabled, null);
        yield return ("hud", "bars_toggle_normal", HudBarsToggleNormal, null);
        yield return ("hud", "bars_toggle_focus", HudBarsToggleFocus, null);
        yield return ("hud", "bars_toggle_pressed", HudBarsTogglePressed, null);
        yield return ("hud", "speed1_normal", HudSpeed1Normal, null);
        yield return ("hud", "speed1_focus", HudSpeed1Focus, null);
        yield return ("hud", "speed1_pressed", HudSpeed1Pressed, null);
        yield return ("hud", "speed2_normal", HudSpeed2Normal, null);
        yield return ("hud", "speed2_focus", HudSpeed2Focus, null);
        yield return ("hud", "speed2_pressed", HudSpeed2Pressed, null);
        yield return ("hud", "speed3_normal", HudSpeed3Normal, null);
        yield return ("hud", "speed3_focus", HudSpeed3Focus, null);
        yield return ("hud", "speed3_pressed", HudSpeed3Pressed, null);
        yield return ("hud", "gauge_track", HudGaugeTrack?.Texture, HudGaugeTrack);
        yield return ("hud", "gauge_fill_hp", HudGaugeFillHp, null);
        yield return ("hud", "gauge_fill_mp", HudGaugeFillMp, null);
        yield return ("hud", "gauge_fill_ap", HudGaugeFillAp, null);
        yield return ("hud", "gauge_fill_xp", HudGaugeFillXp, null);
        yield return ("hud", "vigor_tube_fill", HudVigorTubeFill, null);
        yield return ("hud", "bar_fill_hp", HudBarFillHp, null);
        yield return ("hud", "bar_fill_mp", HudBarFillMp, null);
        yield return ("hud", "bar_fill_ap", HudBarFillAp, null);
        yield return ("hud", "bar_fill_xp", HudBarFillXp, null);
        yield return ("hud", "bar_track", HudBarTrack?.Texture, HudBarTrack);
        yield return ("hud", "skill_bars", HudSkillBars, null);
        yield return ("hud", "page_up_normal", HudPageUpNormal, null);
        yield return ("hud", "page_up_focus", HudPageUpFocus, null);
        yield return ("hud", "page_up_pressed", HudPageUpPressed, null);
        yield return ("hud", "page_down_normal", HudPageDownNormal, null);
        yield return ("hud", "page_down_focus", HudPageDownFocus, null);
        yield return ("hud", "page_down_pressed", HudPageDownPressed, null);
        yield return ("hud", "vbar_track", HudVbarTrack?.Texture, HudVbarTrack);
        yield return ("hud", "vbar_fill", HudVbarFill, null);
        yield return ("hud", "gauge_icon_hp", HudGaugeIconHp, null);
        yield return ("hud", "gauge_icon_mp", HudGaugeIconMp, null);
        yield return ("hud", "gauge_icon_vigor", HudGaugeIconVigor, null);
        yield return ("hud", "objective", HudObjective, null);
        yield return ("hud", "down_mark", HudDownMark, null);
        yield return ("hud", "portrait_frame", HudPortraitFrame?.Texture, HudPortraitFrame);
        yield return ("hud", "day_panel", HudDayPanel, null);
        yield return ("hud", "battle_info_panel", HudBattleInfoPanel, null);
        yield return ("hud", "battle_info_panel_no_trait", HudBattleInfoPanelNoTrait, null);
        yield return ("world", "ring_cast", WorldRingCast, null);
        yield return ("world", "ring_cast_fill", WorldRingCastFill, null);
        yield return ("world", "cell_usable", WorldCellUsable?.Texture, WorldCellUsable);
        yield return ("world", "cell_blocked", WorldCellBlocked?.Texture, WorldCellBlocked);
        yield return ("world", "bubble", WorldBubble?.Texture, WorldBubble);
        yield return ("world", "bubble_tail", WorldBubbleTail, null);
        yield return ("world", "hint_frame", WorldHintFrame?.Texture, WorldHintFrame);
        yield return ("world", "hint_icon", WorldHintIcon, null);
        yield return ("world", "immune", WorldImmune, null);
        yield return ("world", "device_nofuel", WorldDeviceNofuel, null);
        yield return ("world", "device_working", WorldDeviceWorking, null);
        yield return ("world", "device_done", WorldDeviceDone, null);
        yield return ("world", "place_ok", WorldPlaceOk, null);
        yield return ("world", "place_blocked", WorldPlaceBlocked, null);
        yield return ("world", "place_door", WorldPlaceDoor, null);
        yield return ("world", "place_occupied", WorldPlaceOccupied, null);
        yield return ("panel", "attr_level", PanelAttrLevel, null);
        yield return ("panel", "attr_str", PanelAttrStr, null);
        yield return ("panel", "attr_int", PanelAttrInt, null);
        yield return ("panel", "attr_agi", PanelAttrAgi, null);
        yield return ("panel", "attr_con", PanelAttrCon, null);
        yield return ("panel", "attr_point", PanelAttrPoint, null);
        yield return ("panel", "map_here", PanelMapHere, null);
        yield return ("panel", "map_blocked", PanelMapBlocked, null);
        yield return ("panel", "result_success", PanelResultSuccess, null);
        yield return ("panel", "result_retreat", PanelResultRetreat, null);
        yield return ("panel", "result_fail", PanelResultFail, null);
        yield return ("panel", "node_quest", PanelNodeQuest, null);
        yield return ("panel", "node_cutscene", PanelNodeCutscene, null);
        yield return ("panel", "codex_unknown", PanelCodexUnknown, null);
        yield return ("panel", "coin", PanelCoin, null);
        yield return ("tab", "character", TabCharacter, null);
        yield return ("tab", "character_disabled", TabCharacterDisabled, null);
        yield return ("tab", "students", TabStudents, null);
        yield return ("tab", "students_disabled", TabStudentsDisabled, null);
        yield return ("tab", "backpack", TabBackpack, null);
        yield return ("tab", "backpack_disabled", TabBackpackDisabled, null);
        yield return ("tab", "quests", TabQuests, null);
        yield return ("tab", "quests_disabled", TabQuestsDisabled, null);
        yield return ("tab", "map", TabMap, null);
        yield return ("tab", "map_disabled", TabMapDisabled, null);
        yield return ("tab", "relations", TabRelations, null);
        yield return ("tab", "relations_disabled", TabRelationsDisabled, null);
        yield return ("tab", "codex", TabCodex, null);
        yield return ("tab", "codex_disabled", TabCodexDisabled, null);
        yield return ("tab", "business", TabBusiness, null);
        yield return ("tab", "business_disabled", TabBusinessDisabled, null);
        yield return ("menu", "menu_frame", MenuMenuFrame?.Texture, MenuMenuFrame);
        yield return ("menu", "menu_item_normal", MenuMenuItemNormal?.Texture, MenuMenuItemNormal);
        yield return ("menu", "menu_item_focus", MenuMenuItemFocus?.Texture, MenuMenuItemFocus);
        yield return ("menu", "menu_item_pressed", MenuMenuItemPressed?.Texture, MenuMenuItemPressed);
        yield return ("menu", "menu_item_disabled", MenuMenuItemDisabled?.Texture, MenuMenuItemDisabled);
        yield return ("glyph", "keycap", GlyphKeycap?.Texture, GlyphKeycap);
        yield return ("glyph", "mouse_left", GlyphMouseLeft, null);
        yield return ("glyph", "mouse_right", GlyphMouseRight, null);
        yield return ("glyph", "mouse_middle", GlyphMouseMiddle, null);
        yield return ("glyph", "key_digit_0", GlyphKeyDigit0, null);
        yield return ("glyph", "key_digit_1", GlyphKeyDigit1, null);
        yield return ("glyph", "key_digit_2", GlyphKeyDigit2, null);
        yield return ("glyph", "key_digit_3", GlyphKeyDigit3, null);
        yield return ("glyph", "key_digit_4", GlyphKeyDigit4, null);
        yield return ("glyph", "key_digit_5", GlyphKeyDigit5, null);
        yield return ("glyph", "key_digit_6", GlyphKeyDigit6, null);
        yield return ("glyph", "key_digit_7", GlyphKeyDigit7, null);
        yield return ("glyph", "key_digit_8", GlyphKeyDigit8, null);
        yield return ("glyph", "key_digit_9", GlyphKeyDigit9, null);
    }
}
