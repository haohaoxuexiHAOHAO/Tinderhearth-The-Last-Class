using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 像素字体与主题的接线：装好全局字体与一份主题，并把字体那几项导入属性读回来核一遍。
/// </summary>
/// <remarks>
/// 这里是核对、不是设置：真正生效的设置在
/// <c>assets/fonts/fusion-pixel-12px-proportional-zh_hans.ttf.import</c> 的 <c>[params]</c> 段，
/// 期望值在 <see cref="PixelFont"/>。两边分开放才能互相对照，核完逐项打进启动日志。
///
/// 这里面每一项错了都不报错：抗锯齿一开，12px 中文多出一圈半透明脏边；
/// <c>allow_system_fallback</c> 一开，缺字悄悄换成系统中文字体，而且每台机器表现不同 ——
/// 那种毛病在自己机器上永远看不到。
///
/// 字号与行高不在这里定，在 <see cref="UIMetrics"/>；配色也不在这里，在
/// <see cref="HudPalette"/>。本类只负责把它们装进 <see cref="Theme"/>。
/// </remarks>
public static class PixelTheme
{
    /// <summary>一项属性的核对结果。</summary>
    /// <param name="Name">属性名，与导入设置里那一项同名。</param>
    /// <param name="Expected">期望值（<see cref="PixelFont"/>）。</param>
    /// <param name="Actual">引擎自报的实际值。</param>
    public sealed record Check(string Name, string Expected, string Actual)
    {
        /// <summary>对上了没有。</summary>
        public bool Ok => Expected == Actual;
    }

    /// <summary>游戏菜单顶层页签那一种按钮（只有图标）。</summary>
    public const string GameMenuTab = "GameMenuTab";

    /// <summary>游戏菜单子页签那一种按钮（只有字）。</summary>
    public const string GameMenuSubTab = "GameMenuSubTab";

    /// <summary>游戏菜单外壳那一圈厚框。</summary>
    public const string GameMenuFrame = "GameMenuFrame";

    /// <summary>面板里的内容区：子页签下面那一大块浅底，作者画的羊皮纸。</summary>
    public const string ContentInset = "ContentInset";

    /// <summary>装格子的底板（作者画的 inner-panel）：背包、货物箱、订货与收购页上格子那一片。</summary>
    public const string BagFrame = "BagFrame";

    /// <summary>压在面板上的弹窗（丢弃之前那一问）：底是羊皮纸，框里的字用浅底上的深字。</summary>
    public const string DialogFrame = "DialogFrame";

    /// <summary>右键网格里一样东西弹出的小菜单那一圈外框。</summary>
    public const string MenuFrame = "MenuFrame";

    /// <summary>那个小菜单里的一项。</summary>
    public const string MenuItem = "MenuItem";

    /// <summary>浅底上的字。</summary>
    public const string PaperLabel = "PaperLabel";

    /// <summary>游戏菜单顶层页签名字的那个小窗。</summary>
    public const string GameMenuTabName = "GameMenuTabName";

    /// <summary>深色小弹层上的字：页签名字那个小窗里那一行。</summary>
    public const string PopupLabel = "PopupLabel";

    /// <summary>浅底上灰着的字：委托板上接不了的那一条。</summary>
    public const string PaperLabelDim = "PaperLabelDim";

    /// <summary>浅底上次要的字：背包页右边那一列名字下面那几行。</summary>
    public const string PaperLabelSoft = "PaperLabelSoft";

    /// <summary>委托板上一条：整块是一个按钮，平时什么都不画，鼠标指着或焦点停着时画一圈亮边。</summary>
    public const string BoardRow = "BoardRow";

