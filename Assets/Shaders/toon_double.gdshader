shader_type spatial;
render_mode diffuse_lambert, specular_disabled, cull_disabled;

// The cel shading of toon.gdshader for thin surfaces seen from both sides (grass blades, leaves).
#define DOUBLE_SIDED
#include "res://Assets/Shaders/toon.gdshaderinc"
