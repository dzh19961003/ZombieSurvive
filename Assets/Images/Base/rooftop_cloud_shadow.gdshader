shader_type canvas_item;
render_mode blend_mul;

uniform float time_sec = 0.0;
uniform float shadow_strength : hint_range(0.0, 1.0, 0.01) = 0.92;
uniform vec3 shadow_tint : source_color = vec3(0.64, 0.70, 0.83);
uniform vec2 world_size = vec2(1080.0, 3290.0);
uniform vec2 drift_velocity = vec2(30.0, 22.0);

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
	float amp = 0.55;
	mat2 rot = mat2(vec2(0.80, 0.60), vec2(-0.60, 0.80));
	for (int i = 0; i < 3; i++) {
		sum += amp * value_noise(p);
		p = rot * p * 2.03 + vec2(11.7, 5.3);
		amp *= 0.5;
	}
	return sum;
}

void fragment() {
	// Work in world pixels so clouds keep natural proportions across the tall map.
	vec2 world_px = UV * world_size;

	// Offset initial phase so a soft cloud edge is already sweeping across the upper-right rooftop at morning start.
	vec2 flow = world_px - drift_velocity * (time_sec + 14.0);

	// Slight anisotropic stretch along wind direction + organic curl warp.
	vec2 base_uv = vec2(flow.x * 0.92 + flow.y * 0.39, -flow.x * 0.39 + flow.y * 0.92) / 680.0;
	vec2 warp = vec2(
		fbm(base_uv * 1.35 + vec2(time_sec * 0.012, 2.1)),
		fbm(base_uv * 1.35 + vec2(7.4, -time_sec * 0.010))
	);
	float puff = fbm(base_uv + 0.42 * (warp - 0.48));

	// Large-scale cloud-band envelope so sunny clearings alternate with distinct drifting cloud masses.
	float band = value_noise(base_uv * 0.52 + vec2(3.8, 1.2));
	float density = puff * 0.68 + band * 0.42;

	// Value-noise FBM ranges roughly [0.34, 0.68]; map [0.49, 0.62] for crisp sunny gaps + soft cloud cores.
	float cloud_mask = smoothstep(0.485, 0.615, density);

	vec3 mul_color = mix(vec3(1.0), shadow_tint, cloud_mask * shadow_strength);
	COLOR = vec4(mul_color, 1.0);
}