    /// <summary>
    /// 装好主题：把像素字体设成全局回退字体，并用素材资源里的图组装按钮、页签与面板的样子。
    /// </summary>
    /// <remarks>
    /// 用 <see cref="ThemeDB.FallbackFont"/> 而不是只给每个界面挂 <see cref="Theme"/>：回退字体
    /// 是全局的，于是忘了挂主题的 Control 也拿到像素字体，而不是悄悄退回引擎默认字体。忘挂主题
    /// 不报错，这一条就是为了让它不必靠记性。
    ///
    /// 主题项由代码按素材资源组装，不在主题编辑器里手敲项名：项名敲错不报错，表现只是那一处退回引擎默认的样子。
    /// 九宫格边距读那一格自己的（作者重画边框时在检查器里改），字离框多远是内容边距、从排版单位取，两样分开。
    /// 几种页签、外框与内容区是基于按钮、面板的类型变体，名字在本类的常量里，界面代码按名字取。
    /// </remarks>
    public static Theme Install(UIArt art, out IReadOnlyList<Check> checks)
    {
        ArgumentNullException.ThrowIfNull(art);
        var font = LoadFont();
        checks = Verify(font);

        ThemeDB.FallbackFont = font;
        ThemeDB.FallbackFontSize = UIMetrics.FontSize;

        var theme = new Theme
        {
            DefaultFont = font,
            DefaultFontSize = UIMetrics.FontSize,
        };

        // 只设当前真用到的几项，不预设一整套：没有界面在用的主题项是猜出来的，
        // 而猜错的默认值会在将来某个界面上表现成「这颜色不知道从哪来的」。
        theme.SetColor("font_color", "Label", Ink);

        // 带字的按钮：作者画的四张，悬停与焦点同一张（界面绘制约定）。字摆在按钮面上、不压下面那截厚边，按下那一态
        // 往下挪一像素（ButtonLayout）。字取 outline 1，按下那一态也读得清；不可用那一态取次要色（SetFontColors）。
        // 焦点那一张是盖在当前那一态上面画的，所以带焦点时按下那一态看不出来；手柄按下那一下很短，先这样。
        var focused = ButtonBox(art.KitButtonFocus, 0);
        SetButton(theme, "Button", normal: ButtonBox(art.KitButtonNormal, 0), hover: focused, focus: focused,
            pressed: ButtonBox(art.KitButtonPressed, ButtonLayout.PressedShift),
            disabled: ButtonBox(art.KitButtonDisabled, 0));
        SetFontColors(theme, "Button", ToColor(HudPalette.ButtonInk), ToColor(HudPalette.ButtonInk));

        // 顶层页签：只有图标，作者画的那四张原尺寸贴，图标放在 (2,2)。选中那一态用按下（页签是切换按钮）。
        // 焦点那一态是一整张换了底色的页签，不是一圈框。Godot 的焦点那一格是叠在当前那一态上面画的
        // （Button 的 focus 主题项），一整张叠上去会盖掉选中那一张，所以它放进悬停那一格 —— 悬停是换掉没选中那一张、
        // 不叠。键盘与手柄的焦点由 GameMenuPanel 在焦点进出时照样换，焦点那一格留空。
        theme.SetTypeVariation(GameMenuTab, "Button");
        SetButton(theme, GameMenuTab, normal: TabBox(art.KitTabNormal), hover: TabBox(art.KitTabFocus),
            focus: new StyleBoxEmpty(), pressed: TabBox(art.KitTabSelected), disabled: TabBox(art.KitTabDisabled));
        // 不可用那一态换的是置灰版图标，已经灰了，不再叠引擎默认那层半透明。
        theme.SetColor("icon_disabled_color", GameMenuTab, Colors.White);

        // 子页签：只有字，是同一组页签横着拉宽。字色照每一态的底挑：没选中的配 soil 8，选中的配 outline 1，悬停与焦点的
        // 配 highlight 2，不可用的取次要色。一行字摆在描边里（GameMenuLayout.SubTabTextTop），子页签那一行就是页签那张图的高。
        // 焦点照顶层页签那样换、不叠。
        theme.SetTypeVariation(GameMenuSubTab, "Button");
        SetButton(theme, GameMenuSubTab, normal: SubTabBox(art.KitTabNormal), hover: SubTabBox(art.KitTabFocus),
            focus: new StyleBoxEmpty(), pressed: SubTabBox(art.KitTabSelected), disabled: SubTabBox(art.KitTabDisabled));
        SetFontColors(theme, GameMenuSubTab, ToColor(HudPalette.SubTabInk), ToColor(HudPalette.ButtonInk));
        theme.SetColor("font_hover_color", GameMenuSubTab, ToColor(HudPalette.PopupInk));
        theme.SetColor("font_focus_color", GameMenuSubTab, ToColor(HudPalette.PopupInk));

        // 游戏菜单外壳那一圈厚框，与里面的浅底内容区。内容区是作者画的羊皮纸：边上的装饰随机撒（ParchmentBox）。
        theme.SetTypeVariation(GameMenuFrame, "PanelContainer");
        theme.SetStylebox("panel", GameMenuFrame, Box(art.KitFrameThickDark, GameMenuLayout.FramePadding,
            GameMenuLayout.FramePadding));
        theme.SetTypeVariation(ContentInset, "PanelContainer");
        theme.SetStylebox("panel", ContentInset,
            ParchmentBox.From(art.KitParchment, GameMenuLayout.InsetPadding, GameMenuLayout.InsetPadding));

        // 背包那几页的格子放在一块底板上（作者画的 inner-panel）；底板的边到格子多远照背包页的排法。
        theme.SetTypeVariation(BagFrame, "PanelContainer");
        theme.SetStylebox("panel", BagFrame, Box(art.KitInnerPanel, BagPageLayout.FramePadding, BagPageLayout.FramePadding));

        // 压在面板上的弹窗也是羊皮纸，与游戏菜单外框同一档内边距。
        theme.SetTypeVariation(DialogFrame, "PanelContainer");
        theme.SetStylebox("panel", DialogFrame,
            ParchmentBox.From(art.KitParchment, GameMenuLayout.FramePadding, GameMenuLayout.FramePadding));

        theme.SetTypeVariation(PaperLabel, "Label");
        theme.SetColor("font_color", PaperLabel, ToColor(HudPalette.PaperInk));

        // 接不了的那一条灰着，取浅底上灰着的那一档。
        theme.SetTypeVariation(PaperLabelDim, "Label");
        theme.SetColor("font_color", PaperLabelDim, ToColor(HudPalette.PaperDim));

        // 次要的字：背包页右边那一列名字下面那几行。
        theme.SetTypeVariation(PaperLabelSoft, "Label");
        theme.SetColor("font_color", PaperLabelSoft, ToColor(HudPalette.PaperSoft));

        // 委托板与准备页上一条：整块是一个盖在字上面的按钮，平时什么都不画，鼠标指着或焦点停着时画列表行悬停那一圈边
        // （作者画的 list-row-hover，横竖都拉得开）。按下与悬停也一样：选中那一行的底不透明，盖上去就看不见字了，
        // 点下去又是打开别的东西，用不着另一态。接不了的那一条什么都不画。
        var ring = Box(art.KitRowFocus, 0, 0);
        theme.SetTypeVariation(BoardRow, "Button");
        SetButton(theme, BoardRow, normal: new StyleBoxEmpty(), hover: ring, focus: ring, pressed: ring,
            disabled: new StyleBoxEmpty());

        // 页签名字的小窗：顶层页签只画了图标，名字在停留之后弹出来。底是作者画的深色小弹层，里面的字取那张底上
        // 到得了 4.5:1 的那一档（HudPalette.PopupInk）。
        var tabNamePad = GameMenuLayout.TabNamePadding;
        theme.SetTypeVariation(GameMenuTabName, "PanelContainer");
        theme.SetStylebox("panel", GameMenuTabName, Box(art.KitPopupDark, tabNamePad, tabNamePad));
        theme.SetTypeVariation(PopupLabel, "Label");
        theme.SetColor("font_color", PopupLabel, ToColor(HudPalette.PopupInk));

        // 右键网格里一样东西弹出的小菜单：作者画的主菜单那一列的外框与每一项四态，悬停与焦点同一张（ItemMenuLayout）。
        // 项是深底，字取深色小弹层上那一档（HudPalette.PopupInk），点不了的取次要色。
        theme.SetTypeVariation(MenuFrame, "PanelContainer");
        theme.SetStylebox("panel", MenuFrame, Box(art.MenuMenuFrame, ItemMenuLayout.FrameInsetX, ItemMenuLayout.FrameInsetY));
        var itemFocus = MenuItemBox(art.MenuMenuItemFocus);
        theme.SetTypeVariation(MenuItem, "Button");
        SetButton(theme, MenuItem, normal: MenuItemBox(art.MenuMenuItemNormal), hover: itemFocus, focus: itemFocus,
            pressed: MenuItemBox(art.MenuMenuItemPressed), disabled: MenuItemBox(art.MenuMenuItemDisabled));
        SetFontColors(theme, MenuItem, ToColor(HudPalette.PopupInk), ToColor(HudPalette.PopupInk));
        return theme;
    }

