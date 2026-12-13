shader_type canvas_item;
render_mode unshaded;

// #4B98BF。所有边框共用这个颜色，状态染色只作用于底色。
uniform vec4 border_color : source_color = vec4(0.294118, 0.596078, 0.749020, 1.0);
uniform float border_width = 4.0;
uniform float corner_cut = 20.0;
varying vec4 panel_tint;

void vertex() {
    panel_tint = COLOR;
}

void fragment() {
    // PNG 提供切角轮廓和中心底色，跳过原图中多层高光、暗边。
    vec2 edge = min(UV, vec2(1.0) - UV) / TEXTURE_PIXEL_SIZE;
    float diagonal = (edge.x + edge.y - corner_cut) * 0.70710678;
    float inset = min(min(edge.x, edge.y), diagonal);
    vec3 fill = texture(TEXTURE, vec2(0.5)).rgb * panel_tint.rgb;
    vec3 color = mix(border_color.rgb, fill, step(border_width, inset));
    float coverage = step(0.5, texture(TEXTURE, UV).a);
    COLOR = vec4(color, coverage * panel_tint.a);
}
