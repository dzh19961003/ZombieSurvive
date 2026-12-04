shader_type canvas_item;

uniform float wind_phase = 0.0;
uniform float wind_strength : hint_range(0.0, 2.0, 0.05) = 1.0;

varying vec4 sprite_color;

void vertex() {
	sprite_color = COLOR;
}

float horizontal_mask(float x, float left, float right, float feather) {
	return smoothstep(left, left + feather, x) * (1.0 - smoothstep(right - feather, right, x));
}

void fragment() {
	// The day and night textures share the same layout. Work in source pixels.
	vec2 pixel = UV / TEXTURE_PIXEL_SIZE;
	float angle = TAU * wind_phase;
	vec3 sway = vec3(4.5, 5.0, 3.2) * sin(angle) + vec3(0.75, -0.45, 0.4) * (1.0 - cos(angle));

	// Left to right: towel, shirt, pants. The fabric is pinned at the top.
	vec3 fabric = vec3(
		horizontal_mask(pixel.x, 89.0, 170.0, 13.0) * smoothstep(13.0, 89.0, pixel.y) * (1.0 - smoothstep(95.0, 107.0, pixel.y)),
		horizontal_mask(pixel.x, 196.0, 308.0, 13.0) * smoothstep(35.0, 108.0, pixel.y) * (1.0 - smoothstep(114.0, 123.0, pixel.y)),
		horizontal_mask(pixel.x, 377.0, 468.0, 12.0) * smoothstep(25.0, 118.0, pixel.y) * (1.0 - smoothstep(122.0, 129.0, pixel.y))
	);

	// Fade toward the shared shadow of the rack so its base stays fixed.
	float shadow_depth = smoothstep(119.0, 126.0, pixel.y) * (1.0 - smoothstep(146.0, 155.0, pixel.y));
	vec3 shadows = shadow_depth * vec3(
		horizontal_mask(pixel.x, 107.0, 232.0, 15.0),
		horizontal_mask(pixel.x, 215.0, 364.0, 15.0),
		horizontal_mask(pixel.x, 386.0, 507.0, 15.0)
	);

	vec2 displacement = vec2(
		dot(fabric + 0.55 * shadows, sway),
		dot(fabric, vec3(0.45, 0.8, 0.25)) * sin(2.0 * angle) + 0.14 * dot(shadows, sway)
	);
	COLOR = sprite_color * texture(TEXTURE, UV - wind_strength * displacement * TEXTURE_PIXEL_SIZE);
}
