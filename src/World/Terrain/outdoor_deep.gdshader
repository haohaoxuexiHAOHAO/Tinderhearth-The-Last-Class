// 深水：哪几个像素是深水、离浅水那一侧多远由代码照数据层算好，写成一张图交给这里（rules/Foundation/Terrain/DeepEdges.cs）：
// 透明的不是深水；不透明的红、绿两字节拼成离浅水那一侧几个像素（1/4096 像素一档，红是高位），两字节都满是离得更远。
// 挨着浅水的那一圈按三档宽画三种过渡色，再往里是深水的底色，底色上加浪尖（water_crests.gdshaderinc，与浅水同一个做法）。
// 交界怎么弯由代码定，颜色、三档多宽与浪尖在材质里（assets/self-drawn/tiles/ 下的 .tres），改了当场就变，这里不给默认值。
// 这一层盖在岸边效果那一层上面，深水直接挨着崖脚的地方看不到白浪与倒影。
shader_type canvas_item;

#include "res://src/World/Terrain/water_crests.gdshaderinc"

/** 深水的底色：要与地面图块表上深水那块整块一样，载入时核（数据层的深水标记瓦片画的是那一块）。 */
uniform vec3 base_color : source_color;
/** 过渡色最外那一档，挨着浅水。 */
uniform vec3 edge_near : source_color;
/** 过渡色中间那一档。 */
uniform vec3 edge_mid : source_color;
/** 过渡色最里那一档，挨着深水的底色。 */
uniform vec3 edge_far : source_color;
/** 浪尖淡的那一档。 */
uniform vec3 ripple_soft : source_color;
/** 浪尖亮的那一档，画在高的那几处。 */
uniform vec3 ripple_peak : source_color;
/** 最外那一档多宽，以像素计，从交界往里量。0 是没有这一档。 */
uniform float edge_near_width : hint_range(0.0, 2.0, 0.1);
/** 中间那一档多宽。 */
uniform float edge_mid_width : hint_range(0.0, 2.0, 0.1);
/** 最里那一档多宽。 */
uniform float edge_far_width : hint_range(0.0, 2.0, 0.1);
/** 水面的高低变得多快，0 是不动。 */
uniform float wave_speed : hint_range(0.0, 3.0, 0.01);
/** 浪多密：越大，一道道浪越小越密。 */
uniform float ripple_density : hint_range(0.5, 2.0, 0.01);
/** 浪尖多不多，0 到 1，0 是没有浪尖。 */
uniform float ripple_amount : hint_range(0.0, 1.0, 0.01);

// 离多远一个像素分成几档，同 DeepMask 写图时的那个数。
const float DISTANCE_STEPS = 4096.0;

varying vec2 world_pos;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

void fragment() {
	ivec2 size = textureSize(TEXTURE, 0);
	vec4 m = texelFetch(TEXTURE, clamp(ivec2(floor(UV * vec2(size))), ivec2(0), size - 1), 0);
	vec4 col = vec4(0.0);
	if (m.a > 0.0) {
		float d = (round(m.r * 255.0) * 256.0 + round(m.g * 255.0)) / DISTANCE_STEPS;
		float until_near = edge_near_width;
		float until_mid = until_near + edge_mid_width;
		float until_far = until_mid + edge_far_width;
		if (d < until_near) {
			col = vec4(edge_near, 1.0);
		} else if (d < until_mid) {
			col = vec4(edge_mid, 1.0);
		} else if (d < until_far) {
			col = vec4(edge_far, 1.0);
		} else {
			int crest = water_crest(floor(world_pos), TIME * wave_speed, ripple_density, ripple_amount);
			col = vec4(crest == 2 ? ripple_peak : crest == 1 ? ripple_soft : base_color, 1.0);
		}
	}
	COLOR = col;
}