    /// <summary>小菜单一项的一态：字摆在上下两条边中间，左右照排版留空（<see cref="ItemMenuLayout"/>）。</summary>
    private static StyleBoxTexture MenuItemBox(NinePiece? piece) =>
        Box(piece, ItemMenuLayout.ItemPaddingX, ItemMenuLayout.ItemEdge);

    /// <summary>一件九宫格件做成一个样式盒：贴图边距读那一格，内容边距由调用方按排版单位给。HUD 的框也走这里。</summary>
    internal static StyleBoxTexture Box(NinePiece? piece, int contentX, int contentY)
    {
        var nine = piece ?? throw new InvalidOperationException("素材资源里少了一件九宫格件 —— 应当已在启动时核过");
        return new StyleBoxTexture
        {
            Texture = nine.Texture,
            TextureMarginLeft = nine.Left,
            TextureMarginTop = nine.Top,
            TextureMarginRight = nine.Right,
            TextureMarginBottom = nine.Bottom,
            ContentMarginLeft = contentX,
            ContentMarginRight = contentX,
            ContentMarginTop = contentY,
            ContentMarginBottom = contentY,
        };
    }

    /// <summary>带字按钮的一态：字摆在按钮面上（<see cref="ButtonLayout"/>），按下那一态往下挪 <paramref name="shift"/>。</summary>
    private static StyleBoxTexture ButtonBox(NinePiece? piece, int shift)
    {
        var box = Box(piece, ButtonLayout.PaddingX, 0);
        box.ContentMarginTop = ButtonLayout.FaceTop + shift;
        box.ContentMarginBottom = ButtonLayout.FaceBottom - shift;
        return box;
    }

