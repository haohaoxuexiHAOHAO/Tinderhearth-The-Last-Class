using Godot;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 委托板那一页：一圈厚框、一块浅底，页顶写现在的冒险评级与几点，下面板上一条一块；接不了的那一条灰着，原因写在那一条里。
/// </summary>
/// <remarks>
/// 每一条写什么、接不接得下判在规则层（<see cref="CommissionBoardPage"/>），怎么排在 <see cref="CommissionBoardLayout"/>；
/// 本类只把它们翻成节点，不设一个颜色：框、浅底、亮边、无门槛与上锁那两个小记号都是作者画的件，样子从主题取
/// （<see cref="PixelTheme"/>）。这一页没有参考图，排法是先排的那一版，作者实机看了再改那边的数。
///
/// 一条是一块：下面一层是字，上面盖一个整块那么大的按钮管点与焦点，鼠标指着与焦点停着是同一个样子（一圈亮边）。
/// 接不了的那一条按钮灰着、点不动、焦点也停不上去，鼠标指上去是禁止那张指针；原因写在那一条里，不靠悬停提示（悬停只认鼠标）。
/// 点一条接得了的，交给打开这一页的那一方（构造时给的那一下）。
///
/// 由代码搭、登记到界面根上（<see cref="UIRoot.Register"/>），不由作者摆，与背包页同一个做法。经导航栈开关，开着时世界停着，
/// 按返回关掉。每次打开之前照世界的当前值重画（<see cref="Refresh"/>）：这一页自己不存东西。
/// </remarks>
public sealed partial class CommissionBoardPanel : Control
{
    /// <summary>委托板那一页是哪一个界面：挂在面板那一层，动的是委托，归操作类。</summary>
    public static readonly UISurface Surface = new("commission_board", UILayer.Panel, SurfaceKind.Manage);

    private readonly UIArt _art;
    private readonly TextCatalog _text;
    private readonly CommissionContent _content;
    private readonly Action<CommissionBoardRow> _accepted;
    private readonly Label _rating;
    private readonly Label _now;
    private readonly VBoxContainer _rows;
    private readonly List<Button> _presses = [];

