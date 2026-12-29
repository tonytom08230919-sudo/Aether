namespace Aether.Physics;

public sealed record Plate(string Id,string Title,string Note,string Try,string Physics,bool Planar,double Exposure);
public static partial class Presets
{
    public static readonly Plate[] Plates=[
        new("bloom","日冕花","让椭圆缓慢转动，沿近心点的方向织出一圈花瓣。",
            "先看距离着色。回到起点，只把 p 从 2.09 改为 2，再观察轨迹是否闭合。",
            "幂律进动   ·   5 条试验轨道",true,107.95),
        new("silk","潮汐纱","一束粒子从相邻轨道出发。内侧走得快，薄纱逐渐展开。",
            "调短留存时间，观察丝带的前缘。按 3 转到空间视角，旋转看两束轨迹的夹角。",
            "差速绕转   ·   112 颗测试粒子",false,11.65),
        new("lace","共转花结","跟随参照星转动，23 条偏心率不同的椭圆轨道织成花结。",
            "在光影中调亮「粒子光点」，找出轨迹的末端。切回探索，换成主星系看同一批椭圆。",
            "共转参考系   ·   23 条椭圆",true,43.98),
        new("orbits","琉璃天球","不同倾角的椭圆环绕同一焦点，换个视角就能看见层次。",
            "打开缓慢环绕。试着把线宽拉细，比较柔光与叠色两种交叉效果。",
            "空间椭圆   ·   72 个轨道面",false,6.28),
        new("encounter","双星潮","两颗恒星擦肩而过，星盘中的尘埃被引力拉成两条潮汐臂。",
            "沿时间线回到近遇前，比较恒星和粒子的运动。每个圆点都有独立的位置和速度。",
            "双星近遇   ·   16,000 颗测试粒子",false,10.83),
        new("rings","薄暮之环","从环面上方望向巨行星，背光处可以看见行星在环上投下的阴影。",
            "用右键缓慢绕行。按 H 隐藏界面，试试手机壁纸构图，日夜交界线随视角变化。",
            "主星照明   ·   行星与卫星",false,1.15)
    ];
    public static Experiment Art(string id,bool expose=true,CancellationToken token=default)
    {
        var plate=Plates.Single(s=>s.Id==id);
        var w=new World{Planar=plate.Planar,Contact=Contact.Ignore,SampleEvery=8,Dt=1d/512,Limit=48000,Seed=842};
        var a=new ArtStyle{Enabled=true,Fade=.1,Sky=1,Stars=.45};
        var v=new ViewSettings{Ortho=plate.Planar,Art=a,ShowLabels=false,ShowPrediction=false,ShowPeri=false,
            ShowImpacts=false,TrailTime=0,TrackAlpha=.65,TrackWidth=1.05,Glow=1.35,Brightness=.54,Selected=2,Frame=5};
        double span=4,speed=.48;
        var sun=Put(w,Kind.Star,"曜",1,default,default,.042);
        Body Dust(int i,V pos,V vel,string color,double size=.003){
            var b=Put(w,Kind.Probe,"光点 "+(i+1),1e-18,pos,vel,size);
            b.Color=color;return b;
        }
        // Use the conserved specific energy at both turning radii to find
        // the initial tangential speed, including for non-Newtonian p.
        double Launch(double r,double far)=>Math.Sqrt(2*(w.Law.Potential(far)-w.Law.Potential(r))/(1-r*r/(far*far)));
        switch(id){
            case "bloom":{
                w.Dt=1d/1024;w.Law.P=2.09;
                sun.Size=.041/sun.Radius;sun.Color="ffd18d";
                for(int i=-2;i<=2;i++){
                    double r=.31*(1+i*.0065),far=1.58*(1+i*.0065);
                    var axis=V.I.Rotate(V.K,i*.015);
                    Dust(i+2,axis*r,V.K.Cross(axis)*Launch(r,far),"ffd490",.004);
                }
                a.Palette=1;a.Gain=1.10;a.Sky=3;a.Fade=.14;
                v.ColorBy=5;v.TrackWidth=.85;v.TrackAlpha=.39;v.Glow=1.45;v.Brightness=.39;
                speed=3.6;span=3.94;break;
            }
            case "silk":{
                const int n=56;
                sun.Color="dbf5ff";
                for(int i=0;i<n*2;i++){
                    double u=(i%n)/(n-1d);
                    double phase=i<n?-.35:.48+Math.PI;
                    double r=.69+.92*u;
                    var axis=V.I.Rotate(V.K,phase+.24*Math.Sin(u*3));
                    var normal=V.K.Rotate(axis,(i<n?.26:-.43)+.33*Math.Cos(u*Math.PI));
                    var tangent=normal.Cross(axis);
                    Dust(i,axis*r,tangent*((1.015+.10*Math.Sin(u*4+.5))/Math.Sqrt(r)),
                        i<n?"64e5f4":"ff9863",.005);
                }
                v.TrailTime=4.6;v.TrackWidth=1.03;v.TrackAlpha=.54;v.Glow=1.8;
                v.Yaw=-.3;v.Elevation=.6;v.Brightness=.53;
                a.Fade=.94;a.Sky=2;a.Stars=.65;span=3.85;speed=.38;break;
            }
            case "lace":{
                w.Dt=1d/1024;w.SampleEvery=14;
                sun.Color="d4d7ff";sun.Size=.032/sun.Radius;
                Dust(0,V.I,V.J,"ffd88f",.012).Name="转轴参照";
                for(int i=0;i<23;i++){
                    double u=i/22d;
                    double major=Math.Pow(7d/19,2d/3),ecc=.39+.30*u;
                    double r=major*(1-ecc);
                    var axis=V.I.Rotate(V.K,.04*(u-.5));
                    Dust(1+i,axis*r,V.K.Cross(axis)*Math.Sqrt((1+ecc)/r),"ffc6dc");
                }
                v.Frame=3;v.ColorBy=5;v.TrackWidth=.68;v.TrackAlpha=.27;v.Glow=1.22;
                a.Palette=3;a.Sky=2;a.Gain=1.43;a.Light=.78;a.ParticleLight=expose?0:1;
                v.Brightness=.31;span=2.10;speed=1.35;break;
            }
            case "orbits":{
                w.SampleEvery=4;
                sun.Color="ffe1bc";
                for(int i=0;i<72;i++){
                    double phase=Math.Tau*i/72;
                    double ecc=.47;
                    var axis=V.I.Rotate(V.K,phase);
                    var normal=V.K.Rotate(axis,.93+.3*Math.Sin(phase*3));
                    Dust(i,axis*(1-ecc),normal.Cross(axis)*Math.Sqrt((1+ecc)/(1-ecc)),"9cddff",.006);
                }
                a.Palette=2;a.Sky=1;a.Fade=.48;v.ColorBy=1;v.TrailTime=Math.Tau;
                v.TrackWidth=.93;v.TrackAlpha=.54;v.Glow=1.67;v.Elevation=.45;v.Yaw=.46;
                v.AutoOrbit=true;a.OrbitRate=.094;span=3.28;speed=.36;break;
            }
            case "encounter":{
                w.Dt=1d/256;w.SampleEvery=16;
                w.Law.Soft=.026;
                double initial=3.65,mu=.44,rp=.68;
                double speedAtStart=Launch(initial,rp);
                sun.R=new(-initial*mu,0);sun.Mass=1-mu;sun.U=new(0,-speedAtStart*mu);sun.Color="ffc48a";sun.Size=.066/sun.Radius;
                var other=Put(w,Kind.Star,"镜",mu,new(initial*(1-mu),0),new(0,speedAtStart*(1-mu)),.056);
                other.Color="a9ecff";
                var rng=new Random(w.Seed);
                for(int i=0;i<16000;i++){
                    var center=i%2==0?sun:other;
                    double r=.17+.57*Math.Sqrt(rng.NextDouble()),angle=Math.Tau*rng.NextDouble();
                    var axis=V.I.Rotate(V.K,angle);
                    var tangent=V.K.Cross(axis);
                    double tilt=(i%2==0?.16:-.32)+.058*(rng.NextDouble()-.5);
                    double circular=r*Math.Sqrt(center.Mass/Math.Pow(r*r+w.Law.Soft*w.Law.Soft,1.5));
                    Dust(i,center.R+axis.Rotate(V.I,tilt)*r,center.U+tangent.Rotate(V.I,tilt)*circular,
                        i%2==0?(i%7==0?"fff2d8":"ff9654"):(i%5==1?"a6ecff":"4abff1"),.0016);
                }
                a.Sky=2;a.Stars=.61;a.ParticleLight=1.5;v.Brightness=.5;v.ShowTracks=false;v.Glow=2.2;
                v.Elevation=.97;v.Yaw=.31;span=4.73;speed=.15;break;
            }
            case "rings":{
                sun.Color="ffb878";
                var planet=Planet(w,"暮环",Kind.Gas,.0015,1.65,2.45,.21,.235);
                planet.Rings=true;planet.Color="e6ad7a";planet.Tilt=.48;planet.AxisAzimuth=1.72;
                for(int i=0;i<3;i++){
                    double orbit=.42+i*.12;
                    var axis=V.I.Rotate(V.K,-.68+2*i);
                    Put(w,i==2?Kind.Ice:Kind.Moon,"月 "+(i+1),2e-8,planet.R+axis*orbit,
                        planet.U+V.K.Cross(axis)*Math.Sqrt(planet.Mass/orbit),.012+i*.004);
                }
                v.ShowTracks=false;v.Follow=planet.Id;v.Yaw=-.75;v.Elevation=.02;
                v.Brightness=1.04;a.Sky=3;a.OrbitRate=.044;v.AutoOrbit=true;span=1.19;speed=.025;break;
            }
        }
        w.ShiftToCenter();
        v.Span=v.PlaneSpan=span;
        var e=Experiment.Create(w,plate.Title,"art-"+id,span);
        e.View=v;e.Speed=speed;
        e.Now.Title=plate.Title+" · 原始轨道";
        e.Now.Every=id=="encounter"?5:id=="bloom"?1:.25;
        if(expose){
            int steps=(int)Math.Round(plate.Exposure/w.Dt);
            for(int i=0;i<steps;i++){
                if((i&63)==0)token.ThrowIfCancellationRequested();
                e.Advance();
            }
        }
        e.Validate();
        return e;
    }
}
