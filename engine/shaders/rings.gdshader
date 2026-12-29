shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, fog_disabled;
uniform vec3 hue:source_color;
uniform vec3 sun_dir;
uniform float intensity=1.;
void fragment(){
    vec2 q=(UV-.5)*2.;
    float r=length(q);
    if(r<.48||r>.985)discard;
    float bands=.46+.22*sin(r*65.)+.14*sin(r*213.)+.12*cos(r*703.)+.06*sin(r*1532.);
    float gap=smoothstep(.009,.015,abs(r-.78))*smoothstep(.002,.008,abs(r-.91));
    vec3 p=vec3(q.x,-q.y,0.)*2.55;
    float edge=smoothstep(.48,.56,r)*(1.-smoothstep(.9,.985,r));
    float shadow=mix(1.,.10,step(dot(sun_dir,p),0.)*(1.-smoothstep(.97,1.03,length(cross(sun_dir,p)))));
    ALBEDO=mix(hue,vec3(.8,.73,.62),.37)*shadow*(.34+.65*bands)*intensity;
    ALPHA=clamp((.25+bands)*gap*edge,.0,.92);
}
