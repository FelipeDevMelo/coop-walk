shader_type spatial;
render_mode diffuse_lambert, specular_disabled, cull_disabled, depth_draw_always;

#define TRANSLUCENT
uniform float alpha = 0.8;
#include "res://Assets/Shaders/toon.gdshaderinc"
