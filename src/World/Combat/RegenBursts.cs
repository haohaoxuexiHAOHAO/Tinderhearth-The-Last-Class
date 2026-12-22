using Godot;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.World.Combat;

/// <summary>
/// 自然恢复时身上撒的那一小撮粒子：作者在场景里搭的两份（回 HP、回 MP）当底版，回一次照着复制一份，撒在那个人身上，撒完就删。
/// </summary>
/// <remarks>
/// 分工照设计仓 production/场景绘制约定.md 的「被砍、被挖的东西怎么动：形状变了才画帧」：粒子节点作者搭，颜色、多少、飘多快在检查器里调；
/// 这里只管什么时候撒、撒在谁身上（<see cref="BattleStage"/> 在日志播到一次自然恢复时调 <see cref="Play"/>）。回 HP 撒 HP 那一份、
/// 回 MP 撒 MP 那一份，两样都回就两份都撒。
///
/// 撒的那一份挂在那个人的站位下面，原点落在他身子正中（头顶高度的一半）；粒子一出来就在世界里自己飘，人走了也不跟着。
/// 底版自己不撒：载入时把它的 Emitting 关掉，复制出来的那一份只撒一次。颜色在不在色板里载入时核（<see cref="ParticleColorCheck"/>），
/// 两份一起核、不对的一次列全。复制的那一份挂在跟着世界停的节点下面，日志那一页开着时它也停着。
/// 节点类型在编辑器里叫 CPUParticles2D，C# 里是 <see cref="CpuParticles2D"/>。
/// </remarks>
internal sealed class RegenBursts
{
    private readonly CpuParticles2D _hp;
    private readonly CpuParticles2D _mp;

    private RegenBursts(CpuParticles2D hp, CpuParticles2D mp)
    {
        _hp = hp;
        _mp = mp;
    }

    /// <summary>那两份底版哪几处不对，一处一行：缺了哪一份，颜色哪里不守规矩。全对是空的。不在场景树上也核得了。</summary>
    /// <param name="hp">回 HP 时撒的那一份。</param>
    /// <param name="mp">回 MP 时撒的那一份。</param>
    /// <param name="palette">色板里的每一个颜色。</param>
    public static IReadOnlyList<string> Problems(CpuParticles2D? hp, CpuParticles2D? mp, IReadOnlyCollection<PixelColor> palette)
    {
        List<string> problems = [];
        if (hp is null)
        {
            problems.Add($"{nameof(BattleStage.HpRegenParticles)} 没接上 —— 它要的是回 HP 时撒的那一份粒子（一个 CPUParticles2D）");
        }

        if (mp is null)
        {
            problems.Add($"{nameof(BattleStage.MpRegenParticles)} 没接上 —— 它要的是回 MP 时撒的那一份粒子（一个 CPUParticles2D）");
        }

        foreach (var particles in new[] { hp, mp }.OfType<CpuParticles2D>())
        {
            problems.AddRange(ParticleColorCheck.Problems($"粒子 {particles.Name}", ColorsOf(particles), palette));
        }

        return problems;
    }

    /// <summary>接上那两份底版：缺了哪一份、颜色哪里不对都当场抛，一次列全（<see cref="Problems"/>）。</summary>
    /// <param name="owner">报错里写的「谁的」，例如 BattleStage（节点 Battle）。</param>
    /// <param name="hp">回 HP 时撒的那一份。</param>
    /// <param name="mp">回 MP 时撒的那一份。</param>
    /// <param name="palette">色板里的每一个颜色。</param>
    public static RegenBursts Require(string owner, CpuParticles2D? hp, CpuParticles2D? mp, IReadOnlyCollection<PixelColor> palette)
    {
        var problems = Problems(hp, mp, palette);
        if (problems.Count > 0)
        {
            throw new InvalidOperationException(
                $"{owner} 自然恢复时撒的粒子有 {problems.Count} 处不对：\n{string.Join("\n", problems)}");
        }

        hp!.Emitting = false;
        mp!.Emitting = false;
        return new RegenBursts(hp, mp);
    }

    /// <summary>他自然恢复了这一次：回了 HP 撒 HP 那一份，回了 MP 撒 MP 那一份。</summary>
    public void Play(BattleSpot spot, BattleEvent.Regenerated regen)
    {
        if (regen.Hp > 0)
        {
            Burst(_hp, spot);
        }

        if (regen.Mp > 0)
        {
            Burst(_mp, spot);
        }
    }

    /// <summary>照底版复制一份，原点落在他身子正中，只撒一次，撒完删掉；撒得多快跟着他那一格的倍速（<see cref="BattleSpot.PlaybackSpeed"/>）。</summary>
    private static void Burst(CpuParticles2D template, BattleSpot spot)
    {
        var burst = (CpuParticles2D)template.Duplicate();
        burst.OneShot = true;
        burst.Emitting = false;
        burst.SpeedScale = template.SpeedScale * BattleSpeeds.Factor(spot.PlaybackSpeed);
        burst.Position = new Vector2(0, -spot.HeadHeightWorldPx / 2f);
        burst.Finished += burst.QueueFree;
        spot.AddChild(burst);
        burst.Emitting = true;
    }

    /// <summary>粒子节点上管颜色的那几格。</summary>
    private static ParticleColors ColorsOf(CpuParticles2D particles) => new(
        Color: ToPixel(particles.Color),
        Ramp: particles.ColorRamp is { } ramp ? [.. ramp.Colors.Select(ToPixel)] : null,
        RampStepped: particles.ColorRamp?.InterpolationMode == Gradient.InterpolationModeEnum.Constant,
        InitialRamp: particles.ColorInitialRamp is not null,
        HueVaried: particles.HueVariationMin != 0 || particles.HueVariationMax != 0,
        Modulate: ToPixel(particles.Modulate),
        SelfModulate: ToPixel(particles.SelfModulate),
        HasMaterial: particles.Material is not null,
        Textured: particles.Texture is not null);

    /// <summary>只取颜色，不取透明度：透明度不核。</summary>
    private static PixelColor ToPixel(Color color) => new((byte)color.R8, (byte)color.G8, (byte)color.B8);
}
