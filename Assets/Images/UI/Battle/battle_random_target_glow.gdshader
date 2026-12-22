shader_type canvas_item;
render_mode unshaded;

uniform vec2 card_size = vec2(266.0, 155.0);
uniform float padding = 12.0;

void fragment() {
	vec2 position = (UV - 0.5) * (card_size + 2.0 * padding);
	vec2 edge = abs(position) - (card_size * 0.5 - 1.5);
	float distance_to_frame = max(max(edge.x, edge.y), (edge.x + edge.y + 14.0) * 0.7071);
	float stroke = 1.0 - smoothstep(1.4, 2.8, abs(distance_to_frame));
	float glow_radius = distance_to_frame < 0.0 ? 7.0 : 12.0;
	float glow = (1.0 - smoothstep(0.0, glow_radius, abs(distance_to_frame))) * 0.62;
	vec3 tint = mix(vec3(0.54, 0.76, 1.0), vec3(1.0), stroke);
	COLOR = vec4(tint, max(stroke, glow) * COLOR.a);
}
