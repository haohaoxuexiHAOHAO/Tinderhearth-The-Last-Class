using Godot;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;

namespace Tinderhearth.World.Combat;

/// <summary>
/// 一个人身边那一块冒小点的地方：着色器照游戏的像素格画点，颜色只取色板里的（设计仓 production/像素绘制原则.md 的「战斗表现」）。
/// 身后、身前各一块，各一份材质；一份材质同时画四份：正在冒的、刚换下去的、回 HP 那一阵、回 MP 那一阵。
/// </summary>
/// <remarks>
/// 参数照工作区根 effect-template.txt 那几样：每人一个种子、那一块多大、跟着战斗走的时间。时间由调用方给，
/// 暂停时不走、倍速时走得快；一颗在哪、什么颜色都由时间与种子算出来，不存状态，所以停住时画面也停住。
/// 两块不挂在那个人下面，挂在站位那一层里、跟着脚底走，排前后照特效那一套（<see cref="BattleEffectLayout.SortBias"/>）：
/// 身后那一块碰到人就被他挡住，只看得见轮廓边上那一圈。
/// </remarks>
internal sealed class StatusParticles
{
    /// <summary>正在冒的那一种。</summary>
    public const int Current = 0;

    /// <summary>刚换下去的那一种：不再新冒，冒出来的飘完。</summary>
    public const int Previous = 1;

    /// <summary>回 HP 那一阵。</summary>
    public const int HpBurst = 2;

    /// <summary>回 MP 那一阵。</summary>
    public const int MpBurst = 3;

    private const int Slots = 4;

    // 还在冒的那一份，停止新冒的时刻写一个到不了的数。
    private const double Never = 1e9;

    private static Shader? _shader;

    private readonly Layer _behind;
    private readonly Layer _front;
    private readonly IReadOnlyDictionary<string, PixelColor> _palette;

    /// <param name="parent">站位那一层：两块挂在它下面。</param>
    /// <param name="name">节点名的开头，例如站位的名字。</param>
    /// <param name="rect">撒的那一块相对脚底在哪、多大。</param>
    /// <param name="seed">这个人的种子：同一种状态在两个人身上冒得不一样。</param>
    /// <param name="palette">色板：项名与颜色。</param>
    public StatusParticles(Node parent, string name, StatusLookRect rect, float seed, IReadOnlyDictionary<string, PixelColor> palette)
    {
        ArgumentNullException.ThrowIfNull(parent);
        _palette = palette ?? throw new ArgumentNullException(nameof(palette));
        _shader ??= new Shader { Code = Code };
        _behind = new Layer(parent, $"{name}LooksBehind", EffectLayer.Behind, rect, seed, _shader);
        _front = new Layer(parent, $"{name}LooksFront", EffectLayer.Front, rect, seed, _shader);
    }

