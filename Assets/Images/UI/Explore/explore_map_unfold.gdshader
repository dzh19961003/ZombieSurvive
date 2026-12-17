shader_type canvas_item;
render_mode unshaded;

uniform float progress : hint_range(0.0, 1.0) = 1.0;

varying vec4 tint;

void vertex() {
	tint = COLOR;
}

void fragment() {
	// Follow the two slanted crease lines in explore_city_paper.png.
	float upper_crease = mix(0.222, 0.247, UV.x);
	float lower_crease = mix(0.775, 0.752, UV.x);
	float upper_angle = 1.49 * (1.0 - smoothstep(0.0, 0.86, progress));
	float lower_angle = 1.49 * (1.0 - smoothstep(0.15, 1.0, progress));
	vec2 paper_uv = UV;
	float light = 1.0;

	if (UV.y < upper_crease) {
		paper_uv.y = upper_crease + (UV.y - upper_crease) / cos(upper_angle);
		light -= 0.32 * sin(upper_angle);
	} else if (UV.y > lower_crease) {
		paper_uv.y = lower_crease + (UV.y - lower_crease) / cos(lower_angle);
		light -= 0.32 * sin(lower_angle);
	}

	if (paper_uv.y < 0.0 || paper_uv.y > 1.0) {
		COLOR = vec4(0.0);
	} else {
		COLOR = texture(TEXTURE, paper_uv) * tint;
		COLOR.rgb *= light;
	}
}
