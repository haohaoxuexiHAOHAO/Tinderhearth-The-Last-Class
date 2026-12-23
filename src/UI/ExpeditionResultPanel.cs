using Godot;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 结算那一屏：一趟出征收场时自己弹出来，写这一趟的账。与委托板那一页同样大的一圈厚框与浅底；页顶一张画好的结局小图与两行字，
/// 下面一行一样，右下角「回家」。
/// </summary>
/// <remarks>
/// 每一句写什么在 <see cref="ExpeditionResultPage"/>，怎么排在 <see cref="ExpeditionResultLayout"/>；本类只把它们翻成节点，
/// 不设一个颜色：框、浅底与结局小图都是作者画的件，样子从主题取。这一页没有参考图，排法是先排的那一版，作者实机看了再改那边的数。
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
    private readonly Label _time;
    private readonly GridContainer _members;
    private readonly GridContainer _experience;
    private readonly Label _money;
    private readonly Label _deposit;
    private readonly Label _rating;
    private readonly HBoxContainer _lossRow;
    private readonly Label _loss;
    private readonly Button _home;

    /// <summary>搭一屏。</summary>
    /// <param name="art">素材资源：结局小图从这里取。</param>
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

        // 页顶、几组与最下面那个按钮之间一样宽。
        var column = new VBoxContainer { Name = "Column" };
        column.AddThemeConstantOverride("separation", ExpeditionResultLayout.GroupGap);
        inset.AddChild(column);

        var header = new HBoxContainer { Name = "Header" };
        header.AddThemeConstantOverride("separation", ExpeditionResultLayout.MarkGap);
        column.AddChild(header);
        _mark = new TextureRect { Name = "Mark", SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        header.AddChild(_mark);
        var heading = Group(header, "Heading", 0);
        heading.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _title = Text(heading, "Title");
        _commission = Text(heading, "Commission");

        var paid = Group(column, "Paid", ExpeditionResultLayout.RowGap);
        _time = Text(Row(paid, "Time", ExpeditionResultPage.TimeLabelKey), "Value");
        _members = MemberGrid("Members");
        Row(paid, "Energy", ExpeditionResultPage.EnergyLabelKey).AddChild(_members);

        var gained = Group(column, "Gained", ExpeditionResultLayout.RowGap);
        _money = Text(Row(gained, "Money", ExpeditionResultPage.MoneyLabelKey), "Value");

        // 经验与精力那一行一样一人一块、一排几块，同一个人在同一列；升了级的那一块多一行。
        _experience = MemberGrid("Experience");
        Row(gained, "Experience", ExpeditionResultPage.ExperienceLabelKey).AddChild(_experience);
        _deposit = Text(Row(gained, "Deposit", ExpeditionResultPage.DepositLabelKey), "Value");
        _rating = Text(Row(gained, "Rating", ExpeditionResultPage.RatingLabelKey), "Value");

        // 委托完成时这一行藏起来；藏起来的那一行，外面那一列不给它留间距。
        _lossRow = Row(column, "Loss", ExpeditionResultPage.LossLabelKey);
        _loss = Text(_lossRow, "Value");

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

    /// <summary>照这一趟的账填字。打开之前调。</summary>
    /// <param name="ledger">这一趟的账。</param>
    /// <param name="content">委托模板与配置：难度的名字、目标与冒险评级那几档从这里读。</param>
    /// <param name="characters">角色定义：扣了精力的每个人叫什么从这里读。</param>
    public void Fill(ExpeditionLedger ledger, CommissionContent content, IReadOnlyDictionary<string, CharacterDefinition> characters)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(characters);

        _mark.Texture = MarkOf(ledger.Outcome);
        _title.Text = ExpeditionResultPage.TitleLine(ledger, _text);
        _commission.Text = ExpeditionResultPage.CommissionLine(ledger, content, _text);
        _time.Text = ExpeditionResultPage.TimeLine(ledger, _text);

        Clear(_members);
        for (var i = 0; i < ledger.Energy.Count; i++)
        {
            var member = Text(_members, $"Member{i}");
            member.CustomMinimumSize = new Vector2(ExpeditionResultLayout.MemberWidth, 0);
            member.SizeFlagsHorizontal = SizeFlags.Fill;
            member.Text = ExpeditionResultPage.EnergyLine(ledger.Energy[i], characters, _text);
        }

        // 一块里上面写拿了几点，升了级的下面再写升到几级；没升级的那一块只有一行，同一排里有人升了级时那一排两行高。
        Clear(_experience);
        for (var i = 0; i < ledger.Experience.Count; i++)
        {
            var block = Group(_experience, $"Member{i}", 0);
            block.CustomMinimumSize = new Vector2(ExpeditionResultLayout.MemberWidth, 0);
            block.SizeFlagsHorizontal = SizeFlags.Fill;
            block.SizeFlagsVertical = SizeFlags.ShrinkBegin;
            Text(block, "Points").Text = ExpeditionResultPage.ExperienceLine(ledger.Experience[i], characters, _text);
            if (ExpeditionResultPage.LevelUpLine(ledger.Experience[i], _text) is { } levelUp)
            {
                Text(block, "LevelUp").Text = levelUp;
            }
        }

        _money.Text = ExpeditionResultPage.MoneyLine(ledger, _text);
        _deposit.Text = ExpeditionResultPage.DepositLine(ledger, _text);
        _rating.Text = ExpeditionResultPage.RatingLine(ledger, content.Config, _text);
        var loss = ExpeditionResultPage.LossLine(ledger, _text);
        _lossRow.Visible = loss is not null;
        _loss.Text = loss ?? "";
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

    /// <summary>一人一块、一排几块的那一格：精力与经验那两行各一个，块与块之间隔开，排与排紧挨着。</summary>
    private static GridContainer MemberGrid(string name)
    {
        var grid = new GridContainer
        {
            Name = name,
            Columns = ExpeditionResultLayout.MemberColumns,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        grid.AddThemeConstantOverride("h_separation", ExpeditionResultLayout.MemberGap);
        grid.AddThemeConstantOverride("v_separation", 0);
        return grid;
    }

    /// <summary>上一趟填的那几块拿掉。</summary>
    private static void Clear(Node container)
    {
        foreach (var old in container.GetChildren())
        {
            container.RemoveChild(old);
            old.QueueFree();
        }
    }

    /// <summary>一组：几行上下排。</summary>
    private static VBoxContainer Group(Container parent, string name, int separation)
    {
        var group = new VBoxContainer { Name = name, MouseFilter = MouseFilterEnum.Ignore };
        group.AddThemeConstantOverride("separation", separation);
        parent.AddChild(group);
        return group;
    }

    /// <summary>一行：左边那一列写是什么，右边留给调用方放写多少的那一样。</summary>
    private HBoxContainer Row(Container parent, string name, string labelKey)
    {
        var row = new HBoxContainer { Name = name, MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", ExpeditionResultLayout.ColumnGap);
        parent.AddChild(row);
        var label = Text(row, "Label");
        label.Text = _text[labelKey];
        label.CustomMinimumSize = new Vector2(ExpeditionResultLayout.LabelColumnWidth, 0);
        label.SizeFlagsHorizontal = SizeFlags.Fill;
        return row;
    }

    /// <summary>一行字：写不下时末尾写省略号，不把外框撑宽。</summary>
    private static Label Text(Container parent, string name)
    {
        var label = new Label
        {
            Name = name,
            ThemeTypeVariation = PixelTheme.PaperLabel,
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
        };
        parent.AddChild(label);
        return label;
    }
}
