shader_type canvas_item;
render_mode unshaded;

uniform float progress : hint_range(0.0, 1.0) = 1.0;
uniform bool crossed = false;

void fragment() {
	// 命中首帧就露出爪尖，单向抓痕从右上向左下划开，交叉抓痕从两侧同时落下。
	float distance_along_claw = crossed ? UV.y : (1.0 - UV.x + UV.y) * 0.5;
	float edge = mix(0.42, 1.08, progress);
	COLOR.a *= 1.0 - smoothstep(edge - 0.08, edge, distance_along_claw);
}
