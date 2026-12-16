// 水面：作者画的浅水、深水整块是平涂的一种颜色，这里只认那一种底色，按世界像素坐标往上加横向的水纹与零星闪光。
// 浅水、深水各用一份材质（assets/self-drawn/tiles/ 下的 .tres），底色与水纹颜色各填各的；深水不闪光，闪光的几率填 0。
// 别的颜色（深水那一套交界的过渡色）原样不动。值都在材质里，这里不给默认值；颜色要是色板里的，代码载入时核。
// 水纹与闪光的算法照作者那份地形方案（工作区根 terrain_system_design.html）里的水面着色器，按底色认水，不按亮度分区。
shader_type canvas_item;

/** 底色：要与地面图块表上这种水那块整块一样，着色器只认这个颜色。 */
uniform vec3 base_color : source_color;
/** 水纹淡的那一档。 */
uniform vec3 ripple_soft : source_color;
/** 水纹亮的那一档。 */
uniform vec3 ripple_peak : source_color;
/** 闪光的颜色。闪光的几率是 0 时用不上，照样要填色板里的一种。 */
uniform vec3 sparkle_color : source_color;
/** 水纹流得多快，0 是不动。 */
uniform float wave_speed : hint_range(0.0, 3.0, 0.01);
/** 水纹多密，1 是方案里的样子。 */
uniform float ripple_density : hint_range(0.5, 2.0, 0.01);
/** 多少格子会闪光，0 到 1，0 是不闪。 */
uniform float sparkle_chance : hint_range(0.0, 1.0, 0.001);

// 两个颜色算一样：8 位色差不到半档。
const float SAME = 0.5 / 255.0;

varying vec2 world_pos;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float value_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(hash21(i), hash21(i + vec2(1.0, 0.0)), u.x),
		mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), u.x),
		u.y);
}

void fragment() {
	vec4 base = texture(TEXTURE, UV);
	COLOR = base;
	if (base.a > 0.0 && all(lessThan(abs(base.rgb - base_color), vec3(SAME)))) {
		vec2 px = floor(world_pos);
		float t = TIME * wave_speed;
		float sway = floor(sin(px.y * 0.25 + t * 1.4) * 1.5);
		vec2 uv_wave = vec2((px.x + sway + t * 2.2) * 0.11, px.y * 0.38) * ripple_density;
		float n1 = value_noise(uv_wave);
		float n2 = value_noise(uv_wave * 1.7 - vec2(t * 0.55, -t * 0.2));
		float wave = n1 * 0.65 + n2 * 0.35;
		bool row = fract(px.y * 0.25 + n1 * 0.6) >= 0.45;

		float cell = hash21(floor(vec2(px.x * 0.5, px.y) / 6.0));
		float pulse = sin(TIME * (1.2 + cell * 1.6) + cell * 6.2831);
		vec2 local = mod(px, vec2(12.0, 6.0));
		bool spot = (local.x == 4.0 || local.x == 5.0) && local.y == 2.0;
		bool sparkle = cell >= 1.0 - sparkle_chance && pulse >= 0.86 && spot;

		vec3 col = base_color;
		if (sparkle) {
			col = sparkle_color;
		} else if (row && wave >= 0.76) {
			col = ripple_peak;
		} else if (row && wave >= 0.67) {
			col = ripple_soft;
		}
		COLOR = vec4(col, 1.0);
	}
}
