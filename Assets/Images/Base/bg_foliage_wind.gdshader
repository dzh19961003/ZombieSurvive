shader_type canvas_item;

uniform float time_sec = 0.0;
uniform float wind_strength : hint_range(0.0, 2.5, 0.05) = 1.0;
uniform bool night_mode = false;

varying vec4 sprite_color;

void vertex() {
	sprite_color = COLOR;
}

float foliage_score(vec4 c, bool is_night) {
	if (is_night) {
		// Under blue night moonlight, tree canopies still have noticeably higher green than red (unlike gray pavement/walls)
		float night_green = smoothstep(0.012, 0.055, c.g - c.r) * smoothstep(0.03, 0.12, c.g);
		return clamp(night_green, 0.0, 1.0);
	}
	// Daytime green leaves
	float green_leaf = smoothstep(0.045, 0.12, c.g - c.b) * smoothstep(-0.03, 0.04, c.g - c.r);
	// Daytime autumn amber/russet shrubs
	float autumn_leaf = smoothstep(0.13, 0.24, c.r - c.b)
		* smoothstep(0.05, 0.14, c.g - c.b)
		* (1.0 - smoothstep(0.16, 0.26, abs(c.r - c.g)));
	return clamp(max(green_leaf, autumn_leaf * 0.85), 0.0, 1.0);
}

void fragment() {
	// Use normalized UV (0..1) so both bg_expanded (894x2300) and night_bg_expanded (909x2339) align identically.
	vec2 px = UV / TEXTURE_PIXEL_SIZE;

	float left_trees   = 1.0 - smoothstep(0.098, 0.119, UV.x);
	float right_trees  = smoothstep(0.939, 0.957, UV.x);
	float top_planters = 1.0 - smoothstep(0.035, 0.044, UV.y);
	float roof_vines   = smoothstep(0.537, 0.544, UV.y) * (1.0 - smoothstep(0.578, 0.586, UV.y));
	float base_hedges  = smoothstep(0.643, 0.655, UV.y) * (1.0 - smoothstep(0.770, 0.780, UV.y));
	float bottom_grove = smoothstep(0.864, 0.880, UV.y);

	// Exclude downstairs wooden bench so it stays rigid
	float bench_block = smoothstep(0.733, 0.747, UV.x) * (1.0 - smoothstep(0.836, 0.850, UV.x))
		* smoothstep(0.730, 0.737, UV.y) * (1.0 - smoothstep(0.770, 0.777, UV.y));
	base_hedges *= (1.0 - bench_block);

	float zone = max(max(left_trees, right_trees), max(max(top_planters, roof_vines), max(base_hedges, bottom_grove)));

	if (zone <= 0.001 || wind_strength <= 0.001) {
		COLOR = sprite_color * texture(TEXTURE, UV);
	} else {
		vec2 step_uv = vec2(4.5) * TEXTURE_PIXEL_SIZE;
		float f0 = foliage_score(texture(TEXTURE, UV), night_mode);
		float f1 = foliage_score(texture(TEXTURE, UV + vec2( step_uv.x,  step_uv.y)), night_mode);
		float f2 = foliage_score(texture(TEXTURE, UV + vec2(-step_uv.x,  step_uv.y)), night_mode);
		float f3 = foliage_score(texture(TEXTURE, UV + vec2( step_uv.x, -step_uv.y)), night_mode);
		float f4 = foliage_score(texture(TEXTURE, UV + vec2(-step_uv.x, -step_uv.y)), night_mode);
		float canopy = smoothstep(0.16, 0.58, f0 * 0.36 + (f1 + f2 + f3 + f4) * 0.16) * zone;

		float tree_phase = px.x * 0.024 + px.y * 0.017;
		float speed_scale = night_mode ? 0.78 : 1.0;
		float primary = sin(time_sec * 1.35 * speed_scale - tree_phase);
		float rustle  = sin(time_sec * 2.85 * speed_scale - tree_phase * 1.7 + px.y * 0.045) * 0.30;
		float lift    = cos(time_sec * 1.65 * speed_scale - tree_phase * 1.2) * 0.42;

		float amp = mix(2.8, 4.0, bottom_grove) * (1.0 - 0.38 * roof_vines);
		vec2 disp_px = canopy * wind_strength * amp * vec2(primary + rustle + 0.20, lift + rustle * 0.4);

		COLOR = sprite_color * texture(TEXTURE, UV - disp_px * TEXTURE_PIXEL_SIZE);
	}
}
