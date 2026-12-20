// 「屏障」的护罩：挂着屏障的人左右两侧各一道弧，像一对括号把他护在中间；一道亮光沿着弧上下走，左右两道错开半个来回。
// 做法参考工作区根 art-source 下 other-material 里 pixelfx 的 holy/divine-shield（MIT）：外沿一道亮边、往里一道暗边，
// 光从左上来，外沿朝光的那一截最亮，亮光走过的地方一下子亮起来。那一份的半透明薄膜、经纬线、光晕与地上那一圈都不要：
// 颜色只取色板里灵能那一条，每个像素要么画、要么不画，没有半透明。
// 画在 BarrierShield 画的一块方框上（src/World/Combat/BarrierShield.cs），原点是站位的脚底。颜色、弧离中心多远、
// 中心离脚底多高、弧多长、亮光多快多长都在材质里（assets/self-drawn/battle_fx/barrier.tres），改了当场就变，这里不给默认值。
// 颜色要取色板里的，开打时核（rules/Combat/BarrierLookCheck.cs）。
shader_type canvas_item;
render_mode unshaded;

/** 外沿朝光的那一截与亮光走过的地方：最亮的那一档。 */
uniform vec3 rim_hot : source_color;
/** 外沿亮的那一段。 */
uniform vec3 rim_lit : source_color;
/** 外沿背光的那一段。 */
uniform vec3 rim_shade : source_color;
/** 里边那一道朝光的一段。 */
uniform vec3 inner_lit : source_color;
/** 里边那一道背光的一段。 */
uniform vec3 inner_shade : source_color;
/** 外沿离护罩中心多远，以像素计：越大离人越远。 */
uniform float radius : hint_range(8.0, 40.0, 1.0);
/** 护罩中心离脚底多高，以像素计：一般是人的一半高。 */
uniform float center_height : hint_range(0.0, 64.0, 1.0);
/** 每一道弧从水平往上、往下各伸多少度：越大弧越长，90 是整个半圆。 */
uniform float arc_degrees : hint_range(10.0, 90.0, 1.0);
/** 里边那一道比外沿两头各短多少度：两头尖下去的那一截。 */
uniform float inner_trim_degrees : hint_range(0.0, 30.0, 1.0);
/** 亮光沿着弧上下走一个来回要几秒，0 是不走、也不画亮光。 */
uniform float glint_seconds : hint_range(0.0, 8.0, 0.1);
/** 亮光沿着弧多长，以像素计。 */
uniform float glint_length : hint_range(0.0, 12.0, 0.5);

// 光从左上来：照这个方向朝光的那一截最亮，与 pixelfx 那一份同一个光向。
const float LIGHT_TURN = 2.36;

varying vec2 local;

void vertex() {
	local = VERTEX;
}

void fragment() {
	// 照像素中心算，一个像素一个结果，没有半透明的边。
	vec2 p = floor(local) + 0.5 - vec2(0.0, -center_height);
	float d = length(p);
	float span = radians(arc_degrees);
	// 离水平多少度：画面的 y 朝下，所以往上是负的。
	float v = asin(clamp(p.y / max(d, 0.001), -1.0, 1.0));
	bool outer = abs(d - radius) < 0.5;
	bool inner = abs(d - (radius - 1.0)) < 0.5 && abs(v) < span - radians(inner_trim_degrees);
	if (abs(v) > span || !(outer || inner)) {
		discard;
	}

	float lit = cos(atan(p.y, p.x) + LIGHT_TURN);
	bool glint = false;
	if (glint_seconds > 0.0) {
		// 左边那一道往上走时右边那一道往下走；走到两头之前就折回来，不压在弧的尖上。
		float phase = fract(TIME / glint_seconds + (p.x < 0.0 ? 0.0 : 0.5));
		float at = span * 0.8 * sin(phase * TAU);
		glint = abs(v - at) * radius < glint_length * 0.5;
	}

	vec3 col;
	if (outer) {
		col = glint || lit > 0.75 ? rim_hot : lit > -0.2 ? rim_lit : rim_shade;
	} else {
		col = glint ? rim_lit : lit > 0.2 ? inner_lit : inner_shade;
	}
	COLOR = vec4(col, 1.0);
}
