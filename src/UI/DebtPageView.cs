using Godot;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>债务那一页从哪读、还了或被拒时找谁说。基地那片地在就绪时交给游戏菜单。</summary>
/// <param name="World">现在那一份世界：钱从主角的钱包出，抵的是他欠的那份债。每次打开现读：睡一觉之后世界状态换了一份。</param>
/// <param name="Economy">经济那一份配置：「还多少」那几档、季利率与第一季免不免息。</param>
/// <param name="Notify">还了、被拒的那一下屏上出一行字（即时提示）。</param>
public sealed record DebtPageSource(Func<WorldState> World, EconomyConfig Economy, Action<string> Notify);

/// <summary>
/// 游戏菜单经营那一组里债务那一页：顶上一行写欠的是谁的钱，右端写主角有多少钱；下面写还欠本金、欠着的利息、每季利率与
/// 这一季末会记多少；再下面「还多少」那几种一种一行，左边一个按钮，右边写这一下怎么抵或为什么还不了。
/// </summary>
/// <remarks>
/// 写什么判在规则层（<see cref="DebtPage"/>），还不还得了、还了动什么判在 <see cref="Repaying"/>，怎么排在 <see cref="DebtPageLayout"/>；
/// 本类只把它们翻成节点，不设一个颜色，按钮与字的样子从主题取。这一页没有参考图，是先拼的临时那一版，作者画好界面图之后整体换掉。
///
/// 还不了的那一种按钮灰着，为什么写在它右边。点一个按钮先弹一道确认，写清还多少、先抵利息多少、再抵本金多少，点了确认才还；
/// 还了屏上一行字说还了多少、还欠多少。按钮右边那一行写不下时末尾写省略号，全句在那一问里。
///
/// 每次 <see cref="Refresh"/> 都照世界的当前值重画：游戏菜单开着时世界停着，钱与债只在这一页自己手里变。
/// </remarks>
public sealed partial class DebtPageView : VBoxContainer, IGameMenuPage
{
    /// <summary>还之前那一问是哪一个界面：挂在弹窗那一层，动的是主角的钱，归操作类。</summary>
    public static readonly UISurface AskSurface = new("debt.ask", UILayer.Dialog, SurfaceKind.Manage);

    private readonly TextCatalog _text;
    private readonly DebtPageSource _source;
    private readonly UIRoot _ui;
    private readonly Theme _theme;
    private readonly IReadOnlyList<RepayChoice> _choices;
    private readonly Label _money;
    private readonly Label[] _facts;
    private readonly Button[] _buttons;
    private readonly Label[] _lines;
    private ConfirmDialog? _confirm;
    private int _asked;

