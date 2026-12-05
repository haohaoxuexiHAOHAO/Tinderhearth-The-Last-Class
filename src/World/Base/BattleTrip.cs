using Godot;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;
using Tinderhearth.World.Combat;

namespace Tinderhearth.World.Base;

/// <summary>开发期：在基地里按调试键去开那一场摆好的讨伐，打完回到基地，基地一件不变。键登在 <see cref="DebugKeys.BaseEnterBattle"/>。</summary>
/// <remarks>
/// 回来不重载基地：进去时把基地那一整棵树从场景树上摘下来、不释放，打完再挂回去，是 Godot 文档「Change scenes manually」里
/// 「Remove the existing scene from the tree」那一种（https://docs.godotengine.org/en/4.7/tutorials/scripting/change_scenes_manually.html）。
/// 所以地、背包、日期与进去之前没存档的改动都还在；这一场不碰存档，打到一半退出游戏，下次照存档从基地开始。
///
/// 摘下再挂回时各节点的 _Ready 不再跑，挂回之后输入与每帧处理照旧；基地没摆镜头，画面的偏移也回到原样（实测）。
/// 离开树时解掉的订阅与登记，进树时要接回来，不然挂回之后那一处静默失灵：基地里的节点都照代码仓 CONVENTIONS.md 的
/// 「事件订阅」写。
///
/// 摘与挂都推迟到这一帧末尾：按键与「这一场结束了」都是从别的节点的回调里来的，当场改场景树会动到引擎正在走的那一圈。
/// 输入门面那道闸关着时（睡下到醒来那一段）不进；面板开着时世界停着，本节点收不到按键，所以也进不去。
/// 那一场没打完就离开了场景树（讨伐时关掉游戏就是这样），摘下来的基地不在树上、引擎不会替它收拾，那时由本节点释放它。
/// </remarks>
public sealed partial class BattleTrip : Node
{
    private PackedScene _battle = null!;
    private InputRouter _router = null!;
    private SceneTree? _tree;
    private Node? _home;
    private BattleStage? _stage;

    /// <summary>打的是哪一场：根节点挂 <see cref="BattleStage"/> 的那个场景，接的是 <c>scenes/battle/battle.tscn</c>。</summary>
    [Export]
    public PackedScene? Battle { get; set; }

    /// <summary>输入门面。它那道闸关着时不进。</summary>
    [Export]
    public InputRouter? Router { get; set; }

    public override void _Ready()
    {
        _battle = Battle ?? throw Missing(nameof(Battle), $"那一场讨伐的场景（根节点挂 {nameof(BattleStage)} 的那个 .tscn）");
        _router = Router ?? throw Missing(nameof(Router), $"输入门面（挂了 {nameof(InputRouter)} 的节点）");
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key
            || !InputMapInstaller.IsDebugKey(key, DebugKeys.BaseEnterBattle))
        {
            return;
        }

        GetViewport().SetInputAsHandled();
        if (_home is not null)
        {
            return;
        }

        if (!_router.Gate.IsOpen)
        {
            GD.Print("[战斗] 输入关着（", string.Join("、", _router.Gate.Holders), "），这一下不进");
            return;
        }

        var tree = GetTree();
        if (tree.CurrentScene is not { } home || !home.IsAncestorOf(this))
        {
            throw new InvalidOperationException(
                $"{nameof(BattleTrip)}（节点 {Name}）不在当前场景里 —— 它要摆在基地那个场景里，进去时摘下的是它所在的那一整个场景");
        }

        _tree = tree;
        _home = home;
        Callable.From(Leave).CallDeferred();
    }

    /// <summary>摘下基地、挂上那一场。先造好那一场再动场景树：造不出来时基地还在原处。</summary>
    private void Leave()
    {
        var tree = _tree!;
        var home = _home!;
        var node = _battle.Instantiate();
        if (node is not BattleStage stage)
        {
            node.Free();
            _tree = null;
            _home = null;
            throw new InvalidOperationException(
                $"{nameof(BattleTrip)}（节点 {Name}）的 {nameof(Battle)}（{_battle.ResourcePath}）根节点没挂 {nameof(BattleStage)} —— "
                    + "要接讨伐的那个场景");
        }

        _stage = stage;
        stage.Finished += OnFinished;
        stage.TreeExiting += OnStageLeaving;
        tree.Root.RemoveChild(home);
        tree.Root.AddChild(stage);
        tree.CurrentScene = stage;
        GD.Print("[战斗] 从基地进来打一场；基地先摘下来放着，打完挂回去");
    }

    /// <summary>那个窗关了、这一场结束了：推迟到这一帧末尾再换回基地。</summary>
    private void OnFinished(BattleOutcome outcome) => Callable.From(() => Return(outcome)).CallDeferred();

    /// <summary>拿走那一场、把基地挂回原处。</summary>
    private void Return(BattleOutcome outcome)
    {
        var tree = _tree!;
        var home = _home!;
        var stage = _stage!;
        stage.Finished -= OnFinished;
        stage.TreeExiting -= OnStageLeaving;
        tree.Root.RemoveChild(stage);
        stage.QueueFree();
        tree.Root.AddChild(home);
        tree.CurrentScene = home;
        _tree = null;
        _home = null;
        _stage = null;
        GD.Print("[战斗] 这一场打完了（", outcome, "），回到基地");
    }

    /// <summary>那一场没打完就离开了场景树：基地回不去了，释放它（连同本节点），不然它一直留在内存里。</summary>
    private void OnStageLeaving()
    {
        var home = _home;
        _tree = null;
        _home = null;
        _stage = null;
        home?.Free();
    }

    private InvalidOperationException Missing(string exportName, string what) =>
        new($"{nameof(BattleTrip)}（节点 {Name}）的 {exportName} 没接上 —— 它要的是{what}");
}
