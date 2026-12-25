using Godot;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 结算那一屏：一趟出征收场时自己弹出来，写这一趟的账。与委托板那一页同样大的一圈厚框与浅底；页顶一张画好的结局小图与两行字，
/// 中间一块按整行滚的行，一行一样，右下角「回家」。
/// </summary>
/// <remarks>
/// 每一句写什么在 <see cref="ExpeditionResultPage"/>，怎么排、一共几行在 <see cref="ExpeditionResultLayout"/>；本类只把它们翻成节点，
/// 不设一个颜色：框、浅底与结局小图都是作者画的件，样子从主题取。这一页没有参考图，排法是先排的那一版，作者实机看了再改那边的数。
///
/// 中间那一块放在 <see cref="LineScrollRows"/> 里：每一行一样高（<see cref="LineScroll.LineStep"/>），行多了滚轮按整行往下滚。
/// 几行由 <see cref="ExpeditionResultLayout.LinesOf"/> 照这一趟的账算好交进去，这里搭的每一行都照它的算法一行一行对应。
///
/// 由代码搭、登记到战斗区域的界面根上，经导航栈开关：挂在面板那一层，开着时世界停着。按「回家」或返回键关掉它，打开它的那一方
/// 看到它关了就收场、过回家的加载页。账只在填字时读一遍，本类不留着它：这一屏关掉、战斗区域释放，那份账就没了。
/// 右边那几格一行写不下时末尾写省略号，不把外框撑宽：会长的只有目标那一句，全文在委托板上。
/// </remarks>
public sealed partial class ExpeditionResultPanel : Control
{
    /// <summary>结算那一屏是哪一个界面：挂在面板那一层，只给人看，归查看类。</summary>
    /// <remarks>
    /// 它出现时这一关已经收场，关卡里能不能用那一条对它没有对象（设计仓 design/界面系统.md 的「出征结束那一屏」一节）；查看类本来就关卡里可用，所以不为它另加一类。
    /// </remarks>
    public static readonly UISurface Surface = new("expedition_result", UILayer.Panel, SurfaceKind.View);

    private readonly UIArt _art;
    private readonly TextCatalog _text;
    private readonly UIRoot _ui;
    private readonly TextureRect _mark;
    private readonly Label _title;
    private readonly Label _commission;
    private readonly LineScrollRows _body;
    private readonly Button _home;

