shader_type canvas_item;

uniform float head_phase = 0.0;
uniform float blink : hint_range(0.0, 1.0) = 0.0;

const float HEAD_LIFT = 3.0;
const float EYE_TOP = 34.0;
const float EYE_BOTTOM = 42.0;

varying vec4 sprite_color;

void vertex() {
	sprite_color = COLOR;
	// Give the hair room to rise while keeping the sprite's bottom edge fixed.
	float headroom = HEAD_LIFT * (1.0 - UV.y);
	VERTEX.y -= headroom;
	UV.y -= headroom * TEXTURE_PIXEL_SIZE.y;
}

void fragment() {
	vec2 sprite_pixel = UV / TEXTURE_PIXEL_SIZE;
	float rise = 0.5 - 0.5 * cos(TAU * head_phase);
	// The neck meets the strumming sprite at row 49.
	float lift = HEAD_LIFT * rise * (1.0 - smoothstep(40.0, 49.0, sprite_pixel.y));
	vec2 face = sprite_pixel + vec2(0.0, lift);

	// Blend adjacent source rows during the lift to keep the motion smooth at native size.
	vec2 row_uv = UV + vec2(0.0, floor(lift) * TEXTURE_PIXEL_SIZE.y);
	vec4 seated = texture(TEXTURE, row_uv);
	if (fract(lift) > 0.0) {
		vec4 next_row = texture(TEXTURE, row_uv + vec2(0.0, TEXTURE_PIXEL_SIZE.y));
		seated = mix(seated, next_row, fract(lift));
	}
	// Eye centers and half-widths in the original 105 x 168 sprite.
	vec2 eye = mix(vec2(39.5, 3.0), vec2(54.5, 4.0), step(47.0, face.x));
	float center_distance = abs(face.x - eye.x) / eye.y;
	if (blink > 0.0 && center_distance < 1.0 && face.y > EYE_TOP - 0.25 && face.y < EYE_BOTTOM + 0.25) {
		float lid_line = 39.4 - center_distance * center_distance * 1.3;
		// Bring the upper lid down and the lower lid up to meet at the lash line.
		float opening_top = mix(EYE_TOP, lid_line, blink);
		float opening_bottom = mix(EYE_BOTTOM, lid_line, blink);
		float eye_y = mix(EYE_TOP, EYE_BOTTOM, clamp(
			(face.y - opening_top) / max(opening_bottom - opening_top, 0.01), 0.0, 1.0));
		vec4 open_eye = texture(TEXTURE, vec2(face.x, eye_y) * TEXTURE_PIXEL_SIZE);
		vec4 skin = texture(TEXTURE, vec2(face.x, 42.5) * TEXTURE_PIXEL_SIZE);
		skin.rgb *= mix(0.82, 1.0, smoothstep(EYE_TOP, EYE_BOTTOM, face.y));

		float lash = (1.0 - smoothstep(0.35, 0.95, abs(face.y - lid_line)))
			* (1.0 - smoothstep(0.70, 0.96, center_distance));
		skin.rgb = mix(skin.rgb, vec3(0.24, 0.14, 0.09), lash * smoothstep(0.65, 1.0, blink));
		float opening = smoothstep(opening_top - 0.4, opening_top + 0.4, face.y)
			* (1.0 - smoothstep(opening_bottom - 0.4, opening_bottom + 0.4, face.y));
		vec4 closing_eye = mix(skin, open_eye, opening * (1.0 - smoothstep(0.85, 1.0, blink)));
		float edge = (1.0 - smoothstep(0.80, 1.0, center_distance))
			* smoothstep(EYE_TOP - 0.25, EYE_TOP + 0.5, face.y)
			* (1.0 - smoothstep(EYE_BOTTOM - 0.5, EYE_BOTTOM + 0.25, face.y));
		seated = mix(seated, closing_eye, edge * smoothstep(0.0, 0.2, blink));
	}
	COLOR = sprite_color * seated;
}