    /// <summary>搭一页。素材资源、文本表、界面根与主题由游戏菜单给，从哪读由基地那片地给。</summary>
    /// <param name="art">素材资源：钱的图从这里取。</param>
    /// <param name="text">文本表。</param>
    /// <param name="source">从哪读、还了或被拒时找谁说。</param>
    /// <param name="ui">界面根：还之前那一问登记在它上面、经它的导航栈开关。</param>
    /// <param name="theme">像素主题：那一问不在游戏菜单下面，接不到游戏菜单那一份，由这里转交。</param>
    public DebtPageView(UIArt art, TextCatalog text, DebtPageSource source, UIRoot ui, Theme theme)
    {
        ArgumentNullException.ThrowIfNull(art);
        _text = text ?? throw new ArgumentNullException(nameof(text));
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        _theme = theme ?? throw new ArgumentNullException(nameof(theme));
        _choices = DebtPage.Choices(_source.Economy);
        Name = "DebtPage";

        // 这几块的高与间距跟 DebtPageLayout 逐项对应：顶上一行、隔一组、债那几行、隔一组、「还多少」那几行。
        AddThemeConstantOverride("separation", BagPageLayout.GroupGap);
        var toolbar = new HBoxContainer { Name = "Toolbar", CustomMinimumSize = new Vector2(0, BagPageLayout.ToolbarHeight) };
        toolbar.AddThemeConstantOverride("separation", BagPageLayout.GroupGap);
        AddChild(toolbar);

        var lender = Text(toolbar, "Lender");
        lender.Text = _text[DebtPage.LenderKey];
        lender.SizeFlagsVertical = SizeFlags.ShrinkCenter;

        // 中间那一段撑开，把钱推到右端，与背包页、订货页同一个位置。
        toolbar.AddChild(new Control { Name = "Gap", SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        var money = new HBoxContainer { Name = "Money" };
        money.AddThemeConstantOverride("separation", UIMetrics.ItemGap);
        toolbar.AddChild(money);
        money.AddChild(new TextureRect
        {
            Name = "Coin",
            Texture = HudPlace.Piece(art.PanelCoin, "panel/coin"),
            StretchMode = TextureRect.StretchModeEnum.Keep,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        });
        _money = Text(money, "Amount");
        _money.SizeFlagsVertical = SizeFlags.ShrinkCenter;

        var facts = new VBoxContainer { Name = "Facts", MouseFilter = MouseFilterEnum.Ignore };
        facts.AddThemeConstantOverride("separation", 0);
        AddChild(facts);
        _facts = [.. Enumerable.Range(0, DebtPageLayout.FactLineCount).Select(i => Text(facts, $"Fact{i}"))];

        var choices = new VBoxContainer { Name = "Choices" };
        choices.AddThemeConstantOverride("separation", DebtPageLayout.ChoiceGap);
        AddChild(choices);
        _buttons = new Button[_choices.Count];
        _lines = new Label[_choices.Count];
        for (var i = 0; i < _choices.Count; i++)
        {
            var row = new HBoxContainer { Name = $"Choice{i}" };
            row.AddThemeConstantOverride("separation", BagPageLayout.GroupGap);
            choices.AddChild(row);

            var index = i;
            var button = new Button
            {
                Name = "Repay",
                Text = DebtPage.ChoiceLabel(_choices[i], _text),
                FocusMode = FocusModeEnum.All,
                CustomMinimumSize = new Vector2(DebtPageLayout.ChoiceButtonWidth, BagPageLayout.ButtonHeight),
            };
            button.Pressed += () => AskRepay(index);
            CursorSkin.ApplyButtonShape(button);
            row.AddChild(button);
            _buttons[i] = button;

            var line = Text(row, "Line");
            line.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            line.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            line.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            _lines[i] = line;
        }
    }

    /// <summary>照世界的当前值重画：有多少钱、债那几行、每一种还多少灰不灰、右边那一行写什么。</summary>
    public void Refresh()
    {
        var world = _source.World();
        _money.Text = MoneyText.Of(world.Wallet.Copper, _text);

        var facts = DebtPage.FactLines(world.Debt, world.Date, _source.Economy, _text);
        for (var i = 0; i < _facts.Length; i++)
        {
            _facts[i].Text = i < facts.Count ? facts[i] : string.Empty;
        }

        for (var i = 0; i < _choices.Count; i++)
        {
            var quote = Repaying.QuoteOf(world.Wallet, world.Debt, _choices[i]);
            _buttons[i].Disabled = !quote.CanRepay;
            _lines[i].Text = DebtPage.ChoiceLine(quote, _text);
        }
    }

    /// <summary>点了一种还多少：还得了就先问一句，点了确认才还。还不了时那个按钮是灰的，按不到这里。</summary>
    private void AskRepay(int index)
    {
        var world = _source.World();
        var choice = _choices[index];
        var quote = Repaying.QuoteOf(world.Wallet, world.Debt, choice);
        if (!quote.CanRepay)
        {
            return;
        }

        _asked = index;
        Ask().Ask(DebtPage.Ask(quote, _text), _text[DebtPage.AskYesKey], _text[DebtPage.AskNoKey], () => Repay(choice));
    }

    /// <summary>还：扣钱、先抵利息再抵本金，屏上一行字说结果；那一问开着时世界停着，被拒只会是问之后又有人动了钱。</summary>
    private void Repay(RepayChoice choice)
    {
        var world = _source.World();
        var result = Repaying.Repay(world, choice);
        var line = DebtPage.ResultLine(result, world.Debt, _text);
        _source.Notify(line);
        GD.Print("[还债] ", line, "（本金 ", world.Debt.PrincipalCopper, " 铜、利息 ", world.Debt.InterestCopper, " 铜，钱包 ",
                 world.Wallet.Copper, " 铜）");
        Refresh();
    }

    /// <summary>还之前那一问：第一次要还时才搭、才登记，理由与订货页那一问相同（界面根可能还没就绪）。</summary>
    private ConfirmDialog Ask()
    {
        if (_confirm is null)
        {
            _confirm = new ConfirmDialog(AskSurface, _ui, _theme);
            _ui.Register(AskSurface, _confirm);
            _confirm.Closed += OnAskClosed;
        }

        return _confirm;
    }

    /// <summary>
    /// 那一问关上了：焦点回到点的那个按钮；它灰了（还清了、或者钱不够了）就给第一个还亮着的，都灰了就不给。
    /// 鼠标点了那一问上的按钮时回来的焦点不画，与订货页同一个口径。
    /// </summary>
    private void OnAskClosed()
    {
        var hide = _confirm!.ClosedByPointer;
        Callable.From(() =>
        {
            if (!IsVisibleInTree())
            {
                return;
            }

            var target = !_buttons[_asked].Disabled ? _buttons[_asked] : _buttons.FirstOrDefault(b => !b.Disabled);
            target?.GrabFocus(hideFocus: hide);
        }).CallDeferred();
    }

    private static Label Text(Container parent, string name)
    {
        var label = new Label { Name = name, ThemeTypeVariation = PixelTheme.PaperLabel, MouseFilter = MouseFilterEnum.Ignore };
        parent.AddChild(label);
        return label;
    }
}