    /// <summary>顶层页签的一态：按钮做成和图一样大、不拉开，图标放在 (2,2)，右边与下面剩的是页签的边。</summary>
    private static StyleBoxTexture TabBox(NinePiece? piece)
    {
        var inset = GameMenuLayout.TabIconInset;
        var box = Box(piece, inset, inset);
        box.ContentMarginRight = GameMenuLayout.TabWidth - UIMetrics.IconSmall - inset;
        box.ContentMarginBottom = GameMenuLayout.TabHeight - UIMetrics.IconSmall - inset;
        return box;
    }

    /// <summary>子页签的一态：页签那张图横着拉宽，一行字摆在描边里，高正好是页签那张图的高。</summary>
    private static StyleBoxTexture SubTabBox(NinePiece? piece)
    {
        var box = Box(piece, GameMenuLayout.SubTabPaddingX, 0);
        box.ContentMarginTop = GameMenuLayout.SubTabTextTop;
        box.ContentMarginBottom = GameMenuLayout.SubTabRowHeight - UIMetrics.LineHeight - GameMenuLayout.SubTabTextTop;
        return box;
    }

    private static void SetButton(Theme theme, string type, StyleBox normal, StyleBox hover, StyleBox focus,
        StyleBox pressed, StyleBox disabled)
    {
        theme.SetStylebox("normal", type, normal);
        theme.SetStylebox("hover", type, hover);
        theme.SetStylebox("pressed", type, pressed);
        theme.SetStylebox("hover_pressed", type, pressed);
        theme.SetStylebox("disabled", type, disabled);
        theme.SetStylebox("focus", type, focus);
    }

    private static void SetFontColors(Theme theme, string type, Color idle, Color pressed)
    {
        theme.SetColor("font_color", type, idle);
        theme.SetColor("font_hover_color", type, idle);
        theme.SetColor("font_focus_color", type, idle);
        theme.SetColor("font_pressed_color", type, pressed);
        theme.SetColor("font_hover_pressed_color", type, pressed);
        theme.SetColor("font_disabled_color", type, ToColor(HudPalette.Dim));
    }

    /// <summary>正文色。界面代码取它，不各自写一遍色值。</summary>
    public static Color Ink => ToColor(HudPalette.Ink);

