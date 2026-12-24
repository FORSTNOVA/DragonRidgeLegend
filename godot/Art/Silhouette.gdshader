shader_type canvas_item;

// Semi-transparent bloom at the edge of the spectral sprite sheets must
// fade away before the atlas clip. Keep the painted opaque detail intact.
void fragment() {
    float coverage = texture(TEXTURE, UV).a;
    COLOR.a *= smoothstep(0.21, 0.70, coverage);
}
