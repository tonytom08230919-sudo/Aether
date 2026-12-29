shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, fog_disabled;
uniform vec3 hue:source_color;
uniform float glow=1.0;
uniform float phase=0.;
uniform bool solar=true;
void fragment(){
    vec2 q=(UV-.5)*2.;
    float d=length(q);
    float r=d*(solar?7.:1.42);
    float a=atan(q.y,q.x+.000001);
    float sum=0.;
    vec3 c=hue;
    if(solar){
        float ray=.4+.21*sin(31.*a+phase)+.17*sin(71.*a-phase)+.12*sin(133.*a);
        float spikes=pow(abs(cos(2.*a+.09)),95.)*.55+pow(abs(cos(3.*a-.7)),65.)*.2;
        sum=(.070/(.075+pow(max(0.,r-.32),2.25))+.07*exp(-max(r-1.,0.)*3.8)+
            max(.0,ray)*exp(-max(0.,r-1.)*1.83)*.18+spikes*exp(-r*.8)*.15);
        sum*=(1.-smoothstep(.62,1.,d))*smoothstep(.97,1.02,r);
        c=mix(pow(hue,vec3(1.6)),hue,.6);
    }else{
        sum=.13*exp(-max(0.,r-1.)*17.)*(1.-smoothstep(.84,1.,d));
    }
    ALBEDO=c*sum*glow;
    ALPHA=1.;
}