    /// <summary>浅底上次要的字的颜色：按整行滚的那一块只收一个字色（背包页右边那一列的描述）。</summary>
    public static Color PaperSoftInk => ToColor(HudPalette.PaperSoft);

    /// <summary>把规则层的不透明色翻成引擎的 <see cref="Color"/>。alpha 恒为满。</summary>
    public static Color ToColor(PixelColor color) => Color.Color8(color.R, color.G, color.B);

    /// <summary>载字体。缺了就抛 —— 悄悄退回引擎默认字体会让整套像素排版看起来「差一点」。</summary>
    public static FontFile LoadFont() =>
        ResourceLoader.Exists(PixelFont.ResourcePath)
            ? GD.Load<FontFile>(PixelFont.ResourcePath)
            : throw new FileNotFoundException(
                $"缺字体：{PixelFont.ResourcePath}（这个文件从哪来见 README 的「像素字体怎么进来的」一节）");

    /// <summary>把引擎自报的那几项属性与 <see cref="PixelFont"/> 逐项比对。</summary>
    private static IReadOnlyList<Check> Verify(FontFile font) =>
    [
        new("antialiasing", PixelFont.Antialiasing.ToString(),
            Read(font.Antialiasing).ToString()),
        new("hinting", PixelFont.Hinting.ToString(),
            Read(font.Hinting).ToString()),
        new("subpixel_positioning", PixelFont.SubpixelPositioning.ToString(),
            Read(font.SubpixelPositioning).ToString()),
        new("multichannel_signed_distance_field",
            PixelFont.MultichannelSignedDistanceField.ToString(),
            font.MultichannelSignedDistanceField.ToString()),
        new("generate_mipmaps", PixelFont.GenerateMipmaps.ToString(),
            font.GenerateMipmaps.ToString()),
        new("force_autohinter", PixelFont.ForceAutohinter.ToString(),
            font.ForceAutohinter.ToString()),
        new("disable_embedded_bitmaps", PixelFont.DisableEmbeddedBitmaps.ToString(),
            font.DisableEmbeddedBitmaps.ToString()),
        new("keep_rounding_remainders", PixelFont.KeepRoundingRemainders.ToString(),
            font.KeepRoundingRemainders.ToString()),
        new("oversampling", PixelFont.Oversampling.ToString("0.###"),
            font.Oversampling.ToString("0.###")),
        new("allow_system_fallback", PixelFont.AllowSystemFallback.ToString(),
            font.AllowSystemFallback.ToString()),
    ];

    // 下面三个枚举按名字一个一个翻译，不用强转。强转会把「引擎改了某个枚举值」这件事悄悄咽掉，
    // 而那正是最该被报出来的一类变化。
    private static FontAntialiasing Read(TextServer.FontAntialiasing value) => value switch
    {
        TextServer.FontAntialiasing.None => FontAntialiasing.None,
        TextServer.FontAntialiasing.Gray => FontAntialiasing.Gray,
        TextServer.FontAntialiasing.Lcd => FontAntialiasing.LcdSubpixel,
        _ => throw new ArgumentOutOfRangeException(nameof(value),
            $"引擎报了一个规则层不认识的抗锯齿方式：{value}"),
    };

    private static FontHinting Read(TextServer.Hinting value) => value switch
    {
        TextServer.Hinting.None => FontHinting.None,
        TextServer.Hinting.Light => FontHinting.Light,
        TextServer.Hinting.Normal => FontHinting.Normal,
        _ => throw new ArgumentOutOfRangeException(nameof(value),
            $"引擎报了一个规则层不认识的微调方式：{value}"),
    };

    private static FontSubpixelPositioning Read(TextServer.SubpixelPositioning value) => value switch
    {
        TextServer.SubpixelPositioning.Disabled => FontSubpixelPositioning.Disabled,
        TextServer.SubpixelPositioning.Auto => FontSubpixelPositioning.Auto,
        TextServer.SubpixelPositioning.OneHalf => FontSubpixelPositioning.OneHalf,
        TextServer.SubpixelPositioning.OneQuarter => FontSubpixelPositioning.OneQuarter,
        _ => throw new ArgumentOutOfRangeException(nameof(value),
            $"引擎报了一个规则层不认识的次像素定位方式：{value}"),
    };
}
