using Godot;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 准备页：压在委托板那一页上面，同样大的一圈厚框与浅底。页顶写接的是哪一条、带几人，中间每人一格，最下面写几点回来、
/// 出不了发的原因，与「不接了」「出发」两个按钮。
/// </summary>
/// <remarks>
/// 挑谁、出不出得去判在规则层（<see cref="ExpeditionPrep"/>），每一句写什么在 <see cref="ExpeditionPrepPage"/>，怎么排在
/// <see cref="ExpeditionPrepLayout"/>；本类只把它们翻成节点，不设一个颜色：框、浅底、亮边、勾选框都是作者画的件，样子从主题取。
/// 这一页没有参考图，排法是先排的那一版，作者实机看了再改那边的数。
///
/// 每一格分上下两块，各盖一个那么大的按钮。上面一块点一下带上或放下那个人；主角那一格去不掉、精力不够的那一格点不上，
/// 两种按钮都灰着，鼠标指上去是禁止那张指针。下面一块写他带的兵器攻击，点一下弹出挑兵器攻击的小窗（<see cref="ChoiceDialog"/>）；
/// 精力不够的那一格下面写差多少，不盖按钮。点了之后就地改那一格的勾与字、页顶的人数与最下面那一组，不重搭，焦点不丢。
///
/// 由代码搭、登记到界面根上，经导航栈开关：它压在委托板上面，按返回或「不接了」关掉它就回到委托板，挑了谁都不留，就当没接。
/// 点出发交给打开这一页的那一方（构造时给的那一下）。关上了（不管怎么关的）也告诉那一方，好让委托板那一页接着能点。
/// </remarks>
public sealed partial class ExpeditionPrepPanel : Control
{
    /// <summary>准备页是哪一个界面：挂在面板那一层，安排别人去出征，归操作类。</summary>
    public static readonly UISurface Surface = new("expedition_prep", UILayer.Panel, SurfaceKind.Manage);

    /// <summary>挑兵器攻击那个小窗：压在准备页上面，同样归操作类。</summary>
    public static readonly UISurface PickSurface = new("expedition_prep.basic_attack", UILayer.Dialog, SurfaceKind.Manage);

    /// <summary>页上的一格。精力不够的那一格没有兵器攻击那一行与它的按钮。</summary>
    private sealed record Cell(PrepMember Member, TextureRect Check, Button Press, Label? BasicAttack, Button? Pick);

    private readonly UIArt _art;
    private readonly TextCatalog _text;
    private readonly CommissionContent _content;
    private readonly UIRoot _ui;
    private readonly Action<ExpeditionPrep> _depart;
    private readonly Action _closed;
    private readonly Label _commission;
    private readonly Label _party;
    private readonly GridContainer _grid;
    private readonly Label _refusal;
    private readonly Label _backAt;
    private readonly Button _back;
    private readonly Button _go;
    private readonly List<Cell> _cells = [];
    private ExpeditionPrep? _prep;
    private ChoiceDialog? _picker;
    private Cell? _asking;

