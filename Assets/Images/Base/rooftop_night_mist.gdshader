shader_type canvas_item;

uniform float time_sec = 0.0;
uniform float mist_opacity : hint_range(0.0, 0.4, 0.01) = 0.13;
uniform vec3 mist_color : source_color = vec3(0.64, 0.74, 0.90);
uniform vec2 world_size = vec2(1080.0, 3290.0);
uniform vec2 drift_velocity = vec2(19.0, 6.0);

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.23);
	return fract(p.x * p.y);
}

float value_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	float a = hash21(i);
	float b = hash21(i + vec2(1.0, 0.0));
	float c = hash21(i + vec2(0.0, 1.0));
	float d = hash21(i + vec2(1.0, 1.0));
	return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

float fbm(vec2 p) {
	float sum = 0.0;
	float amp = 0.54;
	mat2 rot = mat2(vec2(0.88, 0.47), vec2(-0.47, 0.88));
	for (int i = 0; i < 3; i++) {
		sum += amp * value_noise(p);
		p = rot * p * 2.05 + vec2(9.2, 4.7);
		amp *= 0.5;
	}
	return sum;
}

float lamp_clear(vec2 world_px, vec2 center, vec2 radii) {
	vec2 d = (world_px - center) / radii;
	return smoothstep(0.25, 1.25, dot(d, d));
}

void fragment() {
	vec2 world_px = UV * world_size;

	// Two gentle horizontal-diagonal night mist ribbons drifting at slightly different speeds
	vec2 flow_a = (world_px - drift_velocity * (time_sec + 8.0)) / vec2(620.0, 340.0);
	vec2 flow_b = (world_px - drift_velocity * 0.62 * (time_sec + 23.0)) / vec2(860.0, 460.0);

	float wisp_a = fbm(flow_a + vec2(0.0, 0.25 * sin(flow_a.x * 1.4 + time_sec * 0.05)));
	float wisp_b = fbm(flow_b + vec2(3.7, 1.9));
	float mist = smoothstep(0.45, 0.66, wisp_a * 0.62 + wisp_b * 0.46);

	// Slightly fuller mist near outer rooftop edges & street margins, thinner right around warm lamp pools
	float edge_boost = 0.82 + 0.30 * smoothstep(220.0, 520.0, abs(world_px.x - 540.0));
	float clear_wh   = lamp_clear(world_px, vec2(345.0, 475.0), vec2(115.0, 130.0));
	float clear_door = lamp_clear(world_px, vec2(827.0, 475.0), vec2(95.0, 110.0));
	float clear_tent = lamp_clear(world_px, vec2(569.0, 865.0), vec2(170.0, 140.0));
	float warm_clearing = mix(0.42, 1.0, clear_wh * clear_door * clear_tent);

	float alpha = mist * mist_opacity * edge_boost * warm_clearing;
	COLOR = vec4(mist_color, clamp(alpha, 0.0, 0.22));
}
