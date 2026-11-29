using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>出手顺序那一排里的一个人：画什么、是不是轮到他、是不是被接管了。</summary>
/// <param name="Picture">他的小头像，或者还没画时写的那一个字。</param>
/// <param name="Current">现在轮到他。</param>
/// <param name="TakenOver">他这一轮被接管了，轮到他时由玩家操作。</param>
public sealed record TurnOrderEntry(ItemPicture Picture, bool Current, bool TakenOver);

/// <summary>技能栏上的一招：写什么、点不点得了、是不是正在瞄准。</summary>
/// <param name="Name">这一招的名字。</param>
/// <param name="Enabled">点得了：轮到玩家操作的人、没在冷却、占回合的话那一件还没用掉。</param>
/// <param name="Aiming">正在瞄准这一招：按钮按下去的样子，再点一次取消。</param>
public sealed record SkillButtonState(string Name, bool Enabled, bool Aiming);

/// <summary>打一场仗时屏上一直在的那两块：上面一排出手顺序的小头像，下面一行技能栏加一个结束回合的按钮。</summary>
/// <remarks>
/// 规矩在工作区根 desc/战斗规则.md 的「画面上一直显示的」与「技能栏与操作」：出手顺序标出现在轮到谁；技能栏在屏幕下方一行，
/// 放着现在操作的人会的招，技能格不绑键，左键点。被接管的那一个在出手顺序里另标一个记号。
///
/// 两块由代码照作者画的件拼（头像框、迷你记号、按钮与 HUD 的细框），没有参考图，是灰盒：美术画好之后照作者的眼光重排。
/// 小头像还没画时写名字的第一个字，与背包里没画的图标同一个写法（<see cref="IconPlaceholder"/>）。
///
/// 技能栏那一块挡鼠标：点在栏上不会落到底下那一格。按钮不拿焦点：这一份先做鼠标，键盘与手柄走格子光标另立一条（设计仓台账 UI-71）。
///
/// 按钮都是本节点自己建的子节点、跟着它一起释放，所以按下去的订阅随按钮走，不另解绑。本节点就绪之后会被界面根挪到常驻显示那一层，
/// 挪的时候离开再进一次树，在 _ExitTree 里解绑的话挪的那一下就解掉了（实测：无头跑一次，退出时引擎报解绑一个不存在的连接，
/// 就是挪的那一下已经解过）。
/// </remarks>
public sealed partial class BattleHud : Control, IPlacedUI
{
    private UIArt _art = null!;
    private HBoxContainer _order = null!;
    private HBoxContainer _skills = null!;
    private Button _endTurn = null!;

    /// <summary>素材资源。头像框、迷你记号与那一栏的框从它取，缺了或缺格当场报错并一次列全。</summary>
    [Export]
    public UIArt? Art { get; set; }

    /// <summary>这两块挂在常驻显示那一层。</summary>
    public UILayer Layer => UILayer.Hud;

    /// <summary>点了技能栏上的第几招（从 0 数），照上一次 <see cref="Show"/> 给的先后。</summary>
    public event Action<int>? SkillPressed;

    /// <summary>点了结束回合。</summary>
    public event Action? EndTurnPressed;

    public override void _Ready()
    {
        _art = UIArtGuard.Require(Art, $"{nameof(BattleHud)}（节点 {Name}）");
        MouseFilter = MouseFilterEnum.Ignore;

        _order = new HBoxContainer { Name = "TurnOrder", MouseFilter = MouseFilterEnum.Ignore };
        _order.AddThemeConstantOverride("separation", UIMetrics.ItemGap);
        AddChild(_order);
        _order.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop, LayoutPresetMode.Minsize);
        _order.GrowHorizontal = GrowDirection.Both;
        _order.OffsetTop = UIMetrics.SafeMargin;

