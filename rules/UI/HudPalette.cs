namespace Tinderhearth.Rules.UI;

/// <summary>
/// 一个不透明的颜色：色板里的一档。规则层不引用 Godot，所以自己定一个，翻译成引擎颜色的那一步在引擎层。
/// </summary>
/// <remarks>色板只记颜色、不记透明度，所以这里也没有那一格；要半透明的地方（护罩那一份材质）在引擎那一侧另填。</remarks>
public readonly record struct PixelColor(byte R, byte G, byte B)
{
    /// <summary>从 <c>0xRRGGBB</c> 造一个。</summary>
    public static PixelColor FromHex(uint rgb) =>
        new((byte)(rgb >> 16), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF));

    /// <summary>写成 <c>#RRGGBB</c>，给日志与测试比对用。</summary>
    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";
}

/// <summary>
/// 色板里的一档：代码仓 <c>assets/self-drawn/palette.gpl</c> 里那一项的名字，加它的色值。
/// </summary>
/// <remarks>
/// 值抄在代码里：这几档是静态的，搭主题与 HUD 那一刻就要用，而读色板（<see cref="Palette"/>）是内容载入那一步的事。
/// 色板随发行包走（物品档位按项名声明显示色，载入时要查），所以改成运行时查表做得到，代价是把色板传进每一处用色的
/// 地方。抄一份就多一个家，所以由测试拿名字去色板里逐项对（<c>tests/UI/PaletteTests.cs</c>）—— 色板改了值而这里没跟，
/// 或者名字拼错，那条测试点名报出是哪一档。
///
/// 能直接当 <see cref="PixelColor"/> 用：名字只给测试核对，用色的地方不必管它。
/// </remarks>
/// <param name="Name">色板里那一项的名字，例如 <c>sky 5</c>。</param>
/// <param name="Color">它的色值，必须与色板里那一项一致。</param>
public readonly record struct PaletteEntry(string Name, PixelColor Color)
{
    /// <summary>取色值。</summary>
    public static implicit operator PixelColor(PaletteEntry entry) => entry.Color;
}

/// <summary>
/// 代码里设的颜色，只在这一处。
/// </summary>
/// <remarks>
/// 每一个都是 <see cref="PaletteEntry"/>：按名字取色板里的一项，取的是哪一档就写在下面各项上；
/// 有测试判这里没有不带项名的颜色。资源条（头顶的血条与基地那支精力）与格子角上的
/// 迷你字都是作者画的、不染色，所以这里没有它们的颜色。
///
/// 正文、次要与强调取的是离判 12px 中文可读性那组配色（设计仓 tools/font-preview/main.gd）最近的一档；换色之后实机看过，
/// HUD 与游戏菜单的字在暖炭底上读得清。改这几档要再实机看一遍：读不读得清只有眼睛判得了。
/// </remarks>
public static class HudPalette
{
    /// <summary>正文。色板 <c>sky 5</c>：深底上的字色。</summary>
    public static PaletteEntry Ink { get; } = new("sky 5", PixelColor.FromHex(0xE3DBCC));

    /// <summary>次要信息：不可用按钮的字、未命中的那个字。色板 <c>stone 4</c>。</summary>
    public static PaletteEntry Dim { get; } = new("stone 4", PixelColor.FromHex(0x92897B));

    /// <summary>浅底上灰着的字：委托板上接不了的那一条。色板 <c>stone 3</c>。</summary>
    /// <remarks>
    /// 比 <see cref="Dim"/> 深一档：羊皮纸的 <c>soil 8</c> 上 <c>stone 4</c> 只有 2.1:1，灰着的那一条也要读得出是什么委托，<c>stone 3</c> 是 3.3:1、仍看得出灰。
    /// 灰着的控件不受 4.5:1 那条管（设计仓 production/界面绘制约定.md 的「排版：间距、行宽、行距与字色」一节）。
    /// </remarks>
    public static PaletteEntry PaperDim { get; } = new("stone 3", PixelColor.FromHex(0x6F675B));

    /// <summary>
    /// 强调：暴击的伤害数字、战斗格子上轮到谁与要走的路。色板 <c>ember 4</c>。
    /// </summary>
    public static PaletteEntry Hot { get; } = new("ember 4", PixelColor.FromHex(0xD99240));

