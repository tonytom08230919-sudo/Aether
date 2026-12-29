shader_type spatial;
render_mode blend_add, unshaded, depth_draw_never, cull_disabled, fog_disabled, shadows_disabled;
// Four packed vectors encode a segment and the directions of its neighbours.
// Evaluate the join in screen space so width is independent of projection.
uniform float logical_height = 940.;
uniform float line_width = 1.;
uniform float strength = 1.;
uniform float halo = 1.;
uniform float fade = 0.75;
uniform vec3 low_color = vec3(0.15,0.25,0.8);
uniform vec3 mid_color = vec3(0.1,0.7,0.9);
uniform vec3 high_color = vec3(1.0,0.5,0.1);
uniform bool gradient = true;
uniform bool stipple = false;
uniform bool additive = true;
varying vec3 pigment;
varying vec2 profile;
varying float age;
varying float pulse;
varying float exposed;
vec2 line_direction(vec4 clip, vec4 offset, vec2 viewport) {
    vec2 dir = (offset.xy * clip.w - clip.xy * offset.w) * viewport;
    return dir * inversesqrt(max(dot(dir,dir),1.e-22));
}
void vertex() {
    vec3 line = MODEL_MATRIX[1].xyz;
    vec3 a = MODEL_MATRIX[3].xyz;
    float t = UV.x;
    vec4 clip = PROJECTION_MATRIX * VIEW_MATRIX * vec4(a + t*line,1.);
    mat4 vp = PROJECTION_MATRIX * VIEW_MATRIX;
    vec2 forward = line_direction(clip,vp*vec4(line,0.),VIEWPORT_SIZE);
    vec2 prev = line_direction(clip,vp*vec4(mix(MODEL_MATRIX[0].xyz,MODEL_MATRIX[2].xyz,t),0.),VIEWPORT_SIZE);
    vec2 join = forward + prev;
    join = dot(join,join) > 0.02 ? normalize(join) : forward;
    vec2 ortho = vec2(-join.y,join.x) / max(.32,dot(join,forward));
    float px = VIEWPORT_SIZE.y / logical_height;
    float radius = .5 * line_width * px;
    float support = max(.60,radius) * (1.+min(1.,halo)*6.) + 1.2;
    float side = UV.y*2.-1.;
    clip.xy += (side*support)*ortho*(2./VIEWPORT_SIZE)*clip.w;
    POSITION = clip;
    profile = vec2(side * support, max(.58,radius));
    exposed = min(1., radius/.58);
    age = mix(INSTANCE_CUSTOM.x,INSTANCE_CUSTOM.y,t);
    float f = clamp(mix(INSTANCE_CUSTOM.z,INSTANCE_CUSTOM.w,t),0.,1.);
    vec3 tint = f<.5 ? mix(low_color,mid_color,f*2.) : mix(mid_color,high_color,f*2.-1.);
    pigment = gradient ? tint : COLOR.rgb;
    pulse = age * 80.;
}
void fragment(){
    float d = abs(profile.x);
    float r = profile.y;
    float width = max(.42, fwidth(profile.x)*.56);
    float core = 1. - smoothstep(max(.0,r-width),r+width,d);
    float x = d/r;
    float aura = halo * (.17*exp(-.27*x*x)+.037*exp(-.054*x*x));
    float cover = (core + aura) * exposed;
    float trail = mix(1.,.015+age*(.33+.655*age),fade);
    float dots = 1.;
    if(stipple) dots = .12 + .88*smoothstep(.58,.94,cos(6.2831853*pulse));
    vec3 col = pigment + (1.-pigment)*(.095*core*core);
    float intensity = cover*strength*trail*dots;
    ALBEDO = col*(additive ? intensity : max(1.,intensity));
    ALPHA = additive ? 1. : min(intensity,1.);
}
