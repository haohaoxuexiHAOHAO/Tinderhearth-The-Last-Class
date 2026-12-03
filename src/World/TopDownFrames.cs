using Godot;

namespace Tinderhearth.World;

/// <summary>俯视角色那份 SpriteFrames 里的动画名：「动作_朝向」，动作是待机与行走，朝向是上下左右四个词之一。</summary>
/// <remarks>
/// 基地里走动的角色与战斗里站位上的角色读同一份图：一个角色一份 SpriteFrames 存成单独的 .tres，两个场景接同一份
/// （烬那一份是 assets/self-drawn/player_topdown/jin_frames.tres，设计仓 production/像素绘制原则.md 的「战斗表现」一节）。
/// 战斗区域里只播其中的待机：谁都不播走路帧，走一格由代码跳一下，所以只在战斗里出现的人那一份只有四段待机
/// （理由在设计仓 decisions/ADR-0038-战斗里不播走路帧.md）。
///
/// 所以动画名只在这里定，要哪几个动作也只在这里定（<see cref="Walking"/>、<see cref="Standing"/>）。代码请求的与载入时核的
/// 是同一组配对（<see cref="Missing"/>），另写一份清单的话会出现核了八个却请求第九个，而那一下要等玩家真的转到那一向才炸。
///
/// 每个朝向各一套，代码不做水平翻转，理由在设计仓 decisions/ADR-0021-每个朝向各画一套不做水平翻转.md。
/// 朝向的四个词与输入动作名（<see cref="Rules.UI.InputActions.MoveDown"/> 那一组）是同一组词。
/// </remarks>
internal static class TopDownFrames
{
    /// <summary>待机。</summary>
    public const string Idle = "idle";

    /// <summary>行走。</summary>
    public const string Walk = "walk";

    /// <summary>基地与城区里走动的人要的动作：待机与行走（<see cref="Base.BaseWalker"/>）。</summary>
    public static readonly IReadOnlyList<string> Walking = [Idle, Walk];

    /// <summary>战斗区域里站位上的人要的动作：只有待机（<see cref="Combat.BattleSpot"/>）。</summary>
    public static readonly IReadOnlyList<string> Standing = [Idle];

    private static readonly Vector2I[] Facings = [Vector2I.Down, Vector2I.Up, Vector2I.Left, Vector2I.Right];

    /// <summary>一个动作加一个朝向对应哪个动画名。</summary>
    public static string AnimationName(string action, Vector2I facing) => $"{action}_{FacingWord(facing)}";

    /// <summary>这份 SpriteFrames 缺这几个动作的哪几个动画，每个动作四个朝向各一个；都在是空表。</summary>
    public static string[] Missing(SpriteFrames frames, IReadOnlyList<string> actions)
    {
        ArgumentNullException.ThrowIfNull(frames);
        ArgumentNullException.ThrowIfNull(actions);
        return [.. actions
            .SelectMany(action => Facings.Select(facing => AnimationName(action, facing)))
            .Where(name => !frames.HasAnimation(name))];
    }

    /// <summary>走这一步时朝哪一向：横着有分量就朝左右，否则朝上下。斜着走一步也朝左右，四向贴图配上斜着的位移，读不出缺了什么。</summary>
    public static Vector2I FacingOf(Vector2I step) => step switch
    {
        { X: > 0 } => Vector2I.Right,
        { X: < 0 } => Vector2I.Left,
        { Y: < 0 } => Vector2I.Up,
        _ => Vector2I.Down,
    };

    /// <summary>朝向对应的那个英文词。</summary>
    private static string FacingWord(Vector2I facing) => facing switch
    {
        _ when facing == Vector2I.Up => "up",
        _ when facing == Vector2I.Left => "left",
        _ when facing == Vector2I.Right => "right",
        _ => "down",
    };
}
