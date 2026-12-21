using Godot;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Foundation.Terrain;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.World.Combat;

/// <summary>
/// 挂着「屏障」的人身上那一层护罩：一个半透明的穹顶，由着色器画（<c>src/World/Combat/barrier_shield.gdshader</c>）。
/// 这里画一块盖得住穹顶的方框交给着色器，再照局面设着色器里那三格：还剩几成、挨了一下那一闪、碎到几成。
/// </summary>
/// <remarks>
/// 挂在站位下面（<see cref="BattleSpot.AttachBarrier"/>），原点就是他的脚底：人走它跟着走，冲一下时只有图往前冲、护罩不动，
/// 站着的起伏也不跟。颜色、大小与快慢都在作者调的那一份材质里（<see cref="BattleStage.BarrierLook"/>）；每个人照它复制一份，
/// 那三格各设各的，所以检查器里改了要重进这一场才跟上。挨了一下那一闪退多久、碎掉要多久照 <see cref="BattleFeel"/>，按倍速缩短
/// （<see cref="Advance"/> 收到的是照倍速算过的时间）。
/// </remarks>
public sealed partial class BarrierShield : Node2D
{
    private readonly ShaderMaterial _look;
    private readonly Rect2 _area;

    // 这一次挂上时能挡几点、现在还剩几点：还剩几成照这两个算。
    private int _full;
    private int _left;

    // 挨了一下那一闪、碎掉各过了多久（一倍速的秒数）；没在闪、没在碎是 -1。
    private double _flashing = -1;
    private double _breaking = -1;

    private BarrierShield(ShaderMaterial look, Vector2 rectSize, float centerHeight)
    {
        Name = "BarrierShield";
        _look = (ShaderMaterial)look.Duplicate();
        Material = _look;
        Visible = false;
        _area = new Rect2(-rectSize.X / 2, -centerHeight - (rectSize.Y / 2), rectSize.X, rectSize.Y);
    }

    /// <summary>那一份材质哪几处不对，一处一行（<see cref="BarrierLookCheck"/>）；全对是空的。不在场景树上也核得了。</summary>
    /// <param name="look">检查器里放的那一份。</param>
    /// <param name="palette">色板里的每一个颜色。</param>
    public static IReadOnlyList<string> Problems(ShaderMaterial? look, IReadOnlyCollection<PixelColor> palette) =>
        BarrierLookCheck.Problems(nameof(BattleStage.BarrierLook), Read(look), palette);

    /// <summary>接上那一份材质：哪里不对当场抛，一次列全；全对就交回一个照它造护罩的。</summary>
    /// <param name="owner">报错里写的「谁的」，例如 BattleStage（节点 Battle）。</param>
    /// <param name="look">检查器里放的那一份。</param>
    /// <param name="palette">色板里的每一个颜色。</param>
    public static Func<BarrierShield> Require(string owner, ShaderMaterial? look, IReadOnlyCollection<PixelColor> palette)
    {
        var problems = Problems(look, palette);
        if (problems.Count > 0)
        {
            throw new InvalidOperationException($"{owner} 护罩那一份材质有 {problems.Count} 处不对：\n{string.Join("\n", problems)}");
        }

        var wired = Read(look);
        var (width, height) = wired.Pairs[BarrierLookCheck.RectSizeUniform]!.Value;
        var rectSize = new Vector2((float)width, (float)height);
        var centerHeight = (float)wired.Numbers[BarrierLookCheck.CenterHeightUniform]!.Value;
        return () => new BarrierShield(look!, rectSize, centerHeight);
    }

    /// <summary>
    /// 照规则层的局面摆：还能挡 <paramref name="left"/> 点就摆上、写还剩几成，比上一回多了是新挂上的、照这一次算满；
    /// 是 0 就收，正在碎的让它碎完。
    /// </summary>
    public void Hold(int left)
    {
        if (left <= 0)
        {
            if (_breaking < 0)
            {
                Drop();
            }

            return;
        }

        if (!Visible || _breaking >= 0 || left > _left)
        {
            _breaking = -1;
            _look.SetShaderParameter(BarrierLookCheck.BreakProgressUniform, 0.0);
            _full = left;
        }

        _left = left;
        _full = Math.Max(_full, left);
        _look.SetShaderParameter(BarrierLookCheck.HpRatioUniform, (double)_left / _full);
        Visible = true;
    }

