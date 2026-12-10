shader_type canvas_item;
render_mode unshaded;

uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform vec4 highlight : source_color = vec4(1.0, 0.85, 0.58, 1.0);

// Clockwise centerline of the eight chamfered edges in the 644 x 156 card.
const vec2 BORDER[8] = {
	vec2(19.0, 1.5), vec2(619.0, 1.5), vec2(642.5, 25.0), vec2(642.5, 137.0),
	vec2(625.0, 154.5), vec2(25.0, 154.5), vec2(1.5, 131.0), vec2(1.5, 19.0)
};
const float PERIMETER = 2.0 * (600.0 + 112.0 + (23.5 + 17.5) * 1.41421356);
const float GLOW_RADIUS = 8.0;

void fragment() {
	float inherited_alpha = COLOR.a;
	COLOR = vec4(0.0);
	if (progress > 0.0 && progress < 1.0) {
		vec2 point = UV * vec2(662.0, 174.0) - vec2(9.0);
		float head = 0.075 + 0.50 * progress;
		float length_so_far = 0.0;
		float light = 0.0;
		float core_light = 0.0;

		// Overlap the adjacent edges at corners so their light does not jump between segments.
		for (int i = 0; i < 8; i++) {
			vec2 edge = BORDER[(i + 1) % 8] - BORDER[i];
			float edge_length = length(edge);
			float t = clamp(dot(point - BORDER[i], edge) / dot(edge, edge), 0.0, 1.0);
			vec2 offset = point - (BORDER[i] + edge * t);
			float distance_squared = dot(offset, offset);
			if (distance_squared < GLOW_RADIUS * GLOW_RADIUS) {
				float arc = (length_so_far + edge_length * t) / PERIMETER;
				// Two opposite heads on the same loop, each with a soft front and a longer tail.
				float relative_arc = mod(arc - head + 0.25, 0.5) - 0.25;
				float beam = smoothstep(-0.115, -0.005, relative_arc)
					* (1.0 - smoothstep(0.005, 0.035, relative_arc));
				float distance_to_edge = sqrt(distance_squared);
				float core = 1.0 - smoothstep(1.35, 3.0, distance_to_edge);
				float glow = 1.0 - smoothstep(1.5, GLOW_RADIUS, distance_to_edge);
				core_light = max(core_light, beam * core);
				light = max(light, beam * (core * 0.75 + glow * 0.25));
			}
			length_so_far += edge_length;
		}

		float envelope = smoothstep(0.0, 0.10, progress) * (1.0 - smoothstep(0.84, 1.0, progress));
		vec3 warm_white = mix(highlight.rgb, vec3(1.0), core_light * 0.7);
		COLOR = vec4(warm_white, light * envelope * inherited_alpha);
	}
}