    /// <summary>搭一屏。</summary>
    /// <param name="art">素材资源：结局小图与细滚动条从这里取。</param>
    /// <param name="text">文本表。</param>
    /// <param name="ui">界面根：「回家」经它关上这一屏。</param>
    /// <param name="theme">像素主题，与讨伐那一屏同一份。</param>
    public ExpeditionResultPanel(UIArt art, TextCatalog text, UIRoot ui, Theme theme)
    {
        _art = art ?? throw new ArgumentNullException(nameof(art));
        _text = text ?? throw new ArgumentNullException(nameof(text));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        Theme = theme ?? throw new ArgumentNullException(nameof(theme));
        Name = "ExpeditionResult";
        MouseFilter = MouseFilterEnum.Stop;

        var center = new CenterContainer { Name = "Center", MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var frame = new PanelContainer
        {
            Name = "Frame",
            ThemeTypeVariation = PixelTheme.GameMenuFrame,
            CustomMinimumSize = new Vector2(ExpeditionResultLayout.FrameWidth, ExpeditionResultLayout.FrameHeight),
        };
        center.AddChild(frame);

        var inset = new PanelContainer { Name = "Inset", ThemeTypeVariation = PixelTheme.ContentInset };
        frame.AddChild(inset);

        // 页顶、中间那一块与最下面那个按钮之间一样宽。
        var column = new VBoxContainer { Name = "Column" };
        column.AddThemeConstantOverride("separation", ExpeditionResultLayout.GroupGap);
        inset.AddChild(column);

        var header = new HBoxContainer { Name = "Header" };
        header.AddThemeConstantOverride("separation", ExpeditionResultLayout.MarkGap);
        column.AddChild(header);
        _mark = new TextureRect { Name = "Mark", SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        header.AddChild(_mark);
        var heading = new VBoxContainer { Name = "Heading", MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        heading.AddThemeConstantOverride("separation", 0);
        header.AddChild(heading);
        _title = Text(heading, "Title", 0);
        _commission = Text(heading, "Commission", 0);

        _body = new LineScrollRows(art, ExpeditionResultLayout.RowWidth, ExpeditionResultLayout.BodyLines) { Name = "Body" };
        column.AddChild(_body);

        // 剩下的高度都给最下面这一排，按钮落在右下角。
        var footer = new HBoxContainer
        {
            Name = "Footer",
            Alignment = BoxContainer.AlignmentMode.End,
            SizeFlagsVertical = SizeFlags.Expand | SizeFlags.ShrinkEnd,
        };
        column.AddChild(footer);
        _home = new Button { Name = "Home", Text = _text[ExpeditionResultPage.HomeKey], FocusMode = FocusModeEnum.All };
        _home.Pressed += () => _ui.Close(Surface);
        CursorSkin.ApplyButtonShape(_home);
        footer.AddChild(_home);

        VisibilityChanged += OnVisibilityChanged;
    }

    /// <summary>照这一趟的账填字，回到最上面。打开之前调。</summary>
    /// <param name="ledger">这一趟的账。</param>
    /// <param name="content">委托模板与配置：难度的名字、目标与冒险评级那几档从这里读。</param>
    /// <param name="characters">角色定义：账上每个人叫什么从这里读。</param>
    public void Fill(ExpeditionLedger ledger, CommissionContent content, IReadOnlyDictionary<string, CharacterDefinition> characters)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(characters);

        _mark.Texture = MarkOf(ledger.Outcome);
        _title.Text = ExpeditionResultPage.TitleLine(ledger, _text);
        _commission.Text = ExpeditionResultPage.CommissionLine(ledger, content, _text);

        // 一行一行照 ExpeditionResultLayout.LinesOf 的先后搭：付了什么，空一行，拿到了什么，没成的再空一行写丢了什么。
        _body.ClearRows();
        var rows = _body.Rows;
        Text(Row(rows, "Time", ExpeditionResultPage.TimeLabelKey), "Value", 1).Text = ExpeditionResultPage.TimeLine(ledger, _text);
        var energy = Grid(Row(rows, "Energy", ExpeditionResultPage.EnergyLabelKey), "Members");
        for (var i = 0; i < ledger.Energy.Count; i++)
        {
            Block(energy, $"Member{i}").Text = ExpeditionResultPage.EnergyLine(ledger.Energy[i], characters, _text);
        }

        Blank(rows, "PaidGap");
        Text(Row(rows, "Money", ExpeditionResultPage.MoneyLabelKey), "Value", 1).Text = ExpeditionResultPage.MoneyLine(ledger, _text);
        var loot = ExpeditionResultPage.LootLines(ledger, characters, _text, ExpeditionResultLayout.LootCharsPerLine);
        for (var i = 0; i < loot.Count; i++)
        {
            Text(Row(rows, $"Loot{i}", labelKey: null), "Value", 1).Text = loot[i];
        }

        Experience(Row(rows, "Experience", ExpeditionResultPage.ExperienceLabelKey), ledger.Experience, characters);
        if (ledger.HomeExperience.Count > 0)
        {
            Experience(Row(rows, "StayedHome", ExpeditionResultPage.StayedHomeLabelKey), ledger.HomeExperience, characters);
        }

        Text(Row(rows, "Deposit", ExpeditionResultPage.DepositLabelKey), "Value", 1).Text = ExpeditionResultPage.DepositLine(ledger, _text);
        Text(Row(rows, "Rating", ExpeditionResultPage.RatingLabelKey), "Value", 1).Text =
            ExpeditionResultPage.RatingLine(ledger, content.Config, _text);
        if (ExpeditionResultPage.LossLine(ledger, _text) is { } loss)
        {
            Blank(rows, "GainedGap");
            Text(Row(rows, "Loss", ExpeditionResultPage.LossLabelKey), "Value", 1).Text = loss;
        }

        _body.Reset(ExpeditionResultLayout.LinesOf(
            ledger.Energy.Count,
            [.. ledger.Experience.Select(g => g.LeveledUp)],
            [.. ledger.HomeExperience.Select(g => g.LeveledUp)],
            lost: !ledger.CommissionCompleted,
            lootLines: loot.Count));
    }

    /// <summary>经验那一行：一人一块，上面写拿了几点，升了级的下面再写升到几级；同一排里有人升了级时那一排两行高。</summary>
    private void Experience(HBoxContainer row, IReadOnlyList<GainedExperience> gained, IReadOnlyDictionary<string, CharacterDefinition> characters)
    {
        var grid = Grid(row, "Members");
        for (var i = 0; i < gained.Count; i++)
        {
            var block = new VBoxContainer
            {
                Name = $"Member{i}",
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsVertical = SizeFlags.ShrinkBegin,
                CustomMinimumSize = new Vector2(ExpeditionResultLayout.MemberWidth, 0),
            };
            block.AddThemeConstantOverride("separation", 0);
            grid.AddChild(block);
            Block(block, "Points").Text = ExpeditionResultPage.ExperienceLine(gained[i], characters, _text);
            if (ExpeditionResultPage.LevelUpLine(gained[i], _text) is { } levelUp)
            {
                Block(block, "LevelUp").Text = levelUp;
            }
        }
    }

    /// <summary>页顶那张画好的结局小图。</summary>
    private Texture2D MarkOf(BattleOutcome outcome) => outcome switch
    {
        BattleOutcome.Completed => HudPlace.Piece(_art.PanelResultSuccess, "panel/result_success"),
        BattleOutcome.Retreated => HudPlace.Piece(_art.PanelResultRetreat, "panel/result_retreat"),
        BattleOutcome.Defeat => HudPlace.Piece(_art.PanelResultFail, "panel/result_fail"),
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "一趟出征只收成委托完成、撤出关卡或失败"),
    };

    /// <summary>显示时把焦点给「回家」，确认键就按得到它。推迟到这一帧末尾，理由同确认窗。</summary>
    private void OnVisibilityChanged()
    {
        if (!IsVisibleInTree())
        {
            return;
        }

        Callable.From(() =>
        {
            if (IsInstanceValid(_home) && _home.IsVisibleInTree())
            {
                _home.GrabFocus();
            }
        }).CallDeferred();
    }

    /// <summary>
    /// 一行：左边那一列写是什么，右边留给调用方放写多少的那一样。左边那一格占一整行高，贴着上沿；
    /// 接着上一行往下写的（钱与物品下面每个人拿到的）左边空着，给 <c>null</c>。
    /// </summary>
    private HBoxContainer Row(Container rows, string name, string? labelKey)
    {
        var row = new HBoxContainer { Name = name, MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", ExpeditionResultLayout.ColumnGap);
        rows.AddChild(row);
        var label = Text(row, "Label", 1);
        label.Text = labelKey is null ? "" : _text[labelKey];
        label.CustomMinimumSize = new Vector2(ExpeditionResultLayout.LabelColumnWidth, LineScroll.LineStep);
        label.SizeFlagsHorizontal = SizeFlags.Fill;
        return row;
    }

    /// <summary>空一整行：两组之间那一段。</summary>
    private static void Blank(Container rows, string name) =>
        rows.AddChild(new Control
        {
            Name = name,
            MouseFilter = MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(0, LineScroll.LineStep),
        });

    /// <summary>一人一块、一排几块的那一格：块与块之间隔开，排与排紧挨着，一排一行高。</summary>
    private static GridContainer Grid(Container row, string name)
    {
        var grid = new GridContainer
        {
            Name = name,
            Columns = ExpeditionResultLayout.MemberColumns,
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsVertical = SizeFlags.ShrinkBegin,
        };
        grid.AddThemeConstantOverride("h_separation", ExpeditionResultLayout.MemberGap);
        grid.AddThemeConstantOverride("v_separation", 0);
        row.AddChild(grid);
        return grid;
    }

    /// <summary>一人那一块里的一行字：一块那么宽、一行那么高。</summary>
    private static Label Block(Container parent, string name)
    {
        var label = Text(parent, name, 1);
        label.CustomMinimumSize = new Vector2(ExpeditionResultLayout.MemberWidth, LineScroll.LineStep);
        label.SizeFlagsHorizontal = SizeFlags.Fill;
        return label;
    }

    /// <summary>一行字：写不下时末尾写省略号，不把外框撑宽。<paramref name="lines"/> 是它占中间那一块几行高；页顶那两行不在那一块里，给 0。</summary>
    private static Label Text(Container parent, string name, int lines)
    {
        var label = new Label
        {
            Name = name,
            ThemeTypeVariation = PixelTheme.PaperLabel,
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkBegin,
            VerticalAlignment = VerticalAlignment.Top,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            CustomMinimumSize = new Vector2(0, lines * LineScroll.LineStep),
        };
        parent.AddChild(label);
        return label;
    }
}
