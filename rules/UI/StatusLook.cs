namespace Tinderhearth.Rules.UI;

/// <summary>一种状态挂着时冒的小点怎么动（工作区根 desc/战斗规则.md 的「状态在身上的样子」那张粒子表）。</summary>
public enum StatusMotion
{
    /// <summary>没选：载入时被拒。</summary>
    NotSet,

    /// <summary>往上飘：火星、小泡、自然回复的光点、头顶飘出的小心。</summary>
    Rise,

    /// <summary>往下落：血珠、雪花。</summary>
    Fall,

    /// <summary>绕着转：符文、小黑点绕着身子，星星绕着头顶。</summary>
    Orbit,

    /// <summary>原地一闪一闪：小电光、身上的白色裂纹。</summary>
    Flicker,

    /// <summary>不动的一个记号，在头顶：准星、叉、漩涡。</summary>
    Still,

    /// <summary>脚下长出来：藤蔓。</summary>
    Ground,

    /// <summary>横着飘：眼前的黑雾点。</summary>
    Haze,
}

/// <summary>冒在哪一块：身子周围、头顶、脚下、眼前。</summary>
public enum StatusArea
{
    /// <summary>没选：载入时被拒。</summary>
    NotSet,

    /// <summary>身子周围：轮廓那一圈。</summary>
    Body,

    /// <summary>头顶：在血条下面。</summary>
    Head,

    /// <summary>脚下。</summary>
    Feet,

    /// <summary>眼前：头顶往下几像素那一条。</summary>
    Eyes,
}

/// <summary>一颗是什么样子：一个点，或者一个按游戏像素画的小记号。</summary>
public enum StatusShape
{
    /// <summary>没选：载入时被拒。</summary>
    NotSet,

    /// <summary>一个方点，边长是那一份写的大小。</summary>
    Dot,

    /// <summary>小十字，3×3：雪花、星星。</summary>
    Plus,

    /// <summary>准星，7×7。</summary>
    Crosshair,

    /// <summary>大准星，9×9。</summary>
    BigCrosshair,

    /// <summary>叉，5×5。</summary>
    Cross,

    /// <summary>小心，5×4。</summary>
    Heart,

    /// <summary>漩涡，5×5，转着。</summary>
    Vortex,

    /// <summary>符文，3×4。</summary>
    Rune,

    /// <summary>藤蔓：一根从脚下往上弯的线。</summary>
    Vine,

    /// <summary>裂纹：一道斜着的折线。</summary>
    Crack,
}

/// <summary>一种状态的样子交给规则层核的那几格：检查器里配的原样（<c>src/World/Combat/StatusLook.cs</c>）。</summary>
/// <param name="StatusId">哪一种状态；自然回复那两份是空的。</param>
/// <param name="Motion">怎么动。</param>
/// <param name="Area">冒在哪一块。</param>
/// <param name="Shape">一颗什么样子。</param>
/// <param name="Layer">画在人身后还是身前。</param>
/// <param name="Colors">
/// 颜色，写色板里那一项的名字，一到四个：飘的、落的、闪的一颗从出生到消失照先后一档一档换；转的、不动的、长出来的一颗一个，轮着取。
/// </param>
/// <param name="CountAtOneLayer">一层时同时冒几颗，至少 1。</param>
/// <param name="CountPerLayer">每多一层多几颗，不为负；小数照算，冒几颗向下取整。</param>
/// <param name="CountMax">最多几颗，在 1 到 <see cref="StatusLookMath.MaxCount"/> 之间。</param>
/// <param name="LifetimeSeconds">一颗从出生到消失几秒，要为正。</param>
/// <param name="Speed">多快：飘、落、横着飘是每秒几像素，转是每秒几圈，要为正。</param>
/// <param name="Size">一个点的边长，1 到 3 像素；记号的大小是定的，不看它。</param>
public sealed record StatusLookSpec(
    string StatusId,
    StatusMotion Motion,
    StatusArea Area,
    StatusShape Shape,
    EffectLayer Layer,
    IReadOnlyList<string> Colors,
    int CountAtOneLayer,
    double CountPerLayer,
    int CountMax,
    double LifetimeSeconds,
    double Speed,
    int Size);

/// <summary>样子那几份共用的几格：轮流时隔多久换一种、自然回复那一阵冒多久、撒的范围比他那张图宽出多少。</summary>
/// <param name="RotateSeconds">同时挂几种时，隔几秒换下一种，要为正。</param>
/// <param name="BurstSeconds">自然回复那一阵新冒几秒，要为正；冒出来的照常飘完。</param>
/// <param name="SideMargin">撒的范围比他那张图左右各宽几像素，不为负。</param>
/// <param name="TopMargin">比他头顶高出几像素，不为负：往上飘的从这里飘出去。</param>
/// <param name="BottomMargin">比他脚底低几像素，不为负：脚下的藤蔓画在这里。</param>
/// <param name="HeadDrop">头顶那一块的记号，中心在头顶往下几像素，不为负：记号整个在血条下面。</param>
public sealed record StatusLookSettings(
    double RotateSeconds, double BurstSeconds, int SideMargin, int TopMargin, int BottomMargin, int HeadDrop);

