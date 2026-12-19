shader_type canvas_item;
render_mode unshaded;

uniform float storm : hint_range(0.0, 1.0) = 0.0;

float rain_hash(vec2 cell) {
	return fract(sin(dot(cell, vec2(127.1, 311.7))) * 43758.5453);
}

float rain_layer(vec2 point, float density, float speed) {
	vec2 grid = vec2(point.x - 0.29 * point.y, point.y) * density;
	float column_speed = mix(0.75, 1.25, rain_hash(vec2(floor(grid.x), 17.0)));
	grid.y -= TIME * speed * column_speed;
	vec2 cell = floor(grid);
	vec2 drop = fract(grid);
	float seed = rain_hash(cell);
	float center = mix(0.12, 0.88, rain_hash(cell + vec2(19.0, 7.0)));
	float width = 1.0 - smoothstep(0.010, 0.032, abs(drop.x - center));
	float trail = smoothstep(0.10, 0.63, drop.y) * (1.0 - smoothstep(0.69, 0.83, drop.y));
	return width * trail * step(mix(0.73, 0.53, storm), seed);
}

void fragment() {
	float aspect = SCREEN_PIXEL_SIZE.y / SCREEN_PIXEL_SIZE.x;
	vec2 point = UV * vec2(aspect, 1.0);
	float far_rain = rain_layer(point + vec2(0.17, 0.03), 35.0, 13.0);
	float near_rain = rain_layer(point, 24.0, 16.0);
	float alpha = (far_rain * 0.23 + near_rain * 0.38) * mix(1.0, 1.18, storm);
	COLOR = vec4(vec3(0.72, 0.84, 0.96), alpha);
}