    /// <summary>治疗的数字：回了多少 HP。色板 <c>gemgreen 3.5</c>。</summary>
    /// <remarks>
    /// 加成为正的那一族（设计仓 production/界面绘制约定.md 的「排版：间距、行宽、行距与字色」：浅底上取 <c>gemgreen 1</c>），
    /// 画在讨伐的地面上，所以取亮的那一头。偏青的绿，与偏黄的 <c>poison</c>（毒）分得开；是先挑的一档，作者实机看了再定。
    /// </remarks>
    public static PaletteEntry Heal { get; } = new("gemgreen 3.5", PixelColor.FromHex(0x7FD7B9));

    /// <summary>「屏障」挡下的那一截冒的「挡 N」。色板 <c>spirit 4</c>：灵能那一条，与护罩同一种蓝，画在讨伐的地面上，取亮的那一头。</summary>
    public static PaletteEntry Barrier { get; } = new("spirit 4", PixelColor.FromHex(0x8FDAFA));

    /// <summary>浅底上的正文：羊皮纸、说明框、按键提示的键帽。色板 <c>rust 1</c>。</summary>
    public static PaletteEntry PaperInk { get; } = new("rust 1", PixelColor.FromHex(0x3D1714));

    /// <summary>浅底上次要的字：背包页右边那一列名字下面那几行与物品的描述。色板 <c>ember 1</c>，在内容区羊皮纸的 <c>soil 8</c> 上 7.6:1。</summary>
    /// <remarks>出处是设计仓 production/界面绘制约定.md「排版：间距、行宽、行距与字色」那张字色表的「表头、次要的字」那一行。</remarks>
    public static PaletteEntry PaperSoft { get; } = new("ember 1", PixelColor.FromHex(0x592017));

    /// <summary>带字按钮与选中的子页签上的字，按钮按下那一态也够亮。色板 <c>outline 1</c>。</summary>
    public static PaletteEntry ButtonInk { get; } = new("outline 1", PixelColor.FromHex(0x0A0815));

    /// <summary>出征打输了那一下黑屏：一整屏不透明、一下盖上一下揭开，不渐变。色板 <c>outline 1</c>，与加载页的底同一档。</summary>
    public static PaletteEntry Blackout { get; } = new("outline 1", PixelColor.FromHex(0x0A0815));

    /// <summary>
    /// 浅底上文案里标出来的那一段（<see cref="Foundation.Text.TextMarkup"/>）：战斗日志与技能说明里技能与状态的名字。色板 <c>gemblue 1</c>。
    /// </summary>
    /// <remarks>
    /// 强调色只有这一个，几种标记都画它（设计仓 decisions/ADR-0028-文案里的强调写成语义标记.md 的第三条）。避开了加成的正负那两种颜色
    /// （浅底上的绿与红），在羊皮纸与说明框的 <c>soil 8</c> 上 6.61:1。
    /// </remarks>
    public static PaletteEntry PaperEmphasis { get; } = new("gemblue 1", PixelColor.FromHex(0x083294));

    /// <summary>没选中的子页签上的字（底是 <c>ember 1.5</c>）。色板 <c>soil 8</c>。</summary>
    public static PaletteEntry SubTabInk { get; } = new("soil 8", PixelColor.FromHex(0xDCC68F));

    /// <summary><c>ember 2.5</c> 那一档底上的字：深色小弹层（顶层页签的名字）、悬停与焦点那一态的子页签。色板 <c>highlight 2</c>，5.6:1。</summary>
    /// <remarks>正文那一档 <c>sky 5</c> 在 <c>ember 2.5</c> 上只有 4.1:1，到不了 4.5:1。</remarks>
    public static PaletteEntry PopupInk { get; } = new("highlight 2", PixelColor.FromHex(0xFFFFFF));

    /// <summary>
    /// 资源条槽里放填充的那一片的颜色。色板 <c>rust 2</c>。它不拿来画：代码按它认出那一片，核对填充摆的位置（<see cref="GaugeChannelCheck"/>）。
    /// </summary>
    /// <remarks>
    /// 作者重画那张槽时，放填充的那一片要照旧是这一档；换了档，载入时认不出那一片，当场报错。
    /// </remarks>
    public static PaletteEntry GaugeChannel { get; } = new("rust 2", PixelColor.FromHex(0x562C26));

    /// <summary>
    /// 冷却中的技能图标压暗到几成亮：图标照原样画，每个颜色乘这个数，上面正中写还要冷却几回合（讨伐那一屏的技能栏）。
    /// </summary>
    public const float CooldownBrightness = 0.4f;
}
