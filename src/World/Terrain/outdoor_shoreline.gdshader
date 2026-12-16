// 岸边：北、西、东岸草边外面一道亮线，南岸崖脚下一道白浪，白浪下面是崖面的倒影。
// 哪个像素画什么由代码照陆地轮廓算好，写成一张图交给这里（rules/Foundation/Terrain/ShoreEffects.cs）：
// 红绿蓝是倒影对着的那个颜色；透明度那一字节低 5 位是离崖脚几个像素，32 亮线，64 上面有崖面，128 有倒影的颜色。
// 这一层夹在浅水与深水之间，所以只画在浅水上。颜色、白浪多宽、倒影多长在材质里，这里不给默认值。
shader_type canvas_item;

/** 岸边亮线。 */
uniform vec3 line_color : source_color;
/** 白浪紧挨着崖脚的那一排。 */
uniform vec3 foam_near : source_color;
/** 白浪下面几排。 */
uniform vec3 foam_far : source_color;
/** 倒影亮的那一档：崖面上比「倒影中间」那一档的界线亮的像素倒成它。 */
uniform vec3 reflection_light : source_color;
/** 倒影中间那一档。 */
uniform vec3 reflection_mid : source_color;
/** 倒影暗的那一档。 */
uniform vec3 reflection_dark : source_color;
/** 崖面上比这个颜色暗（或一样亮）的像素，倒影成暗的那一档。 */
uniform vec3 reflection_dark_limit : source_color;
/** 崖面上比这个颜色暗（或一样亮）、又比上一条亮的像素，倒影成中间那一档。 */
uniform vec3 reflection_mid_limit : source_color;
/** 白浪几个像素宽，从崖脚往下数。 */
uniform int foam_width : hint_range(0, 8);
/** 倒影最短几个像素（白浪下面算起），每三列像素随机取一个长度。 */
uniform int reflection_shortest : hint_range(0, 15);
/** 倒影最长几个像素。 */
uniform int reflection_longest : hint_range(0, 15);
/** 白浪往下涌一个像素的节奏，0 是不动。 */
uniform float foam_speed : hint_range(0.0, 5.0, 0.01);

// 两个亮度算一样：差不到 8 位的半档。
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

float luma(vec3 c) {
	return dot(c, vec3(0.299, 0.587, 0.114));
}

void fragment() {
	ivec2 size = textureSize(TEXTURE, 0);
	vec4 m = texelFetch(TEXTURE, clamp(ivec2(floor(UV * vec2(size))), ivec2(0), size - 1), 0);
	int bits = int(round(m.a * 255.0));
	vec2 px = floor(world_pos);
	vec4 col = vec4(0.0);
	if ((bits & 64) != 0) {
		int below = bits & 31;
		// 每四列一组错开节拍，白浪不是整条一起动。
		int beat = int(mod(floor(TIME * foam_speed), 3.0)) + int(mod(floor(px.x / 4.0), 2.0));
		int foam = foam_width + ((foam_speed > 0.0 && beat % 3 == 0) ? 1 : 0);
		int span = max(reflection_longest - reflection_shortest + 1, 1);
		int mirror_length = reflection_shortest + int(floor(hash21(vec2(floor(px.x / 3.0), 7.0)) * float(span)));
		if (below <= foam) {
			col = vec4(below == 1 ? foam_near : foam_far, 1.0);
		} else if ((bits & 128) != 0 && below - foam_width <= mirror_length) {
			float l = luma(m.rgb);
			vec3 shade = reflection_light;
			if (l <= luma(reflection_dark_limit) + SAME) {
				shade = reflection_dark;
			} else if (l <= luma(reflection_mid_limit) + SAME) {
				shade = reflection_mid;
			}
			col = vec4(shade, 1.0);
		}
	}
	if (col.a == 0.0 && (bits & 32) != 0) {
		col = vec4(line_color, 1.0);
	}
	COLOR = col;
}
