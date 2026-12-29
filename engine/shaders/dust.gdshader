shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, fog_disabled;
varying vec4 appearance;
uniform float emission = 1.0;
uniform bool technical = false;
uniform float glow_amount = 1.0;
void vertex(){
    appearance = INSTANCE_CUSTOM;
}
void fragment(){
    vec2 p = UV * 2.0 - 1.0;
    float d = dot(p,p);
    bool hot = appearance.a > 0.5 && !technical;
    float core;
    float edge;
    if (hot) {
        core = exp(-d * 25.0);
        edge = (exp(-d * 4.4) - 0.01228) * 0.14 * glow_amount;
    } else {
        core = technical ? 1.0-smoothstep(.08,.75,d) : exp(-d*5.85);
        edge = 0.0;
    }
    vec3 c = appearance.rgb;
    float intensity = hot ? (0.77 + (appearance.w - 0.5) * 1.4) : 0.55 + appearance.w;
    if (technical) intensity = 1.0;
    ALBEDO = c * intensity * emission;
    ALPHA = clamp(core + edge, 0., 1.);
}