    /// <summary>搭一页。</summary>
    /// <param name="art">素材资源：亮边与勾选框从这里取，挑兵器攻击那个小窗也用它。</param>
    /// <param name="text">文本表。</param>
    /// <param name="content">委托模板与配置。</param>
    /// <param name="ui">界面根：「不接了」经它关上这一页，挑兵器攻击那个小窗也登记在它上面。</param>
    /// <param name="theme">像素主题，与委托板那一页同一份。</param>
    /// <param name="depart">点了出发，交出这一页的挑法。</param>
    /// <param name="closed">这一页关上了。</param>
    public ExpeditionPrepPanel(
        UIArt art, TextCatalog text, CommissionContent content, UIRoot ui, Theme theme, Action<ExpeditionPrep> depart, Action closed)
    {
        _art = art ?? throw new ArgumentNullException(nameof(art));
        _text = text ?? throw new ArgumentNullException(nameof(text));
        _content = content ?? throw new ArgumentNullException(nameof(content));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        _depart = depart ?? throw new ArgumentNullException(nameof(depart));
        _closed = closed ?? throw new ArgumentNullException(nameof(closed));
        Theme = theme ?? throw new ArgumentNullException(nameof(theme));
        Name = "ExpeditionPrep";
        MouseFilter = MouseFilterEnum.Stop;

        var center = new CenterContainer { Name = "Center", MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var frame = new PanelContainer
        {
            Name = "Frame",
            ThemeTypeVariation = PixelTheme.GameMenuFrame,
            CustomMinimumSize = new Vector2(ExpeditionPrepLayout.FrameWidth, ExpeditionPrepLayout.FrameHeight),
        };
        center.AddChild(frame);

        var inset = new PanelContainer { Name = "Inset", ThemeTypeVariation = PixelTheme.ContentInset };
        frame.AddChild(inset);

        // 三组之间一样宽：页顶、格子、最下面那一组。
        var column = new VBoxContainer { Name = "Column" };
        column.AddThemeConstantOverride("separation", ExpeditionPrepLayout.HeaderGap);
        inset.AddChild(column);

        var header = new HBoxContainer { Name = "Header" };
        column.AddChild(header);
        _commission = Text(header, "Commission", PixelTheme.PaperLabel);
        _commission.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _party = Text(header, "Party", PixelTheme.PaperLabel);

        _grid = new GridContainer { Name = "Members", Columns = ExpeditionPrepLayout.Columns };
        _grid.AddThemeConstantOverride("h_separation", ExpeditionPrepLayout.CellGap);
        _grid.AddThemeConstantOverride("v_separation", ExpeditionPrepLayout.CellGap);
        column.AddChild(_grid);

        var footer = new VBoxContainer { Name = "Footer" };
        footer.AddThemeConstantOverride("separation", UIMetrics.ItemGap);
        column.AddChild(footer);

        // 出得去时这一行空着，位置照旧留着：有没有原因，按钮都在同一个地方。
        _refusal = Text(footer, "Refusal", PixelTheme.PaperLabel);
        _refusal.CustomMinimumSize = new Vector2(0, UIMetrics.LineHeight);

        var actions = new HBoxContainer { Name = "Actions" };
        actions.AddThemeConstantOverride("separation", UIMetrics.ItemGap);
        footer.AddChild(actions);
        _backAt = Text(actions, "BackAt", PixelTheme.PaperLabel);
        _backAt.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _backAt.VerticalAlignment = VerticalAlignment.Center;
        _back = new Button { Name = "Back", Text = _text[ExpeditionPrepPage.BackKey], FocusMode = FocusModeEnum.All };
        _back.Pressed += () => _ui.Close(Surface);
        CursorSkin.ApplyButtonShape(_back);
        actions.AddChild(_back);
        _go = new Button { Name = "Depart", Text = _text[ExpeditionPrepPage.DepartKey], FocusMode = FocusModeEnum.All };
        _go.Pressed += () =>
        {
            if (_prep is { Refusals.Count: 0 } prep)
            {
                _depart(prep);
            }
        };
        actions.AddChild(_go);

        VisibilityChanged += OnVisibilityChanged;
    }

    /// <summary>为接下的那一条重搭这一页。打开之前调。</summary>
    public void Fill(ExpeditionPrep prep)
    {
        _prep = prep ?? throw new ArgumentNullException(nameof(prep));
        _commission.Text = ExpeditionPrepPage.CommissionLine(prep, _content, _text);

        foreach (var old in _grid.GetChildren())
        {
            _grid.RemoveChild(old);
            old.QueueFree();
        }

        _cells.Clear();
        for (var i = 0; i < prep.Members.Count; i++)
        {
            AddCell(prep.Members[i], i);
        }

        Refresh();
    }

    /// <summary>
    /// 一格：上面一块是勾选框与名字一行、精力一行，盖一个按钮带上或放下这个人；下面一块是带的兵器攻击一行，盖一个按钮换它。
    /// 精力不够的那一格下面一块写差多少，不盖按钮。两块不叠在一起，方向键在它们之间照位置走。
    /// </summary>
    private void AddCell(PrepMember member, int index)
    {
        // 点不动的两种：主角去不掉，精力不够的带不上。主角的字照旧不灰：他一定去，不是用不了。
        var toggles = !member.IsProtagonist && member.CanAfford;
        var ink = member.IsProtagonist || member.CanAfford ? PixelTheme.PaperLabel : PixelTheme.PaperLabelDim;
        var block = new VBoxContainer
        {
            Name = $"Member{index}",
            CustomMinimumSize = new Vector2(ExpeditionPrepLayout.CellWidth, ExpeditionPrepLayout.CellHeight),
        };
        block.AddThemeConstantOverride("separation", 0);
        _grid.AddChild(block);

        var (top, topLines) = Part(block, "Top", ExpeditionPrepLayout.CellTopHeight, ExpeditionPrepLayout.CellPadding, 0);
        var nameRow = new HBoxContainer { Name = "NameRow", MouseFilter = MouseFilterEnum.Ignore };
        nameRow.AddThemeConstantOverride("separation", ExpeditionPrepLayout.MarkGap);
        topLines.AddChild(nameRow);
        var check = new TextureRect
        {
            Name = "Check",
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        nameRow.AddChild(check);
        Text(nameRow, "Name", ink).Text = ExpeditionPrepPage.NameLine(member, _text);
        Text(topLines, "Energy", ink).Text = ExpeditionPrepPage.EnergyLine(member, _text);

        var press = new Button
        {
            Name = "Press",
            ThemeTypeVariation = PixelTheme.BoardRow,
            Disabled = !toggles,
            FocusMode = toggles ? FocusModeEnum.All : FocusModeEnum.None,
        };
        CursorSkin.ApplyButtonShape(press);
        press.Pressed += () =>
        {
            if (_prep is { } prep && prep.Toggle(member))
            {
                Refresh();
            }
        };
        top.AddChild(press);

        var (bottom, bottomLines) = Part(block, "Bottom", ExpeditionPrepLayout.CellBottomHeight, 0, ExpeditionPrepLayout.CellPadding);

        // 差多少那一行不灰：灰着的是这一格，为什么带不上要读得清。
        if (ExpeditionPrepPage.ShortLine(member, _text) is { } shortLine)
        {
            Text(bottomLines, "Short", PixelTheme.PaperLabel).Text = shortLine;
            _cells.Add(new Cell(member, check, press, BasicAttack: null, Pick: null));
            return;
        }

        var basicAttack = Text(bottomLines, "BasicAttack", PixelTheme.PaperLabel);
        var pick = new Button { Name = "Pick", ThemeTypeVariation = PixelTheme.BoardRow, FocusMode = FocusModeEnum.All };
        CursorSkin.ApplyButtonShape(pick);
        bottom.AddChild(pick);
        var cell = new Cell(member, check, press, basicAttack, pick);
        pick.Pressed += () => AskBasicAttack(cell);
        _cells.Add(cell);
    }

    /// <summary>一格里的一块：给定那么高，字照给的上下内边距摆（左右照一格的内边距）。要盖按钮的话由调用方往这一块里加。</summary>
    private static (MarginContainer Part, VBoxContainer Lines) Part(Container block, string name, int height, int padTop, int padBottom)
    {
        var part = new MarginContainer { Name = name, CustomMinimumSize = new Vector2(0, height) };
        block.AddChild(part);
        var body = new MarginContainer { Name = "Body", MouseFilter = MouseFilterEnum.Ignore };
        body.AddThemeConstantOverride("margin_left", ExpeditionPrepLayout.CellPadding);
        body.AddThemeConstantOverride("margin_right", ExpeditionPrepLayout.CellPadding);
        body.AddThemeConstantOverride("margin_top", padTop);
        body.AddThemeConstantOverride("margin_bottom", padBottom);
        part.AddChild(body);
        var lines = new VBoxContainer { Name = "Lines", MouseFilter = MouseFilterEnum.Ignore };
        lines.AddThemeConstantOverride("separation", 0);
        body.AddChild(lines);
        return (part, lines);
    }

    /// <summary>点了一格下面那一块：弹出挑兵器攻击那个小窗，挑了就换上、改那一行的字。</summary>
    private void AskBasicAttack(Cell cell)
    {
        if (_prep is not { } prep)
        {
            return;
        }

        var options = prep.BasicAttacks;
        var carried = prep.BasicAttackOf(cell.Member).Id;
        _asking = cell;
        Picker().Ask(
            ExpeditionPrepPage.PickTitle(cell.Member, _text),
            ExpeditionPrepPage.PickOptions(prep, _text),
            options.ToList().FindIndex(s => s.Id == carried),
            _text[ExpeditionPrepPage.BasicAttackKeepKey],
            chosen =>
            {
                if (prep.ChooseBasicAttack(cell.Member, options[chosen]))
                {
                    Refresh();
                }
            });
    }

    /// <summary>挑兵器攻击那个小窗：第一次要挑时才搭、才登记，理由同背包页那一问。</summary>
    private ChoiceDialog Picker()
    {
        if (_picker is null)
        {
            _picker = new ChoiceDialog(PickSurface, _ui, _art, Theme);
            _ui.Register(PickSurface, _picker);
            _picker.Closed += OnPickerClosed;
        }

        return _picker;
    }

    /// <summary>那个小窗关上了：焦点回到点开它的那一块。</summary>
    /// <remarks>推迟到这一帧末尾：小窗刚藏起来，焦点这一刻还在它的按钮上，引擎随后才放掉。</remarks>
    private void OnPickerClosed()
    {
        var pick = _asking?.Pick;
        _asking = null;
        Callable.From(() =>
        {
            if (pick is not null && IsInstanceValid(pick) && pick.IsVisibleInTree())
            {
                pick.GrabFocus();
            }
        }).CallDeferred();
    }

    /// <summary>照现在的挑法改每一格的勾与带的兵器攻击、页顶的人数、最下面的原因与出发按钮。</summary>
    private void Refresh()
    {
        var prep = _prep!;
        foreach (var cell in _cells)
        {
            cell.Check.Texture = prep.IsPicked(cell.Member)
                ? HudPlace.Piece(_art.KitCheckOn, "kit/check_on")
                : HudPlace.Piece(_art.KitCheckOff, "kit/check_off");
            cell.BasicAttack?.Text = ExpeditionPrepPage.BasicAttackLine(prep, cell.Member, _text) ?? "";
        }

        _party.Text = ExpeditionPrepPage.PartyLine(prep, _text);
        _refusal.Text = ExpeditionPrepPage.RefusalLine(prep, _text) ?? "";
        _backAt.Text = ExpeditionPrepPage.BackLine(prep, _text);
        _go.Disabled = prep.Refusals.Count > 0;
        CursorSkin.ApplyButtonShape(_go);
    }

    /// <summary>显示时把焦点放在第一格点得动的上，一格都点不动就放在「不接了」上；关上时告诉打开它的那一方。</summary>
    /// <remarks>推迟到这一帧末尾，理由同确认窗。</remarks>
    private void OnVisibilityChanged()
    {
        if (!IsVisibleInTree())
        {
            _closed();
            return;
        }

        var first = (Control?)_cells.Select(c => c.Press).FirstOrDefault(p => !p.Disabled) ?? _back;
        Callable.From(() =>
        {
            if (IsInstanceValid(first) && first.IsVisibleInTree())
            {
                first.GrabFocus();
            }
        }).CallDeferred();
    }

    private static Label Text(Container parent, string name, string variation)
    {
        var label = new Label { Name = name, ThemeTypeVariation = variation, MouseFilter = MouseFilterEnum.Ignore };
        parent.AddChild(label);
        return label;
    }
}
