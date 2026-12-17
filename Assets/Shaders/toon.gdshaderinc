// Cel shading shared by toon.gdshader and toon_translucent.gdshader.
// Two hard light bands, a cool tinted shadow tone, a rim on the lit edge and an optional small
// hard highlight. The surface color is the material color times the vertex color, so painted
// models (vertex colors) and flat ones (material color) both work.
// The shadow side gets the scene's ambient light plus a share of the tinted shadow tone, so the
// character keeps her colors in dark places without glowing.

uniform vec3 albedo : source_color = vec3(1.0);
uniform vec3 shadow_tint : source_color = vec3(0.5, 0.5, 0.68);
uniform float shadow_fill = 0.35;   // share of the tinted shadow tone always present
uniform float mid_tone = 0.72;      // brightness of the half-lit band
uniform float band_edge = 0.04;     // softness of the band edges
uniform float rim_strength = 0.35;
uniform float gloss = 0.0;          // 0: matte, 1: a small hard highlight
uniform float emission = 0.0;

void fragment() {
	vec3 base = albedo * COLOR.rgb;
	ALBEDO = base;
	EMISSION = pow(base, vec3(1.25)) * shadow_tint * 1.15 * shadow_fill + base * emission;
#ifdef TRANSLUCENT
	ALPHA = alpha;
#endif
}

void light() {
	float ndl = dot(NORMAL, LIGHT);
	float lit = min(ndl, 1.0) * smoothstep(0.2, 0.8, ATTENUATION);
	float full = smoothstep(0.32 - band_edge, 0.32 + band_edge, lit);
	float half_ = smoothstep(-band_edge, band_edge, lit);
	float tone = mid_tone * half_ + (1.0 - mid_tone) * full;
	DIFFUSE_LIGHT += tone * LIGHT_COLOR / PI;

	float fres = 1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	float rim = smoothstep(0.62, 0.68, fres) * smoothstep(-0.1, 0.25, ndl) * ATTENUATION;
	DIFFUSE_LIGHT += vec3(rim * rim_strength) * LIGHT_COLOR / PI;

	if (gloss > 0.0) {
		vec3 h = normalize(LIGHT + VIEW);
		float spec = smoothstep(0.955, 0.965, dot(NORMAL, h)) * ATTENUATION;
		SPECULAR_LIGHT += vec3(spec * gloss) * LIGHT_COLOR / PI;
	}
}
