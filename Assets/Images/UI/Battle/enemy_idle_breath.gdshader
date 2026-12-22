shader_type canvas_item;

uniform float breath_phase = 0.0;
uniform float visible_height_fraction = 1.0;
varying vec4 vertex_tint;

void vertex() {
	vertex_tint = COLOR;
}

void fragment() {
	float inhale = 0.5 - 0.5 * cos(TAU * breath_phase);
	// 抬升头部与肩膀，胸腰之间平滑过渡，保持下身和双脚固定。
	float lift_weight = 1.0 - smoothstep(0.29, 0.53, UV.y * visible_height_fraction);
	float lift_uv = (9.0 / 1536.0) / visible_height_fraction;
	vec2 source_uv = UV + vec2(0.0, lift_uv * lift_weight * inhale);
	COLOR = texture(TEXTURE, source_uv) * vertex_tint;
}
