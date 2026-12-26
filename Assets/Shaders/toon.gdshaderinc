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
uniform float full_at = 0.32;       // light (n·l) where the fully lit band starts
uniform float soft_shadows = 0.0;  // 1: follow the shadow map's soft edges (the world, whose shadows come from far)
uniform float rim_strength = 0.35;
uniform float gloss = 0.0;          // 0: matte, 1: a small hard highlight
uniform float emission = 0.0;
uniform float use_vertex_color = 1.0; // 0: ignore the mesh's vertex colors (materials that never used them)
uniform float withered = 0.0;       // 1: dried up, with no color or light of its own (a fairy nobody plays, in the lobby)
uniform vec3 glow : source_color = vec3(0.0); // light of its own, added as is (a lit plate, a lantern)

// Healed stretches of the world (see HealingZone): center x and z, radius, and how much the edge glows
global uniform vec4 heal_zone_0;
global uniform vec4 heal_zone_1;
global uniform vec4 heal_zone_2;
global uniform vec4 heal_zone_3;
global uniform vec4 heal_zone_4;
uniform vec3 restored = vec3(1.0);  // the material's color inside them
uniform float heals = 0.0;          // 1: this material belongs to a world that heals

varying vec3 world_at;

void vertex() {
	world_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

// x: 1 inside the zone, y: the glow of its edge
vec2 heal_from(vec4 zone, float ragged) {
	if (zone.z <= 0.0) return vec2(0.0);
	float inside = zone.z + ragged * min(1.0, zone.z * 0.1) - distance(world_at.xz, zone.xy);
	return vec2(smoothstep(-0.3, 0.3, inside), zone.w * smoothstep(-0.3, 0.3, inside) * smoothstep(3.0, 0.0, inside));
}

void fragment() {
#ifdef DOUBLE_SIDED
	if (!FRONT_FACING) NORMAL = -NORMAL;   // thin leaves and blades are lit from whichever side we see
#endif
	vec3 own = albedo;
	vec2 heal = vec2(0.0);
	if (heals > 0.5) {
		float ragged = 1.6 * sin(world_at.x * 0.9 + sin(world_at.z * 0.7)) + 1.2 * sin(world_at.z * 1.3 + world_at.y);
		heal = max(max(heal_from(heal_zone_0, ragged), heal_from(heal_zone_1, ragged)),
				max(max(heal_from(heal_zone_2, ragged), heal_from(heal_zone_3, ragged)), heal_from(heal_zone_4, ragged)));
		own = mix(albedo, restored, heal.x);
	}
	vec3 base = own * mix(vec3(1.0), COLOR.rgb, use_vertex_color);
	base = mix(base, dot(base, vec3(0.3, 0.55, 0.15)) * vec3(0.52, 0.37, 0.24), withered);
	ALBEDO = base;
	EMISSION = pow(base, vec3(1.25)) * shadow_tint * 1.15 * shadow_fill + base * emission * (1.0 - withered) + glow + vec3(1.0, 0.7, 0.25) * heal.y;
#ifdef TRANSLUCENT
	ALPHA = alpha;
#endif
}

void light() {
	float ndl = dot(NORMAL, LIGHT);
	// A lamp always fades with distance. Only the sun keeps the flat bands: its ATTENUATION is just the
	// shadow, while a lamp's nears 0 at the end of its reach, where the half-lit band would still be half on.
	float soft = LIGHT_IS_DIRECTIONAL ? soft_shadows : 1.0;
	float shade = mix(smoothstep(0.2, 0.8, ATTENUATION), ATTENUATION, soft);
	float lit = min(ndl, 1.0) * shade;
	float full = smoothstep(full_at - band_edge, full_at + band_edge, lit);
	float half_ = smoothstep(-band_edge, band_edge, lit);
	float tone = (mid_tone * half_ + (1.0 - mid_tone) * full) * mix(1.0, shade, soft);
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