    /// <summary>搭一页。</summary>
    /// <param name="art">素材资源：亮边与那两个小记号从这里取。</param>
    /// <param name="text">文本表。</param>
    /// <param name="content">委托模板与配置。</param>
    /// <param name="theme">像素主题：这一页不在游戏菜单下面，由搭它的那一方给。</param>
    /// <param name="accepted">点了一条接得了的。</param>
    public CommissionBoardPanel(
        UIArt art, TextCatalog text, CommissionContent content, Theme theme, Action<CommissionBoardRow> accepted)
    {
        _art = art ?? throw new ArgumentNullException(nameof(art));
        _text = text ?? throw new ArgumentNullException(nameof(text));
        _content = content ?? throw new ArgumentNullException(nameof(content));
        _accepted = accepted ?? throw new ArgumentNullException(nameof(accepted));
        Theme = theme ?? throw new ArgumentNullException(nameof(theme));
        Name = "CommissionBoard";
        MouseFilter = MouseFilterEnum.Stop;

        var center = new CenterContainer { Name = "Center", MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var frame = new PanelContainer
        {
            Name = "Frame",
            ThemeTypeVariation = PixelTheme.GameMenuFrame,
            CustomMinimumSize = new Vector2(CommissionBoardLayout.FrameWidth, CommissionBoardLayout.FrameHeight),
        };
        center.AddChild(frame);

        var inset = new PanelContainer { Name = "Inset", ThemeTypeVariation = PixelTheme.ContentInset };
        frame.AddChild(inset);

        var column = new VBoxContainer { Name = "Column" };
        column.AddThemeConstantOverride("separation", CommissionBoardLayout.HeaderGap);
        inset.AddChild(column);

        var header = new HBoxContainer { Name = "Header" };
        column.AddChild(header);
        _rating = Text(header, "Rating", PixelTheme.PaperLabel);
        _rating.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _now = Text(header, "Now", PixelTheme.PaperLabel);

        _rows = new VBoxContainer { Name = "Rows" };
        _rows.AddThemeConstantOverride("separation", CommissionBoardLayout.RowGap);
        column.AddChild(_rows);

        VisibilityChanged += OnVisibilityChanged;
    }

    /// <summary>照世界的当前值重画页顶与每一条。打开之前调。</summary>
    public void Refresh(WorldState world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _rating.Text = CommissionBoardPage.RatingLine(world, _content, _text);
        _now.Text = CommissionBoardPage.NowLine(world, _text);

        foreach (var old in _rows.GetChildren())
        {
            _rows.RemoveChild(old);
            old.QueueFree();
        }

        _presses.Clear();
        var rows = CommissionBoardPage.Rows(world, _content, _text);
        if (rows.Count == 0)
        {
            Text(_rows, "Empty", PixelTheme.PaperLabel).Text = CommissionBoardPage.EmptyLine(_text);
            return;
        }

        for (var i = 0; i < rows.Count; i++)
        {
            AddRow(rows[i], i);
        }
    }

    /// <summary>一条：左边一列难度（无门槛的下面写「无门槛」），右边一行目标、一行代价，接不了的再一行原因；上面盖一个整块的按钮。</summary>
    private void AddRow(CommissionBoardRow row, int index)
    {
        var ink = row.Acceptable ? PixelTheme.PaperLabel : PixelTheme.PaperLabelDim;
        var block = new MarginContainer { Name = $"Row{index}" };
        _rows.AddChild(block);

        var body = new MarginContainer { Name = "Body", MouseFilter = MouseFilterEnum.Ignore };
        foreach (var side in new[] { "margin_left", "margin_top", "margin_right", "margin_bottom" })
        {
            body.AddThemeConstantOverride(side, CommissionBoardLayout.RowPadding);
        }

        block.AddChild(body);

        var line = new HBoxContainer { Name = "Line", MouseFilter = MouseFilterEnum.Ignore };
        line.AddThemeConstantOverride("separation", CommissionBoardLayout.ColumnGap);
        body.AddChild(line);

        var left = Column(line, "Left");
        left.CustomMinimumSize = new Vector2(CommissionBoardLayout.LabelColumnWidth, 0);
        Text(left, "Difficulty", ink).Text = row.Difficulty;
        if (row.Tag is { } tag)
        {
            Marked(left, "Tag", _art.KitMiniFree, "kit/mini_free", tag, ink);
        }

        var right = Column(line, "Right");
        right.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var objective = Text(right, "Objective", ink);
        objective.Text = row.Objective;
        objective.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        // 代价那几样一样一格，放不下就折到下一行，不从右边出去。
        var details = new HFlowContainer { Name = "Details", MouseFilter = MouseFilterEnum.Ignore };
        details.AddThemeConstantOverride("h_separation", CommissionBoardLayout.FieldGap);
        details.AddThemeConstantOverride("v_separation", 0);
        right.AddChild(details);
        for (var i = 0; i < row.Details.Count; i++)
        {
            Text(details, $"Detail{i}", ink).Text = row.Details[i];
        }

        // 原因那一行不灰：灰着的是这一条，为什么接不了要读得清。
        if (row.RefusalLine is { } refusal)
        {
            Marked(right, "Reason", _art.KitMiniLock, "kit/mini_lock", refusal, PixelTheme.PaperLabel).AutowrapMode =
                TextServer.AutowrapMode.WordSmart;
        }

        var press = new Button
        {
            Name = "Press",
            ThemeTypeVariation = PixelTheme.BoardRow,
            Disabled = !row.Acceptable,
            FocusMode = row.Acceptable ? FocusModeEnum.All : FocusModeEnum.None,
        };
        CursorSkin.ApplyButtonShape(press);
        press.Pressed += () => _accepted(row);
        block.AddChild(press);
        _presses.Add(press);
    }

    /// <summary>
    /// 准备页压在这一页上面时为真：每一条都点不到、焦点也停不上去；揭开了就照旧，焦点回到第一条接得了的上。
    /// </summary>
    /// <remarks>
    /// 两页都在导航栈里，界面根让它们都显示着，准备页只是画在上面。不让开的话，键盘与手柄的焦点照位置找邻居，会走到底下这一页的某一条上去。
    /// </remarks>
    public bool Covered
    {
        get;
        set
        {
            field = value;
            foreach (var press in _presses)
            {
                press.MouseFilter = value ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop;
                press.FocusMode = value || press.Disabled ? FocusModeEnum.None : FocusModeEnum.All;
            }

            if (!value && IsVisibleInTree())
            {
                FocusFirst();
            }
        }
    }

    /// <summary>显示时把焦点放在第一条接得了的上面：手柄与键盘靠焦点走，没有起点就走不动。一条都接不了就不放。</summary>
    private void OnVisibilityChanged()
    {
        if (IsVisibleInTree() && !Covered)
        {
            FocusFirst();
        }
    }

    /// <summary>把焦点放在第一条接得了的上面。</summary>
    /// <remarks>推迟到这一帧末尾：这一页刚由导航栈显出来，这一刻排版还没跟上（与确认窗同一个做法）。</remarks>
    private void FocusFirst()
    {
        if (_presses.FirstOrDefault(p => !p.Disabled) is not { } first)
        {
            return;
        }

        Callable.From(() =>
        {
            if (IsInstanceValid(first) && first.IsVisibleInTree() && !Covered)
            {
                first.GrabFocus();
            }
        }).CallDeferred();
    }

    /// <summary>前面一个小记号、后面一行字，记号在那一行里上下居中。交回那一行字。</summary>
    private Label Marked(Container parent, string name, Texture2D? mark, string piece, string text, string variation)
    {
        var row = new HBoxContainer { Name = name, MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", CommissionBoardLayout.MarkGap);
        parent.AddChild(row);
        row.AddChild(new TextureRect
        {
            Name = "Mark",
            Texture = HudPlace.Piece(mark, piece),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        });
        var label = Text(row, "Text", variation);
        label.Text = text;
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return label;
    }

    private static VBoxContainer Column(Container parent, string name)
    {
        var column = new VBoxContainer { Name = name, MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 0);
        parent.AddChild(column);
        return column;
    }

    private static Label Text(Container parent, string name, string variation)
    {
        var label = new Label { Name = name, ThemeTypeVariation = variation, MouseFilter = MouseFilterEnum.Ignore };
        parent.AddChild(label);
        return label;
    }
}
