// 浅水的水面：作者画的浅水整块是平涂的一种颜色，这里只认那一种底色，按世界像素坐标往上加一道道细的浪尖与零星闪光。
// 浪尖的做法与深水共用（water_crests.gdshaderinc），颜色与快慢各填各的；深水另用 outdoor_deep.gdshader，不闪光。
// 别的颜色原样不动。值都在材质里（assets/self-drawn/tiles/ 下的 .tres），这里不给默认值；颜色要是色板里的，代码载入时核。
shader_type canvas_item;

#include "res://src/World/Terrain/water_crests.gdshaderinc"

/** 底色：要与地面图块表上浅水那块整块一样，着色器只认这个颜色。 */
uniform vec3 base_color : source_color;
/** 浪尖淡的那一档。 */
uniform vec3 ripple_soft : source_color;
/** 浪尖亮的那一档，画在高的那几处。 */
uniform vec3 ripple_peak : source_color;
/** 闪光的颜色。 */
uniform vec3 sparkle_color : source_color;
/** 水面的高低变得多快，0 是不动。 */
uniform float wave_speed : hint_range(0.0, 3.0, 0.01);
/** 浪多密：越大，一道道浪越小越密。 */
uniform float ripple_density : hint_range(0.5, 2.0, 0.01);
/** 浪尖多不多，0 到 1，0 是没有浪尖。 */
uniform float ripple_amount : hint_range(0.0, 1.0, 0.01);
/** 多少格子会闪光，0 到 1，0 是不闪。 */
uniform float sparkle_chance : hint_range(0.0, 1.0, 0.001);

// 两个颜色算一样：8 位色差不到半档。
const float SAME = 0.5 / 255.0;

varying vec2 world_pos;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

void fragment() {
	vec4 base = texture(TEXTURE, UV);
	COLOR = base;
	if (base.a > 0.0 && all(lessThan(abs(base.rgb - base_color), vec3(SAME)))) {
		vec2 px = floor(world_pos);
		vec3 col = base_color;
		int crest = water_crest(px, TIME * wave_speed, ripple_density, ripple_amount);
		if (crest == 2) {
			col = ripple_peak;
		} else if (crest == 1) {
			col = ripple_soft;
		} else {
			float cell = hash21(floor(vec2(px.x * 0.5, px.y) / 6.0));
			float pulse = sin(TIME * (1.2 + cell * 1.6) + cell * 6.2831);
			vec2 local = mod(px, vec2(12.0, 6.0));
			bool spot = (local.x == 4.0 || local.x == 5.0) && local.y == 2.0;
			if (cell >= 1.0 - sparkle_chance && pulse >= 0.86 && spot) {
				col = sparkle_color;
			}
		}
		COLOR = vec4(col, 1.0);
	}
}
