shader_type spatial;
render_mode unshaded, cull_front, depth_draw_opaque;

// Inverted hull outline with a constant width on screen, for the cel-shaded characters.
// The line color is a dark, cool version of the surface color rather than black.
uniform vec3 color : source_color = vec3(0.1);
uniform float width = 2.6;          // pixels at 1600 px wide

void vertex() {
	vec4 clip = PROJECTION_MATRIX * MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
	vec3 n = normalize(mat3(MODELVIEW_MATRIX) * NORMAL);
	vec2 dir = normalize((PROJECTION_MATRIX * vec4(n, 0.0)).xy + vec2(1e-6));
	clip.xy += dir / VIEWPORT_SIZE * width * 2.0 * clip.w * (VIEWPORT_SIZE.x / 1600.0);
	POSITION = clip;
}

void fragment() {
	ALBEDO = color;
}
