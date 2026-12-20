using Godot;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Foundation.Terrain;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.World.Combat;

/// <summary>
/// 挂着「屏障」的人身上那一层护罩：左右两侧各一道弧，由着色器画（<c>src/World/Combat/barrier_shield.gdshader</c>）。
/// 这里只画一块盖得住两道弧的方框交给着色器，摆不摆照规则层的局面（<see cref="BattleStage"/>）。
/// </summary>
/// <remarks>
/// 挂在站位下面（<see cref="BattleSpot.AttachBarrier"/>），原点就是他的脚底：人走它跟着走，冲一下时只有图往前冲、护罩不动，
/// 站着的起伏也不跟。颜色、弧离人多远、离脚底多高、弧多长与亮光多快都在作者调的那一份材质里（<see cref="BattleStage.BarrierLook"/>），
/// 所有人共用这一份，亮光一起走。方框照材质里的半径与中心高度定，改了那两格要重进这一场才跟上。
/// </remarks>
public sealed partial class BarrierShield : Node2D
{
    // 方框比外沿再往外留两个像素：外沿压在半径上，像素中心落在半径外半个像素以内的也要画得到。
    private const float Margin = 2;

    private readonly Rect2 _area;

    private BarrierShield(ShaderMaterial look, float radius, float centerHeight)
    {
        Name = "BarrierShield";
        Material = look;
        Visible = false;
        var reach = radius + Margin;
        _area = new Rect2(-reach, -centerHeight - reach, reach * 2, reach * 2);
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
        var radius = (float)wired.Numbers[BarrierLookCheck.RadiusUniform]!.Value;
        var centerHeight = (float)wired.Numbers[BarrierLookCheck.CenterHeightUniform]!.Value;
        return () => new BarrierShield(look!, radius, centerHeight);
    }

    public override void _Draw() => DrawRect(_area, Colors.White);

    /// <summary>一份材质读成规则层的样子。没填的参数读回来是空的；颜色里编辑器看过一眼的会是透明的黑色，也当没填。</summary>
    private static WiredBarrierLook Read(ShaderMaterial? material)
    {
        if (material is null)
        {
            return new WiredBarrierLook(LookState.Missing, new Dictionary<string, PixelColor?>(), new Dictionary<string, double?>());
        }

        if (material.Shader is not { } shader)
        {
            return new WiredBarrierLook(LookState.NotShader, new Dictionary<string, PixelColor?>(), new Dictionary<string, double?>());
        }

        var colours = new Dictionary<string, PixelColor?>();
        var numbers = new Dictionary<string, double?>();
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
            }
        }

        return new WiredBarrierLook(LookState.Ready, colours, numbers);
    }
}
