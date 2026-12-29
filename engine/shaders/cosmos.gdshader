shader_type sky;
#include "res://shaders/noise.gdshaderinc"
uniform float luminance=1.0;
uniform float density=1.0;
uniform int octaves=6;
uniform bool top_down=false;
uniform float aspect=1.7778;
uniform int atmosphere=0;
vec3 jewels(vec3 dir){
    vec3 p=dir*23.8;
    vec3 id=floor(p);
    vec3 h=hash33(id);
    vec3 offset=fract(p)-.5-(h-.5)*.68;
    float d=length(offset);
    float scatter=exp(-32.*d)*.095+exp(-d*d*1900.)*.28;
    float centre=exp(-d*d*13900.)*4.6;
    float flare=pow(max(0.,1.-abs(offset.x*offset.y)*8600.),12.)*exp(-d*44.);
    return mix(vec3(.44,.78,1.),vec3(1.,.73,.42),h.x)*(scatter+centre+.26*flare)*step(.40,h.z)*(.28+h.y);
}
vec3 dots(vec3 dir,float scale,float ratio,float power){
    vec3 p=dir*scale;
    vec3 id=floor(p);
    vec3 h=hash33(id);
    vec3 offset=fract(p)-.5-(h-.5)*.68;
    float d=length(offset);
    float m=hash31(id+91.65);
    float radius=.032+.023*h.x;
    float brightness=exp(-d*d/(radius*radius))+.03*exp(-92.*d*d);
    return mix(vec3(.49,.72,1.),vec3(1.,.81,.63),h.z)*power*brightness*step(1.-ratio,m)*(.1+pow(h.y,4.)*2.);
}
void sky(){
    vec3 d=EYEDIR;
    if(top_down){
        vec2 uv=(SCREEN_UV-.5)*vec2(aspect,-1.)*.82;
        d=normalize(vec3(uv.x+.18,.772+.64*uv.y,-.636+.77*uv.y));
    }
    vec3 plane=normalize(vec3(.47,.47,.81));
    float lat=dot(d,plane);
    vec3 col=vec3(.0011,.0021,.0055)*(.72+.42*max(0.,d.z+.5));
    float fog1=fbm(d*3.7+51.,octaves);
    float fog2=fbm(d*9.8-29.+(fog1-.5)*4.5,octaves);
    float band=lat+.11*(fog2-.5);
    float roll=exp(-abs(band)*7.2);
    float clouds=smoothstep(.28,.82,fog2*.72+fog1*.35);
    float lane=smoothstep(.018,.094,abs(band+.036*(fog1-.4)));
    vec3 tone=mix(vec3(.018,.052,.10),vec3(.083,.045,.096),smoothstep(-.62,.43,d.x));
    col+=tone*(roll*clouds*(.18+lane*.38)+fog1*fog2*.03);
    col+=vec3(.035,.08,.13)*pow(max(fog1-.26,0.)*1.6,3.)*.14;
    col+=vec3(.038,.035,.042)*pow(max(fog2-.16,0.),2.)*roll*lane;
    if(atmosphere>0){
        vec2 plane_uv=(SCREEN_UV-.5)*vec2(aspect,1.);
        float vignette=exp(-dot(plane_uv,plane_uv)*1.06);
        float dust=fbm(d*17.+vec3(2.,-10.,7.)+fog2*3.,octaves);
        float filament=smoothstep(.20,.88,fog2*.68+.43*dust);
        float river=pow(clamp(1.-abs(lat-.22+.20*(fog1-.48)+.055*(dust-.50))*2.3,0.,1.),3.);
        float edge=pow(clamp(1.-abs(band-.19+.08*fog2)*3.8,0.,1.),4.);
        vec3 cool=atmosphere==1?vec3(.013,.165,.215):atmosphere==2?vec3(.055,.045,.195):vec3(.06,.108,.17);
        vec3 warm=atmosphere==1?vec3(.036,.048,.165):atmosphere==2?vec3(.32,.055,.12):vec3(.33,.097,.027);
        vec3 mist=mix(cool,warm,smoothstep(-.58,.42,d.x+.33*(fog2-.52)));
        col=(.36*col+vec3(.0015,.003,.008)+mist*(.035+river*.7)*filament*filament
            +mix(mist,vec3(.18,.16,.12),.29)*edge*pow(dust,3.))*(.41+.64*vignette);
        if(atmosphere==4)col=vec3(.00018,.00032,.00068);
        col+=jewels(d-4.6)*density;
    }
    col+=density*(dots(d,71.,.19,1.3)+dots(d+9.2,121.,.31,1.04)+dots(d-7.,215.,.44,.58)
               +dots(d+3.15,388.,.58,.31)*(.6+2.4*roll*clouds));
    COLOR=col*luminance;
}