/// <summary>样子那几份配得对不对，一次全报：每一格的范围、颜色在不在色板里、冒粒子的那几种状态每一种都要有、不许重复。</summary>
public static class StatusLookCheck
{
    /// <summary>
    /// 冒粒子的那几种状态，照工作区根 desc/战斗规则.md「状态在身上的样子」那张粒子表：每一种都要配一份样子。
    /// 自然回复那两份另配，不在这里。
    /// </summary>
    public static IReadOnlyList<string> ParticleStatuses { get; } =
    [
        "burn", "bleed", "poison", "paralysis", "chill", "cursed", "charm", "plague",
        "rooted", "frenzy", "stun", "silence", "blind", "marked", "death_mark", "exposed",
    ];

    /// <summary>样子那几份哪几处不对，一处一行；全对是空的。</summary>
    /// <param name="looks">每种状态那一份，照检查器里的先后；空着的一格是 <c>null</c>。</param>
    /// <param name="hpRegen">回 HP 那一阵的样子。</param>
    /// <param name="mpRegen">回 MP 那一阵的样子。</param>
    /// <param name="settings">共用的那几格。</param>
    /// <param name="palette">色板：项名与颜色。</param>
    public static IReadOnlyList<string> Problems(
        IReadOnlyList<StatusLookSpec?> looks,
        StatusLookSpec? hpRegen,
        StatusLookSpec? mpRegen,
        StatusLookSettings settings,
        IReadOnlyDictionary<string, PixelColor> palette)
    {
        ArgumentNullException.ThrowIfNull(looks);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(palette);
        var problems = new List<string>();
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < looks.Count; i++)
        {
            if (looks[i] is not { } look)
            {
                problems.Add($"Looks 第 {i} 项（从 0 数）是空的");
                continue;
            }

            if (!ParticleStatuses.Contains(look.StatusId))
            {
                problems.Add($"Looks 第 {i} 项配的「{look.StatusId}」不冒粒子 —— 冒粒子的只有 {string.Join("、", ParticleStatuses)}");
            }
            else if (seen.TryGetValue(look.StatusId, out var first))
            {
                problems.Add($"Looks 第 {first} 项与第 {i} 项都配给了「{look.StatusId}」 —— 复制出来的那一份多半没改 Status Id");
            }
            else
            {
                seen[look.StatusId] = i;
            }

            problems.AddRange(LookProblems($"「{look.StatusId}」那一份", look, palette));
        }

        problems.AddRange(ParticleStatuses.Where(id => !seen.ContainsKey(id)).Select(id => $"「{id}」没有样子 —— 在 Looks 里给它配一份"));
        problems.AddRange(hpRegen is null ? ["Hp Regen 没配 —— 回 HP 那一阵的样子"] : LookProblems("回 HP 那一阵", hpRegen, palette));
        problems.AddRange(mpRegen is null ? ["Mp Regen 没配 —— 回 MP 那一阵的样子"] : LookProblems("回 MP 那一阵", mpRegen, palette));
        problems.AddRange(SettingsProblems(settings));
        return problems;
    }

    private static IEnumerable<string> LookProblems(string what, StatusLookSpec look, IReadOnlyDictionary<string, PixelColor> palette)
    {
        if (look.Motion == StatusMotion.NotSet)
        {
            yield return $"{what}的 Motion（怎么动）没选";
        }

        if (look.Area == StatusArea.NotSet)
        {
            yield return $"{what}的 Area（冒在哪一块）没选";
        }

        if (look.Shape == StatusShape.NotSet)
        {
            yield return $"{what}的 Shape（一颗什么样子）没选";
        }

        if (look.Layer == EffectLayer.NotSet)
        {
            yield return $"{what}的 Layer 没选 —— 选 Behind（画在人身后）或 Front（画在人身前）";
        }

        if (look.Colors.Count is < 1 or > StatusLookMath.MaxColors)
        {
            yield return $"{what}的 Colors 要写一到 {StatusLookMath.MaxColors} 个色板里的项名，现在 {look.Colors.Count} 个";
        }

        foreach (var name in look.Colors.Where(name => !palette.ContainsKey(name)))
        {
            yield return $"{what}的 Colors 里「{name}」不在色板里 —— 写色板里那一项的名字，例如 flame 3";
        }

        if (look.CountAtOneLayer < 1)
        {
            yield return $"{what}的 Count At One Layer 要至少 1，现在是 {look.CountAtOneLayer}";
        }

        if (!(double.IsFinite(look.CountPerLayer) && look.CountPerLayer >= 0))
        {
            yield return $"{what}的 Count Per Layer 不能为负";
        }

        if (look.CountMax is < 1 or > StatusLookMath.MaxCount)
        {
            yield return $"{what}的 Count Max 要在 1 到 {StatusLookMath.MaxCount} 之间，现在是 {look.CountMax}";
        }

        if (!(double.IsFinite(look.LifetimeSeconds) && look.LifetimeSeconds > 0))
        {
            yield return $"{what}的 Lifetime Seconds 要为正";
        }

        if (!(double.IsFinite(look.Speed) && look.Speed > 0))
        {
            yield return $"{what}的 Speed 要为正";
        }

        if (look.Size is < 1 or > 3)
        {
            yield return $"{what}的 Size 要在 1 到 3 之间，现在是 {look.Size}";
        }
    }

    private static IEnumerable<string> SettingsProblems(StatusLookSettings settings)
    {
        if (!(double.IsFinite(settings.RotateSeconds) && settings.RotateSeconds > 0))
        {
            yield return "Rotate Seconds（隔几秒换下一种）要为正";
        }

        if (!(double.IsFinite(settings.BurstSeconds) && settings.BurstSeconds > 0))
        {
            yield return "Burst Seconds（自然回复那一阵冒几秒）要为正";
        }

        if (settings.SideMargin < 0 || settings.TopMargin < 0 || settings.BottomMargin < 0 || settings.HeadDrop < 0)
        {
            yield return "Side Margin、Top Margin、Bottom Margin 与 Head Drop 都不能为负";
        }
    }
}

