shader_type canvas_item;

uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform bool use_plate_mask = false;
uniform sampler2D plate_mask : filter_linear;

void fragment() {
	// Match the badge's rounded frame and keep the highlight inside its border.
	vec2 point = (UV - vec2(0.5)) * vec2(218.0, 64.0);
	vec2 corner = abs(point) - vec2(96.0, 19.0);
	float edge = length(max(corner, vec2(0.0))) + min(max(corner.x, corner.y), 0.0) - 10.0;
	float mask = 1.0 - smoothstep(-1.0, 0.0, edge);
	if (use_plate_mask) {
		mask = texture(plate_mask, UV).a;
	}

	float sweep = mix(-0.32, 1.32, progress);
	float distance_to_sweep = abs(UV.x + (UV.y - 0.5) * 0.16 - sweep);
	float glow = 1.0 - smoothstep(0.015, 0.22, distance_to_sweep);
	float highlight = 1.0 - smoothstep(0.0, 0.055, distance_to_sweep);
	COLOR *= vec4(0.66, 0.88, 1.0, (glow * 0.22 + highlight * 0.24) * mask);
}
