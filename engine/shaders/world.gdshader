shader_type spatial;
render_mode unshaded, fog_disabled;
#include "res://shaders/noise.gdshaderinc"
uniform int kind=1;
uniform int detail=6;
uniform vec3 hue:source_color=vec3(.5,.76,1.);
uniform vec3 direction;
uniform vec3 eye;
uniform float seed=0.;
uniform float phase=0.;
uniform float intensity=1.;
uniform bool ortho=false;
uniform bool has_ring=false;
varying vec3 local_pos;
void vertex(){
    local_pos=VERTEX;
}
void fragment(){
    vec3 n=normalize(local_pos);
    vec3 e=ortho?normalize(eye):normalize(eye-n);
    vec3 light=normalize(direction+vec3(.000001));
    float nl=dot(n,light);
    float nv=max(.0,dot(n,e));
    float fresnel=pow(max(0.,1.-nv),3.1);
    float rim=pow(max(0.,1.-nv),8.0);
    vec3 p=n+seed*vec3(2.81,3.27,5.12);
    vec3 color=vec3(0.);
    float diffuse=max(0.,nl);
    float day=smoothstep(-.14,.23,nl);
    float dusk=smoothstep(-.4,.3,nl);
    vec3 atmosphere=hue;
    if(kind==0){
        float turbulent=fbm(p*4.+phase*.01,detail);
        float lanes=fbm(p*26.+turbulent*7.,detail-1);
        float cells=noise3(n*160.+turbulent*2.);
        float filaments=pow(abs(lanes-.5)*2.,1.3);
        float spots=smoothstep(.60,.80,turbulent)*smoothstep(.51,.69,lanes);
        float surface=.52*turbulent+.37*lanes+.17*cells+.28*filaments;
        vec3 hot=mix(pow(hue,vec3(2.15))*.67,mix(hue,vec3(1.),.58),smoothstep(.33,.74,surface));
        color=hot*mix(.82,1.77,surface)*(.68+.42*nv)*(1.-.83*spots)+hue*.42*fresnel;
    } else {
        vec3 albedo=hue;
        vec3 spec=vec3(0.);
        vec3 emit=vec3(0.);
        float terrain=fbm(p*3.6,detail);
        float specular=pow(max(.0,dot(reflect(-light,n),e)),82.);
        float dayEdge=.03;
        if(kind==1){
            float rough=fbm(p*13.9+terrain*1.9,detail);
            float height=terrain*.74+rough*.26;
            float continents=smoothstep(.534,.548,height);
            vec3 shore=mix(vec3(.007,.22,.28),vec3(.22,.29,.145),smoothstep(.523,.555,height));
            vec3 hill=mix(vec3(.047,.154,.082),vec3(.43,.32,.197),smoothstep(.42,.7,rough));
            vec3 ocean=mix(hue*vec3(.12,.19,.24),shore,smoothstep(.447,.554,height));
            albedo=mix(ocean,mix(shore,hill,smoothstep(.535,.565,height)),continents);
            float snow=smoothstep(.82,.98,abs(n.z)+.19*(rough-.34));
            albedo=mix(albedo,vec3(.77,.84,.92),snow);
            vec3 wind=vec3(n.y,-n.x,.15)*(.23*terrain+.025*sin(phase));
            float clouds=fbm(p*6.5+3.*wind+1.82+vec3(0.,0.,phase*.003),detail);
            clouds=smoothstep(.47,.67,clouds+.045*(rough-.5));
            albedo=mix(albedo,vec3(.87,.93,1.),clouds*.97);
            albedo+=hue*pow(1.-nv,1.9)*.5;
            spec=vec3(.91,.88,.67)*specular*(1.-continents)*(1.-clouds);
            float cities=step(.84,noise3(n*340.))*step(.48,rough)*continents*(1.-clouds);
            emit=vec3(.9,.43,.095)*cities*(1.-day);
            atmosphere=vec3(.094,.43,1.);
        }else if(kind==2||kind==5){
            float swirl=fbm(p*7.,detail-1);
            float s=n.z+(.067*swirl+.03*terrain)*sin(n.z*13.+1.)+.02*noise3(p*12.);
            float bands=.5+.25*sin(36.*s)+.11*sin(88.*s)+.067*sin(132.*s)+.035*sin(287.*s);
            bands+=.42*(fbm(vec3(p.xy*5.,s*39.),detail)-.5);
            albedo=mix(pow(hue,vec3(1.42))*.48,mix(hue,vec3(1.),.61),smoothstep(.09,.93,bands));
            if(kind==2){
                float storm=length((n-vec3(.88,-.45,-.17))*vec3(3.8,4.,9.));
                albedo=mix(albedo,vec3(.63,.23,.093),.79*(1.-smoothstep(.53,.92,storm+.46*swirl)));
            }
            if(has_ring&&n.z*light.z<0.&&abs(light.z)>.002){
                float r=length(n.xy-light.xy*(n.z/light.z));
                float band=smoothstep(1.24,1.33,r)*(1.-smoothstep(2.34,2.49,r))*smoothstep(.022,.04,abs(r-1.99));
                diffuse*=1.-.63*band;
            }
            atmosphere=mix(hue,vec3(.35,.62,1.),.15);
        }else{
            float rocks=fbm(p*32.+terrain*4.,detail-1);
            float valley=fbm(p*8.+rocks,detail);
            float f=.27+.66*smoothstep(.29,.76,valley*.67+terrain*.33)+.48*(rocks-.5);
            albedo=mix(hue*.2,hue*1.15,clamp(f,.0,1.));
            diffuse=max(.0,nl+.26*(rocks-.5));
            atmosphere*=.12;dayEdge=.008;
        }
        vec3 night=vec3(.0016,.003,.0076)+albedo*.034;
        color=night+(albedo*(diffuse*1.42+dayEdge)+spec)*day+emit;
        color+=atmosphere*((.075+.37*dusk)*fresnel+(.12+.72*dusk)*rim);
        color+=vec3(.6,.24,.055)*smoothstep(.84,.98,dot(light,-e))*rim*.35;
    }
    ALBEDO=max(color,vec3(0.))*intensity;
}