    /// <summary>挨了一下、屏障挡下了一截：还剩的闪一下、扩一圈波纹；挡完了碎掉，碎完收起来。</summary>
    /// <param name="left">这一下之后还能挡几点。</param>
    public void Struck(int left)
    {
        if (left <= 0)
        {
            _left = 0;
            _flashing = -1;
            _look.SetShaderParameter(BarrierLookCheck.HitFlashUniform, 0.0);
            _breaking = 0;
            return;
        }

        Hold(left);
        _flashing = 0;
        _look.SetShaderParameter(BarrierLookCheck.HitFlashUniform, 1.0);
    }

    /// <summary>当场收起来，正在闪、正在碎的都停：人倒下了用。</summary>
    public void Drop()
    {
        Visible = false;
        (_full, _left, _flashing, _breaking) = (0, 0, -1, -1);
        _look.SetShaderParameter(BarrierLookCheck.HitFlashUniform, 0.0);
        _look.SetShaderParameter(BarrierLookCheck.BreakProgressUniform, 0.0);
    }

    /// <summary>往前走这么久：那一闪退一点，碎得多一点，碎完收起来。</summary>
    /// <param name="seconds">照倍速算过的时间，一倍速的秒数。</param>
    public void Advance(double seconds)
    {
        if (_flashing >= 0)
        {
            _flashing += seconds;
            var flash = 1 - (_flashing / BattleFeel.BarrierHitSeconds);
            if (flash <= 0)
            {
                _flashing = -1;
                flash = 0;
            }

            _look.SetShaderParameter(BarrierLookCheck.HitFlashUniform, flash);
        }

        if (_breaking >= 0)
        {
            _breaking += seconds;
            var progress = _breaking / BattleFeel.BarrierBreakSeconds;
            if (progress >= 1)
            {
                Drop();
            }
            else
            {
                _look.SetShaderParameter(BarrierLookCheck.BreakProgressUniform, progress);
            }
        }
    }

    public override void _Draw() => DrawRect(_area, Colors.White);

    /// <summary>一份材质读成规则层的样子。没填的参数读回来是空的；颜色里编辑器看过一眼的会是透明的黑色，也当没填。</summary>
    private static WiredBarrierLook Read(ShaderMaterial? material)
    {
        var colours = new Dictionary<string, PixelColor?>();
        var numbers = new Dictionary<string, double?>();
        var pairs = new Dictionary<string, (double X, double Y)?>();
        if (material is null)
        {
            return new WiredBarrierLook(LookState.Missing, colours, numbers, pairs);
        }

        if (material.Shader is not { } shader)
        {
            return new WiredBarrierLook(LookState.NotShader, colours, numbers, pairs);
        }

        foreach (var uniform in shader.GetShaderUniformList())
        {
            var entry = uniform.AsGodotDictionary();
            var name = entry["name"].AsString();
            Variant value = material.GetShaderParameter(name);
            switch ((Variant.Type)entry["type"].AsInt32())
            {
                case Variant.Type.Color:
                    colours[name] = value.VariantType == Variant.Type.Color && value.AsColor() is { A: > 0 } colour
                        ? new PixelColor((byte)colour.R8, (byte)colour.G8, (byte)colour.B8)
                        : null;
                    break;
                case Variant.Type.Float:
                    numbers[name] = value.VariantType is Variant.Type.Float or Variant.Type.Int ? value.AsDouble() : null;
                    break;
                case Variant.Type.Vector2:
                    pairs[name] = value.VariantType == Variant.Type.Vector2 ? (value.AsVector2().X, value.AsVector2().Y) : null;
                    break;
            }
        }

        return new WiredBarrierLook(LookState.Ready, colours, numbers, pairs);
    }
}
