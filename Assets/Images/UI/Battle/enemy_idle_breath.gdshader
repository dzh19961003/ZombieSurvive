shader_type canvas_item;

uniform float breath_phase = 0.0;
uniform float visible_height_fraction = 1.0;
uniform vec3 drool = vec3(0.0);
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
	// 在呼吸偏移后的贴图坐标中摆动黏液，越靠近嘴角越稳定。
	if (drool.z > 0.0) {
		vec2 local = source_uv / TEXTURE_PIXEL_SIZE - drool.xy;
		float weight = smoothstep(0.22, 0.9, local.y / drool.z)
			* (1.0 - smoothstep(8.0, 14.0, abs(local.x)))
			* (1.0 - smoothstep(0.0, 7.0, local.y - drool.z));
		float phase = TAU * breath_phase;
		vec2 motion = vec2(1.6 * sin(phase), 1.8 * sin(phase * 2.0) - 1.0);
		source_uv -= TEXTURE_PIXEL_SIZE * motion * weight;
	}
	COLOR = texture(TEXTURE, source_uv) * vertex_tint;
}