    /// <summary>这一份画什么：<paramref name="look"/> 为空就清掉这一份。从 <paramref name="from"/> 起新冒，到 <paramref name="until"/> 停止新冒。</summary>
    /// <param name="slot">哪一份：<see cref="Current"/>、<see cref="Previous"/>、<see cref="HpBurst"/> 或 <see cref="MpBurst"/>。</param>
    /// <param name="look">那一种的样子，载入时核过。</param>
    /// <param name="count">同时冒几颗。</param>
    /// <param name="from">战斗时钟的第几秒起新冒。</param>
    /// <param name="until">第几秒停止新冒；还在冒的不给。</param>
    public void Set(int slot, StatusLook? look, int count, double from, double until = Never)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(slot);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(slot, Slots);
        foreach (var layer in new[] { _behind, _front })
        {
            if (look is not null && look.Layer == layer.Which)
            {
                layer.Set(slot, look, count, from, until, _palette);
            }
            else
            {
                layer.Clear(slot);
            }
        }
    }

    /// <summary>这一份停止新冒：冒出来的照常飘完。</summary>
    public void Stop(int slot, double at)
    {
        _behind.Stop(slot, at);
        _front.Stop(slot, at);
    }

    /// <summary>四份全清：他倒下了。</summary>
    public void ClearAll()
    {
        for (var slot = 0; slot < Slots; slot++)
        {
            _behind.Clear(slot);
            _front.Clear(slot);
        }
    }

    /// <summary>跟上他此刻的脚底与藏没藏，写进战斗时钟的这一秒。</summary>
    public void Follow(Vector2 feet, bool visible, double time)
    {
        _behind.Follow(feet, visible, time);
        _front.Follow(feet, visible, time);
    }

    /// <summary>两块都从场景树上拿掉。</summary>
    public void Free()
    {
        _behind.Free();
        _front.Free();
    }

    /// <summary>一块：一个跟着脚底排前后的节点，下面一个铺满那一块的矩形，矩形上挂着色器。</summary>
    private sealed class Layer
    {
        private readonly Node2D _holder;
        private readonly ShaderMaterial _material;
        private readonly int _bias;
        private readonly int[] _motion = new int[Slots];
        private readonly int[] _area = new int[Slots];
        private readonly int[] _shape = new int[Slots];
        private readonly int[] _count = new int[Slots];
        private readonly float[] _speed = new float[Slots];
        private readonly float[] _life = new float[Slots];
        private readonly int[] _size = new int[Slots];
        private readonly int[] _colors = new int[Slots];
        private readonly Color[] _color0 = new Color[Slots];
        private readonly Color[] _color1 = new Color[Slots];
        private readonly Color[] _color2 = new Color[Slots];
        private readonly Color[] _color3 = new Color[Slots];
        private readonly float[] _from = new float[Slots];
        private readonly float[] _until = new float[Slots];
        private bool _dirty = true;

        public Layer(Node parent, string name, EffectLayer which, StatusLookRect rect, float seed, Shader shader)
        {
            Which = which;
            _bias = BattleEffectLayout.SortBias(which);

            // 编辑器里重新编译之后旧的那一块还挂着：同名的先拿掉，免得叠两份。
            if (parent.GetNodeOrNull(name) is { } stale)
            {
                parent.RemoveChild(stale);
                stale.QueueFree();
            }

            _material = new ShaderMaterial { Shader = shader };
            _material.SetShaderParameter("rect_size", new Vector2(rect.Width, rect.Height));
            _material.SetShaderParameter("body_left_top", new Vector2(rect.BodyLeft, rect.HeadTop));
            _material.SetShaderParameter("body_size", new Vector2(rect.BodyWidth, rect.BodyHeight));
            _material.SetShaderParameter("seed", seed);
            _holder = new Node2D { Name = name };
            _holder.AddChild(new ColorRect
            {
                Name = "Area",
                Position = new Vector2(rect.Left, rect.Top - _bias),
                Size = new Vector2(rect.Width, rect.Height),
                Material = _material,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            });
            parent.AddChild(_holder);
        }

        public EffectLayer Which { get; }

        /// <summary>头顶那一块的记号的中心在哪一行：头顶往下几像素，由共用那几格给。</summary>
        public void SetHeadRow(float row) => _material.SetShaderParameter("head_y", row);

        public void Set(int slot, StatusLook look, int count, double from, double until, IReadOnlyDictionary<string, PixelColor> palette)
        {
            _motion[slot] = (int)look.Motion;
            _area[slot] = (int)look.Area;
            _shape[slot] = (int)look.Shape;
            _count[slot] = count;
            _speed[slot] = (float)look.Speed;
            _life[slot] = (float)look.LifetimeSeconds;
            _size[slot] = look.Size;
            _colors[slot] = look.Colors.Length;
            Color ColorAt(int index) => PixelTheme.ToColor(palette[look.Colors[Math.Min(index, look.Colors.Length - 1)]]);
            _color0[slot] = ColorAt(0);
            _color1[slot] = ColorAt(1);
            _color2[slot] = ColorAt(2);
            _color3[slot] = ColorAt(3);
            _from[slot] = (float)from;
            _until[slot] = (float)until;
            _dirty = true;
        }

        public void Stop(int slot, double at)
        {
            if (_count[slot] > 0 && _until[slot] > at)
            {
                _until[slot] = (float)at;
                _dirty = true;
            }
        }

        public void Clear(int slot)
        {
            if (_count[slot] != 0)
            {
                _count[slot] = 0;
                _dirty = true;
            }
        }

        public void Follow(Vector2 feet, bool visible, double time)
        {
            _holder.Position = feet + new Vector2(0, _bias);
            _holder.Visible = visible && _count.Any(count => count > 0);
            _material.SetShaderParameter("time", (float)time);
            if (!_dirty)
            {
                return;
            }

            _dirty = false;
            _material.SetShaderParameter("motion", _motion);
            _material.SetShaderParameter("area", _area);
            _material.SetShaderParameter("shape", _shape);
            _material.SetShaderParameter("count", _count);
            _material.SetShaderParameter("speed", _speed);
            _material.SetShaderParameter("life", _life);
            _material.SetShaderParameter("dot_size", _size);
            _material.SetShaderParameter("ncol", _colors);
            _material.SetShaderParameter("col0", _color0);
            _material.SetShaderParameter("col1", _color1);
            _material.SetShaderParameter("col2", _color2);
            _material.SetShaderParameter("col3", _color3);
            _material.SetShaderParameter("emit_from", _from);
            _material.SetShaderParameter("emit_until", _until);
        }

        public void Free()
        {
            if (GodotObject.IsInstanceValid(_holder))
            {
                _holder.QueueFree();
            }
        }
    }

    /// <summary>头顶那一块记号的中心行：头顶往下几像素。</summary>
    public void SetHeadRow(float row)
    {
        _behind.SetHeadRow(row);
        _front.SetHeadRow(row);
    }

    // 枚举的序号与规则层那几个枚举一致：StatusMotion、StatusArea、StatusShape。着色器里照序号判。
    private const string Code = """
        shader_type canvas_item;
        render_mode unshaded;

        const int SLOTS = 4;
        const int MAX_COUNT = 32;

        uniform vec2 rect_size;
        uniform vec2 body_left_top;
        uniform vec2 body_size;
        uniform float head_y;
        uniform float seed;
        uniform float time;

        uniform int motion[SLOTS];
        uniform int area[SLOTS];
        uniform int shape[SLOTS];
        uniform int count[SLOTS];
        uniform float speed[SLOTS];
        uniform float life[SLOTS];
        uniform int dot_size[SLOTS];
        uniform int ncol[SLOTS];
        uniform vec4 col0[SLOTS] : source_color;
        uniform vec4 col1[SLOTS] : source_color;
        uniform vec4 col2[SLOTS] : source_color;
        uniform vec4 col3[SLOTS] : source_color;
        uniform float emit_from[SLOTS];
        uniform float emit_until[SLOTS];

        float rand(float n) {
            return fract(sin(n) * 43758.5453);
        }

        bool bit(int row, int x) {
            return x >= 0 && ((row >> x) & 1) == 1;
        }

        // 记号照行存，一行一个整数，第 x 位是第 x 列；d 是这一格相对记号中心的偏移。
        bool glyph(int s, ivec2 d, float t) {
            if (s == 2) {
                return (d.x == 0 && abs(d.y) <= 1) || (d.y == 0 && abs(d.x) <= 1);
            }
            if (s == 3) {
                int r[7] = int[](28, 34, 73, 93, 73, 34, 28);
                ivec2 c = d + ivec2(3, 3);
                return c.x >= 0 && c.x < 7 && c.y >= 0 && c.y < 7 && bit(r[c.y], c.x);
            }
            if (s == 4) {
                int r[9] = int[](56, 198, 130, 273, 313, 273, 130, 198, 56);
                ivec2 c = d + ivec2(4, 4);
                return c.x >= 0 && c.x < 9 && c.y >= 0 && c.y < 9 && bit(r[c.y], c.x);
            }
            if (s == 5) {
                int r[5] = int[](17, 10, 4, 10, 17);
                ivec2 c = d + ivec2(2, 2);
                return c.x >= 0 && c.x < 5 && c.y >= 0 && c.y < 5 && bit(r[c.y], c.x);
            }
            if (s == 6) {
                int r[4] = int[](10, 31, 14, 4);
                ivec2 c = d + ivec2(2, 2);
                return c.x >= 0 && c.x < 5 && c.y >= 0 && c.y < 4 && bit(r[c.y], c.x);
            }
            if (s == 7) {
                float rr = length(vec2(d));
                if (rr < 0.5 || rr > 2.6) {
                    return false;
                }
                float a = atan(float(d.y), float(d.x)) / 6.2831853;
                return fract(a + rr * 0.18 - t) < 0.4;
            }
            if (s == 8) {
                int r[4] = int[](3, 5, 3, 1);
                ivec2 c = d + ivec2(1, 2);
                return c.x >= 0 && c.x < 3 && c.y >= 0 && c.y < 4 && bit(r[c.y], c.x);
            }
            if (s == 10) {
                int r[5] = int[](4, 2, 2, 1, 2);
                ivec2 c = d + ivec2(1, 2);
                return c.x >= 0 && c.x < 3 && c.y >= 0 && c.y < 5 && bit(r[c.y], c.x);
            }
            return false;
        }

        vec4 color_of(int s, float f, int i) {
            int n = max(ncol[s], 1);
            int k = f < 0.0 ? i % n : min(int(f * float(n)), n - 1);
            if (k == 0) {
                return col0[s];
            }
            if (k == 1) {
                return col1[s];
            }
            return k == 2 ? col2[s] : col3[s];
        }

        void fragment() {
            ivec2 p = ivec2(floor(UV * rect_size));
            float bx = body_left_top.x;
            float hy = body_left_top.y;
            float bw = body_size.x;
            float bh = body_size.y;
            float feet = hy + bh;
            float cx = bx + bw * 0.5;
            float cy = hy + bh * 0.5;
            vec4 result = vec4(0.0);
            for (int s = 0; s < SLOTS; s++) {
                if (result.a > 0.0) {
                    break;
                }
                int n = count[s];
                if (n <= 0) {
                    continue;
                }
                int m = motion[s];
                bool aged = m == 1 || m == 2 || m == 4 || m == 7;
                bool on_now = time >= emit_from[s] && time < emit_until[s];
                if (!aged && !on_now) {
                    continue;
                }
                for (int i = 0; i < MAX_COUNT; i++) {
                    if (i >= n) {
                        break;
                    }
                    float fi = float(i);
                    float L = max(life[s], 0.01);
                    float offset = rand(fi * 7.31 + seed * 1.7 + float(s) * 3.1) * L;
                    float k = floor((time - offset) / L);
                    float born = k * L + offset;
                    float age = time - born;
                    float f = age / L;
                    if (aged && (born < emit_from[s] || born >= emit_until[s])) {
                        continue;
                    }
                    float h = fi * 12.9898 + k * 78.233 + seed * 37.719 + float(s) * 5.3;
                    float r1 = rand(h);
                    float r2 = rand(h + 1.3);
                    float r3 = rand(h + 2.7);
                    vec2 c;
                    int a = area[s];
                    if (m == 1) {
                        if (a == 2) {
                            c = vec2(cx - 3.0 + r1 * 6.0, head_y - speed[s] * age);
                        } else {
                            c = vec2(bx - 1.0 + r1 * (bw + 2.0), feet - r2 * bh * 0.7 - speed[s] * age);
                            c.x += floor(sin(age * 4.0 + r3 * 6.2831853) + 0.5);
                        }
                    } else if (m == 2) {
                        if (a == 2) {
                            c = vec2(bx - 2.0 + r1 * (bw + 4.0), r2 * 4.0 + speed[s] * age);
                        } else {
                            c = vec2(bx - 1.0 + r1 * (bw + 2.0), hy + r2 * bh * 0.6 + speed[s] * age);
                        }
                    } else if (m == 3) {
                        float ang = 6.2831853 * (fi / float(n) + time * speed[s]);
                        if (a == 2) {
                            c = vec2(cx + cos(ang) * 5.0, head_y + sin(ang) * 1.5);
                        } else {
                            c = vec2(cx + cos(ang) * (bw * 0.5 + 2.0), cy + sin(ang) * 3.0);
                        }
                        f = -1.0;
                    } else if (m == 4) {
                        if (f > 0.4) {
                            continue;
                        }
                        c = vec2(bx - 2.0 + r1 * (bw + 4.0), hy + r2 * bh);
                        if (shape[s] == 10) {
                            c = vec2(bx + 2.0 + r1 * max(bw - 4.0, 1.0), hy + 4.0 + r2 * max(bh - 8.0, 1.0));
                        }
                    } else if (m == 5) {
                        c = vec2(cx, head_y);
                        f = -1.0;
                    } else if (m == 6) {
                        float vx = bx + (fi + 0.5) * bw / float(n);
                        float tall = 3.0 + floor(rand(fi + seed) * 3.0);
                        float dy = float(p.y) - (feet + 1.0);
                        if (dy > 0.0 || dy < -tall) {
                            continue;
                        }
                        float sway = floor(sin((dy + fi) * 0.9 + time * speed[s]) + 0.5);
                        if (abs(float(p.x) - (vx + sway)) < 0.5) {
                            result = color_of(s, -1.0, int(-dy));
                            break;
                        }
                        continue;
                    } else {
                        float span = bw + 6.0;
                        c = vec2(bx - 3.0 + fract(r1 + speed[s] * age / span) * span, hy + 5.0 + r2 * 3.0);
                    }
                    ivec2 d = p - ivec2(floor(c));
                    bool hit = shape[s] == 1
                        ? (d.x >= 0 && d.y >= 0 && d.x < dot_size[s] && d.y < dot_size[s])
                        : glyph(shape[s], d, time * speed[s]);
                    if (hit) {
                        result = color_of(s, f, i);
                        break;
                    }
                }
            }
            COLOR = result;
        }
        """;
}