/// <summary>样子那几份照局面换算：几层冒几颗，撒的那一块摆在哪。</summary>
public static class StatusLookMath
{
    /// <summary>一份最多几颗：着色器里一份照这么多颗算。</summary>
    public const int MaxCount = 32;

    /// <summary>一份最多几个颜色：desc 那张表里最多的一种写了四个（寒冷、瘟疫）。</summary>
    public const int MaxColors = 4;

    /// <summary>几层时同时冒几颗：一层时那么多，每多一层多那么多，到最多为止，向下取整（desc：层数越多冒得越密）。</summary>
    public static int CountOf(StatusLookSpec look, int layers)
    {
        ArgumentNullException.ThrowIfNull(look);
        ArgumentOutOfRangeException.ThrowIfLessThan(layers, 1);
        var count = look.CountAtOneLayer + (look.CountPerLayer * (layers - 1));
        return (int)Math.Clamp(Math.Floor(count), 1, Math.Min(look.CountMax, MaxCount));
    }

    /// <summary>
    /// 撒的那一块相对脚底在哪、多大：比他那张图左右各宽出一截、头顶往上高出一截、脚底往下低一截，跟着他那张图多大走，
    /// 大体型的就撒得宽（desc：撒的范围跟着它占的那几格走）。
    /// </summary>
    /// <param name="pictureLeft">他那张图的左边相对脚底几像素，向左为负。</param>
    /// <param name="pictureWidth">那张图多宽。</param>
    /// <param name="headHeight">头顶离脚底多高。</param>
    /// <param name="settings">共用的那几格。</param>
    public static StatusLookRect RectOf(int pictureLeft, int pictureWidth, int headHeight, StatusLookSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentOutOfRangeException.ThrowIfLessThan(pictureWidth, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(headHeight, 1);
        var left = pictureLeft - settings.SideMargin;
        var top = -headHeight - settings.TopMargin;
        var width = pictureWidth + (2 * settings.SideMargin);
        var height = headHeight + settings.TopMargin + settings.BottomMargin;
        return new StatusLookRect(left, top, width, height, settings.SideMargin, settings.TopMargin, pictureWidth, headHeight);
    }
}

/// <summary>撒的那一块：左上角相对脚底、宽高，与他那个人在这一块里的位置（身子左边、头顶）。都是游戏像素。</summary>
/// <param name="Left">左边相对脚底。</param>
/// <param name="Top">上边相对脚底，向上为负。</param>
/// <param name="Width">多宽。</param>
/// <param name="Height">多高。</param>
/// <param name="BodyLeft">他那张图的左边在这一块里第几列。</param>
/// <param name="HeadTop">他头顶在这一块里第几行。</param>
/// <param name="BodyWidth">他那张图多宽。</param>
/// <param name="BodyHeight">头顶到脚底多高。</param>
public readonly record struct StatusLookRect(
    int Left, int Top, int Width, int Height, int BodyLeft, int HeadTop, int BodyWidth, int BodyHeight)
{
    /// <summary>脚底在这一块里第几行。</summary>
    public int Feet => HeadTop + BodyHeight;
}
