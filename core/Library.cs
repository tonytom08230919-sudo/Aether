namespace Aether.Physics;

public static partial class Presets
{
    public static readonly (string Id,string Label,string Detail)[] Library=[
        ("haven","晞海星系","从一颗恒星、海洋行星和带环巨行星开始。试着改变初速度或选择一颗天体跟随。"),
        ("precession","四宇宙 · 引力指数","从同一近心点同步出发。只改变 p，观察四条轨迹的近心方向如何转动。"),
        ("impact","相遇与合并","两颗原行星在恒星旁相遇。合并后回到接近时刻，只改一次横向速度，让它们擦肩而过。"),
        ("ellipse","开普勒椭圆","牛顿二体的椭圆轨道。比较近心和远心速度，检查面积速度与周期。"),
        ("launch","初速度与逃逸","调整第二颗天体的切向速度。相对圆速度为 1，逃逸速度为 √2。"),
        ("binary","双星绕转","两颗相近质量的恒星围绕共同质心转动。比较质心系与恒星系。"),
        ("eight","三体 · 八字轨道","三个等质量点按经典八字初值出发。提高步长或扰动一颗星，观察轨迹改变。"),
        ("triangle","三体 · 等边构型","等边三角形是精确旋转解。等质量情形对扰动敏感，长期偏离也可能来自舍入。"),
        ("lagrange","拉格朗日点","在共转参考系观察五个测试体。L1–L3 附近的微小偏离会增长，L4、L5 可比较。"),
        ("slingshot","引力弹弓","探测器接近运动的巨行星。比较主星系和行星系中的速度变化。"),
        ("resonance","轨道共振","两颗小质量行星的初始周期比接近 2:1。观察会合位置，周期比本身不能证明共振。"),
        ("solar","太阳系 · 示意","八颗行星使用代表性质量与轨道尺度，起始相位和速度为简化初值，不对应实时星历。"),
        ("chaos","混沌 · 初值敏感性","毕达哥拉斯三体的四组微小位置扰动。近遇时须减小步长，比较分离与数值误差。"),
        ("belt","星尘环","一颗恒星与巨行星影响一群不施加反作用力的测试粒子。轨迹颜色可映射物理量。"),
        ("random","随机行星系","固定种子可复原质量、相位与轨道倾角。每次改变种子可得到新的星系。"),
        ("blank","空白宇宙","先放一颗恒星，再拖动行星设置初速度。可在放置前预览它将经过的轨道。")
    ];
    public static string Description(string id)=>Library.FirstOrDefault(x=>x.Id==id).Detail??"自由探索";
    public static Experiment Cluster(int members=768,int seed=42,bool planar=false)
    {
        members=Math.Clamp(members,8,6000);
        // Equal total mass, denser individual cores for small populations.
        // Choose once at creation. Never vary h with frame time or load.
        int frequency=members<=128?2048:members<=512?1024:512;
        var w=new World{Contact=Contact.Ignore,Planar=planar,Tree=true,Quadrupole=true,Dt=1d/frequency,
            SampleEvery=frequency/64,Seed=seed};
        w.Law.Soft=.018;
        var random=new Random(seed);
        string[] colors=["ffd298","8bceff","bbcdf4","fff2df","ffa574"];
        for(int i=0;i<members;i++){
            double angle=random.NextDouble()*Math.Tau;
            double r=.035+1.8*Math.Pow(random.NextDouble(),.68);
            var axis=new V(Math.Cos(angle),Math.Sin(angle),0);
            var drift=V.K.Cross(axis)*(.54*Math.Sqrt(r))*(.88+.18*random.NextDouble());
            var p=axis*r+(planar?V.Zero:V.K*((random.NextDouble()-.5)*(.12+.14*r)));
            var v=drift+axis*((random.NextDouble()-.5)*.11)+(planar?V.Zero:V.K*((random.NextDouble()-.5)*.13));
            var m=(.15+1.7*random.NextDouble())/members;
            var body=Put(w,Kind.Star,"星团 "+(i+1),m,p,v,.0016+.0047*Math.Pow(random.NextDouble(),3),.00015);
            body.Color=colors[i%colors.Length];
        }
        w.ShiftToCenter();
        var e=Experiment.Create(w,"自引力星团","cluster",4.7);
        e.View.ShowPrediction=e.View.ShowLabels=e.View.ShowTracks=e.View.ShowPeri=false;
        e.Speed=.16;return e;
    }
    private static Body Put(World w,Kind kind,string name,double m,V r,V u,double size=0,double radius=0)
    {
        var b=NewBody(kind,name);b.Mass=m;b.R=r;b.U=u;
        if(radius>0)b.Radius=radius;
        if(size>0)b.Size=size/b.Radius;
        return w.Add(b);
    }
    private static Body Planet(World w,string name,Kind kind,double mass,double a,double phase,double inc,double size,double speed=1)
    {
        var (s,c)=Math.SinCos(phase);
        var r=new V(c,s).Rotate(V.I,inc)*a;
        var v=new V(-s,c).Rotate(V.I,inc)*Math.Sqrt((w.Bodies[0].Mass+mass)/a)*speed;
        return Put(w,kind,name,mass,r,v,size);
    }
    public static Experiment Make(string id,bool planar=false,int seed=42,int particles=1024)
    {
        if(id=="cluster")return Cluster(particles,seed,planar);
        var w=new World{Planar=planar,Seed=seed};
        double span=3.65,rate=.25;
        var rng=new Random(seed);
        var preset=Library.FirstOrDefault(l=>l.Id==id);
        string title=preset.Label??"新宇宙";
        switch(id){
            case "blank":break;
            case "impact":
                w.Dt=1d/1024;w.SampleEvery=3;w.Contact=Contact.Merge;
                Put(w,Kind.Star,"曦光",.24,new(-.95,0),default,.092,.092);
                Put(w,Kind.Ocean,"蓝屿",.00065,new(0,-.60),new(.06,.82),.083,.083);
                Put(w,Kind.Rock,"赤砂",.00034,new(.09,.60),new(-.12,-.79),.069,.069).Color="f29862";
                if(!planar)foreach(var b in w.Bodies){b.R=b.R.Rotate(V.I,.24);b.U=b.U.Rotate(V.I,.24);}
                span=2.53;rate=.18;break;
            case "precession":
                w=Binary(2,planar);span=2.94;rate=1.5;w.Dt=1.0/1024;w.SampleEvery=25;break;
            case "launch":
                w=Binary(2,planar);w.Bodies[1].U=new(0,1+w.Bodies[0].U.Y);span=3.0;break;
            case "ellipse":
                w=Binary(2,planar);w.Bodies[1].U=new(0,Math.Sqrt(1.38)+w.Bodies[0].U.Y);span=5.35;break;
            case "binary":
                Put(w,Kind.Star,"琥珀",0.55,new(-0.45,0),new(0,-0.45),.115);
                Put(w,Kind.Star,"青白",0.45,new(0.55,0),new(0,.55),.087).Color="a2d9ff";
                span=2.3;break;
            case "eight":
                var x=new V(0.97000436,-0.24308753);var u=new V(.466203685,.43236573);
                Put(w,Kind.Star,"织女",1,x,u,.058).Color="89cbff";
                Put(w,Kind.Star,"天河",1,-x,u,.058);
                Put(w,Kind.Star,"河鼓",1,default,-2*u,.058).Color="d7a9ff";w.Dt=1.0/2048;span=2.9;break;
            case "triangle":
                for(int i=0;i<3;i++){
                    var r=V.I.Rotate(V.K,i*Math.Tau/3);
                    Put(w,Kind.Star,"恒星 "+(i+1),1,r,V.K.Cross(r)/Math.Pow(3,.25),.08).Color=new[]{"ffc87b","78d8ff","dcacff"}[i];
                }
                break;
            case "lagrange":
                const double mu=0.01;
                Put(w,Kind.Star,"曦光",1-mu,new(-mu,0),new(0,-mu),.06);
                Put(w,Kind.Gas,"望舒",mu,new(1-mu,0),new(0,1-mu),.046).Rings=false;
                double Root(double l,double h){
                    for(int k=0;k<80;k++){
                        double t=(l+h)/2,a=t+mu,b=t-1+mu;
                        double f=t-(1-mu)*a/Math.Pow(Math.Abs(a),3)-mu*b/Math.Pow(Math.Abs(b),3);
                        if(f>0)h=t;else l=t;
                    }
                    return (h+l)/2;
                }
                var locations=new V[]{new(Root(-mu,1-mu),0),new(Root(1-mu,2),0),new(Root(-2,-mu),0),
                        new(.5-mu,Math.Sqrt(3)/2),new(.5-mu,-Math.Sqrt(3)/2)};
                for(int i=0;i<5;i++)Put(w,Kind.Probe,"L"+(i+1),1e-15,locations[i],V.K.Cross(locations[i]),.012);
                span=3.15;break;
            case "slingshot":
                Put(w,Kind.Star,"母星",1,default,default,.09);
                Planet(w,"巨行星",Kind.Gas,.03,1,0,0,.042);
                Put(w,Kind.Probe,"探测器",1e-14,new(1.28,-.55),new(-.55,2.1),.012);
                w.Dt=1.0/8192;rate=.075;break;
            case "resonance":
                Put(w,Kind.Star,"母星",1,default,default,.1);
                Planet(w,"内行星",Kind.Ocean,.0001,1,0,0,.04);
                Planet(w,"外行星",Kind.Rock,.00012,Math.Pow(2,2.0/3),Math.PI,0,.05);span=4.4;break;
            case "chaos":
                Put(w,Kind.Star,"A",3,new(1,3),default,.08);
                Put(w,Kind.Star,"B",4,new(-2,-1),default,.09).Color="83c9ff";
                Put(w,Kind.Star,"C",5,new(1,-1),default,.10).Color="ffc0c4";
                span=8;w.Dt=1.0/4096;break;
            case "solar":
                Put(w,Kind.Star,"太阳",1,default,default,.44,.00465);
                double[] radii=[.387,.723,1,1.524,5.203,9.537,19.19,30.07];
                double[] masses=[1.66e-7,2.45e-6,3.003e-6,3.23e-7,9.548e-4,2.859e-4,4.366e-5,5.15e-5];
                double[] km=[2439.7,6051.8,6371,3389.5,69911,58232,25362,24622];
                string[] names=["水星","金星","地球","火星","木星","土星","天王星","海王星"];
                Kind[] types=[Kind.Moon,Kind.Rock,Kind.Ocean,Kind.Rock,Kind.Gas,Kind.Gas,Kind.Ice,Kind.Ocean];
                for(int i=0;i<8;i++){
                    var b=Planet(w,names[i],types[i],masses[i],radii[i],i*2.6,planar?0:i%3*.024,.1);
                    b.Radius=km[i]/149597870.7;b.Size=(i<4?.06:.27)/b.Radius;b.Rings=i==5;
                }
                span=72;rate=2;w.Dt=1.0/2048;break;
            case "random":
                Put(w,Kind.Star,"恒星",1,default,default,.13);
                for(int i=0;i<7;i++){
                    var k=(Kind)rng.Next(1,6);var m=NewBody(k).Mass;
                    Planet(w,$"行星 {i+1}",k,m* (.5+rng.NextDouble()),.55*Math.Pow(1.48,i),rng.NextDouble()*Math.Tau,
                        planar?0:(rng.NextDouble()-.5)*.32,.035+rng.NextDouble()*.09,.92+.14*rng.NextDouble());
                }
                span=14;break;
            case "belt":
                Put(w,Kind.Star,"曦光",1,default,default,.115);
                Planet(w,"牧星",Kind.Gas,.004,1.7,.2,0,.085);
                for(int i=0;i<Math.Clamp(particles,1,60000);i++){
                    var b=Planet(w,"尘埃 "+(i+1),Kind.Probe,1e-18,.55+.85*rng.NextDouble(),Math.Tau*rng.NextDouble(),
                        planar?0:.065*(rng.NextDouble()-.5),.002);
                    b.Color=i%2==0?"a7d9ff":"ffe6c9";
                }
                span=4.2;rate=.15;w.Dt=1.0/256;w.SampleEvery=4;break;
            default:
                Put(w,Kind.Star,"曦光",1,default,default,.165);
                Planet(w,"沧澜",Kind.Ocean,0.0003,1.02,-1.08,.09,.152);
                Planet(w,"云冕",Kind.Gas,.0019,1.68,2.54,.10,.169,.978).Tilt=.39;
                Planet(w,"赤砾",Kind.Rock,.00001,.57,.82,-.10,.046);
                Planet(w,"霜屿",Kind.Ice,.00007,2.21,.51,.06,.086);
                span=4.35;rate=.10;w.Dt=1.0/1024;
                break;
        }
        w.ShiftToCenter();
        var s=Experiment.Create(w,title,id,span);s.Speed=rate;
        if(id=="belt"){
            s.View.TrackAlpha=.29;s.View.TrackWidth=.82;s.View.TrailTime=1.2;
            s.View.ShowPrediction=false;s.View.ShowPeri=false;
        }
        if(id is "precession" or "chaos"){
            s.Compare(id=="chaos"?[2,2,2,2]:null,id=="chaos"?1e-7:0);
            s.Branches.Clear();s.View.TrailTime=850;
        }
        if(id=="solar")s.Units.Real=true;
        if(id=="impact"){
            s.View.ShowPrediction=false;s.View.TrueSize=true;
            s.View.Center=s.View.PlaneCenter=new(.53,0);s.View.Selected=3;
            s.View.Yaw=-.12;s.View.Elevation=.86;
            s.Now.Title="原轨道 · 合并实验";
        }
        if(id=="lagrange")s.View.Frame=3;
        return s;
    }
}