        var bar = new PanelContainer { Name = "SkillBar", MouseFilter = MouseFilterEnum.Stop };
        bar.AddThemeStyleboxOverride("panel", PixelTheme.Box(_art.KitFrameThinDark, UIMetrics.PanelPadding, UIMetrics.PanelPadding));
        AddChild(bar);
        bar.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom, LayoutPresetMode.Minsize);
        bar.GrowHorizontal = GrowDirection.Both;
        bar.GrowVertical = GrowDirection.Begin;
        bar.OffsetBottom = -UIMetrics.SafeMargin;

        var row = new HBoxContainer { Name = "Row", MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", UIMetrics.Grid);
        bar.AddChild(row);

        _skills = new HBoxContainer { Name = "Skills", MouseFilter = MouseFilterEnum.Ignore };
        _skills.AddThemeConstantOverride("separation", UIMetrics.ItemGap);
        row.AddChild(_skills);

        _endTurn = NewButton("EndTurn");
        _endTurn.Pressed += OnEndTurnPressed;
        row.AddChild(_endTurn);
    }

    /// <summary>换成这一份：出手顺序照给的先后从左往右排，技能栏照给的先后排，结束回合那个按钮点不点得了。</summary>
    public void Show(IReadOnlyList<TurnOrderEntry> order, IReadOnlyList<SkillButtonState> skills, bool canEndTurn, string endTurnText)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(skills);

        Clear(_order);
        foreach (var entry in order)
        {
            _order.AddChild(Portrait(entry));
        }

        Clear(_skills);
        for (var i = 0; i < skills.Count; i++)
        {
            var index = i;
            var button = NewButton($"Skill{i}");
            button.Text = skills[i].Name;
            button.ToggleMode = true;
            button.ButtonPressed = skills[i].Aiming;
            button.Disabled = !skills[i].Enabled;
            button.Pressed += () => SkillPressed?.Invoke(index);
            _skills.AddChild(button);
        }

        _endTurn.Text = endTurnText;
        _endTurn.Disabled = !canEndTurn;
    }

    /// <summary>出手顺序里的一个人：上面一个记号的位置（轮到他时画朝下的箭头），中间头像框，下面一个记号的位置（被接管时画那个指针）。</summary>
    /// <remarks>记号不画时也留着那一格，于是一排头像的高低不跟着跳。</remarks>
    private Control Portrait(TurnOrderEntry entry)
    {
        var column = new VBoxContainer { Name = "Entry", MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 0);
        column.AddChild(Marker(entry.Current ? _art.KitMiniDown : null, "kit/mini_down"));

        var frame = new Control
        {
            Name = "Frame",
            CustomMinimumSize = Vector2.One * HudLayout.PortraitSize,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        frame.AddChild(HudPlace.Picture(_art.HudPortraitFrame, "hud/portrait_frame"));
        var inside = new Vector2(HudLayout.PortraitInset, HudLayout.PortraitInset);
        if (entry.Picture.Texture is { } texture)
        {
            var picture = HudPlace.Picture(texture, "小头像");
            picture.Position = inside;
            frame.AddChild(picture);
        }
        else
        {
            frame.AddChild(new Label
            {
                Name = "Placeholder",
                Text = entry.Picture.Placeholder,
                Position = inside,
                Size = Vector2.One * UIMetrics.IconSmall,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = MouseFilterEnum.Ignore,
            });
        }

        column.AddChild(frame);
        column.AddChild(Marker(entry.TakenOver ? _art.KitMiniCursor : null, "kit/mini_cursor"));
        return column;
    }

    /// <summary>一个迷你记号那么大的一格，画这一张；不画时空着。</summary>
    private static Control Marker(Texture2D? texture, string piece)
    {
        var slot = new CenterContainer
        {
            Name = "Marker",
            CustomMinimumSize = new Vector2(HudLayout.PortraitSize, UIMetrics.Mini),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        if (texture is not null)
        {
            slot.AddChild(HudPlace.Picture(texture, piece));
        }

        return slot;
    }

    private static Button NewButton(string name)
    {
        var button = new Button { Name = name, FocusMode = FocusModeEnum.None, ActionMode = BaseButton.ActionModeEnum.Release };
        CursorSkin.ApplyButtonShape(button);
        return button;
    }

    private static void Clear(Node parent)
    {
        foreach (var child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }

    private void OnEndTurnPressed() => EndTurnPressed?.Invoke();
}
