using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>基地与城区抬头显示右上角那一块：季节与第几天、天气、时刻、钱，一行一样，靠右对齐。</summary>
/// <remarks>
/// 临时排的四行字，坐在 HUD 的细框上：那一块是作者画的上层件，画好之后照它换（设计仓台账 ART-43）。尺寸与放置从
/// <see cref="HudLayout"/> 取，写什么从 <see cref="DayPanelLines"/> 取，位置走锚点预设（<see cref="HudPlace"/>）；
/// 除 0 与 1 之外不写数字字面量。比框宽的那一行截掉，不撑开框。
///
/// 写什么由调用方塞进来（<see cref="Lines"/>），不每帧去取；它挂在抬头显示那一层上，开着面板时整层藏起来（界面根照导航栈管）。
/// </remarks>
public sealed partial class DayPanelHud : Control
{
    private readonly UIArt _art;
    private readonly Label[] _rows = new Label[DayPanelLines.RowCount];
    private DayPanelLines _lines;
    private Control? _root;

    /// <summary>装一块。写什么由调用方给；框从素材资源取，字体与字色从像素主题取。</summary>
    public DayPanelHud(DayPanelLines lines, UIArt art)
    {
        _lines = lines ?? throw new ArgumentNullException(nameof(lines));
        _art = art ?? throw new ArgumentNullException(nameof(art));
    }

    /// <summary>现在写的那四行。换一份就重写；与现在一样就不动。</summary>
    public DayPanelLines Lines
    {
        get => _lines;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (value == _lines)
            {
                return;
            }

            _lines = value;
            if (_root is not null)
            {
                Refresh();
            }
        }
    }

    public override void _Ready()
    {
        // 铺满所属层，块靠锚点贴角；不吃鼠标。理由同 BaseHud。
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        Theme ??= PixelTheme.Install(_art, out _);

        Build();

        // 等自己的尺寸定下来再摆块，尺寸每变一次重摆一遍；理由同 BaseHud。
        Resized += AnchorBlock;
        AnchorBlock();
        Refresh();
    }

    // 头一回进树早于 _Ready，交给 _Ready 订；基地摘下再挂回时 _Ready 不再跑，在这里订回来。
    public override void _EnterTree()
    {
        if (_root is not null)
        {
            Resized += AnchorBlock;
        }
    }

    public override void _ExitTree() => Resized -= AnchorBlock;

    /// <summary>细框里一列四行，一行一个行高，行与行之间不另空。</summary>
    private void Build()
    {
        var root = HudPlace.Frame(HudBlock.DayPanel, _art);
        var column = new VBoxContainer { Name = "Rows", MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 0);
        root.AddChild(column);

        for (var i = 0; i < _rows.Length; i++)
        {
            _rows[i] = new Label
            {
                Name = $"Row{i + 1}",
                CustomMinimumSize = new Vector2(HudLayout.DayPanelContentWidth, UIMetrics.LineHeight),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                ClipText = true,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            column.AddChild(_rows[i]);
        }

        AddChild(root);
        _root = root;
    }

    private void AnchorBlock()
    {
        if (_root is not null)
        {
            HudPlace.Apply(_root, HudLayout.PlacementOf(HudBlock.DayPanel));
        }
    }

    private void Refresh()
    {
        var lines = _lines.InOrder;
        for (var i = 0; i < _rows.Length; i++)
        {
            _rows[i].Text = lines[i];
        }
    }
}
