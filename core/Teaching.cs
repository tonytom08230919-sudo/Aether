using System.Text.Json.Serialization;
namespace Aether.Physics;

public static partial class Laboratory
{
    public static Experiment Create(string id,int choice=0,bool planar=true,bool prepared=false)
    {
        var card=Card(id);
        if(choice<0||choice>=card.Values.Length)throw new ArgumentException("请选择一个实验参数。");
        double p=card.Values[choice];
        var e=Presets.Make(card.IsLaw?"launch":id,planar);
        var w=e.Main;var a=w.Bodies[0];var b=w.Bodies[1];
        double end=0,span=e.View.PlaneSpan;
        double h=1d/1024;
        void Relative(V r,V u){a.R=-b.Mass*r;b.R=a.Mass*r;a.U=-b.Mass*u;b.U=a.Mass*u;}
        void StandardPair(){
            Relative(V.I,V.J*Math.Sqrt(1.05));
            span=3.35;w.Dt=h;
            w.SampleEvery=5;
            if(id=="formula")w.Law.R0=p;
            w.RestartSegment();
            e.Compare([2,2]);e.Active=1;e.Branches.Clear();
            if(id=="brush")e.Main.Law.CurveDomain=2;
            if(prepared)SetExample(e.Main.Law,card,p);
        }
        switch(id){
            case "ellipse":
                const double major=1.5;
                Relative(V.I*(major*(1-p)),V.J*Math.Sqrt((1+p)/(major*(1-p))));
                end=Math.Tau*Math.Pow(major,1.5);h=end/65536;
                span=4.25;e.View.Frame=1;e.View.Center=e.View.PlaneCenter=-V.I*(major*p);
                break;
            case "launch":
                Relative(V.I,V.J*p);end=3.5;h=1d/2048;span=choice switch{0=>3.35,1=>3.85,_=>5.7};
                e.View.Frame=1;e.View.Center=e.View.PlaneCenter=choice switch{0=>new(.08,.30),1=>new(-.1,.8),_=>new(0,1.68)};break;
            case "binary":
                a.Mass=1-p;b.Mass=p;Relative(V.I,V.J);
                end=Math.Tau;h=end/16384;e.View.ShowGrid=true;span=2.75;break;
            case "eight":
                a.R+=V.I*p;end=6.32591398;h=end/32768;span=3.15;e.View.Frame=5;break;
            case "triangle":
                a.R+=V.I*p;end=Math.Tau*Math.Pow(3,.25);h=end/16384;span=3.3;break;
            case "lagrange":
                foreach(int i in new[]{2,5}){
                    w.Bodies[i].R+=V.I*p;
                    w.Bodies[i].U+=V.J*p;
                }
                // Stop before even the largest offset passes close to the secondary.
                end=1.625;h=1d/4096;span=3.45;
                e.View.Selected=3;e.View.Frame=3;break;
            case "slingshot":
                var probe=w.Bodies[2];
                a.R=a.U=V.Zero;b.Mass=.02;b.R=V.I;b.U=V.J*Math.Sqrt(1.02);
                probe.R=new(p,.15);probe.U=-V.I;
                b.Size=.017/b.Radius;probe.Size=.009/probe.Radius;
                probe.Color="65e7ec";b.Color="efa971";b.Rings=false;
                w.ShiftToCenter();
                end=.4;h=end/16384;e.View.Frame=1;e.View.Selected=3;
                e.View.Center=e.View.PlaneCenter=new(choice switch{0=>.945,1=>.98,_=>1.045},.197);
                span=choice==1?.7:.89;break;
            case "resonance":
                // Circular exterior perturber, eccentric massless interior orbit.
                const double ecc=.12;
                var outer=w.Bodies[2];outer.Mass=.003;
                double distance=Math.Cbrt((1+outer.Mass)*p*p);
                a.R=a.U=V.Zero;b.Mode=Gravity.Passive;
                b.Name="内侧测试体";b.R=V.I*(1-ecc);b.U=V.J*Math.Sqrt((1+ecc)/(1-ecc));
                outer.R=V.I*distance;outer.U=V.J*Math.Sqrt((1+outer.Mass)/distance);
                w.ShiftToCenter();
                end=256;h=1d/2048;span=5.65;e.View.Frame=1;e.View.TrailTime=13;
                break;
            case "solar":
                var earth=w.Bodies[3];
                earth.R=a.R+(earth.R-a.R)*p;earth.U=a.U+(earth.U-a.U)/Math.Sqrt(p);
                w.ShiftToCenter();
                end=Math.Tau;h=end/32768;span=16.5;e.View.Frame=1;e.View.Selected=4;break;
            case "chaos":
                // Keep the observation before the first extremely close passage.
                // The preset has already created four groups. Start anew from A.
                e.Compare([2,2,2,2],p);e.Active=1;
                end=1.875;h=1d/131072;span=7.5;
                e.View.PlaneCenter=e.View.Center=new(-.35,1);break;
            case "precession":
                e.Worlds[1].Law.P=p;e.Active=1;
                end=70;span=3.25;break;
            case "formula":StandardPair();end=7;break;
            case "brush":StandardPair();end=3;break;
            case "damping":StandardPair();end=4;break;
            default:throw new ArgumentException("未知实验。");
        }
        long count=(long)Math.Round(end/h);
        foreach(var g in e.Worlds){
            g.Dt=h;g.SampleEvery=(int)Math.Max(2,count/1350);g.RestartSegment();
        }
        e.Title=card.Title;e.Scenario=id;e.Branches.Clear();e.NextLine=2;
        e.Now=Timeline.From(e.Worlds,card.Title+" · "+card.Choices[choice]);
        e.Speed=end/8;
        e.View.Span=e.View.PlaneSpan=span;
        e.View.ShowPrediction=e.View.LatestOrbit=false;
        e.View.Ortho=true;e.View.TrailTime=id=="resonance"?13:end+1;
        e.View.ShowPeri=id is "ellipse" or "precession";
        e.Lab=new(){Id=id,Choice=choice,Target=count,Ready=!card.IsLaw||prepared};
        e.Lab.Record(e);
        return e;
    }

    public static void SetExample(Law law,LabCard card,double value)
    {
        switch(card.Id){
            case "formula":law.P=0;law.Formula="(r0/r)^2";break;
            case "brush":
                law.CurveDomain=2;
                law.Curve=Enumerable.Range(0,129).Select(i=>1+(value-1)*Math.Max(0,1-Math.Abs(i-64)/32d)).ToArray();
                break;
            case "damping":law.Drag=value;break;
        }
    }

    public static string? CheckSetup(Experiment experiment,Law law)
    {
        if(experiment.Lab is not {Ready:false} lab||!lab.Card.IsLaw)return null;
        if(experiment.Active!=1)return "先切换到 B 组。A 组保留原始牛顿引力。";
        return ExerciseIssue(lab,law);
    }
    internal static string? ExerciseIssue(LabSession lab,Law law)
    {
        var value=lab.Value;
        if(law.G!=1||law.Soft!=0||law.Range!=0||law.RepelRadius!=0||law.Wave!=0||
            law.Pairs.Length!=0||law.Extras.Length!=0||law.SignedPairs||law.Field!=V.Zero||
            law.R0!=(lab.Id=="formula"?value:1)||law.P!=(lab.Id=="formula"?0:2)||
            law.Drag!=(lab.Id=="damping"?value:0)||lab.Id!="formula"&&law.Formula!=""||
            lab.Id!="brush"&&law.Curve.Length!=0)
            return "请只改变练习指定的参数，或用「填入示例」还原这次设置。";
        if(lab.Id=="formula"&&string.Concat(law.Formula.Where(c=>!char.IsWhiteSpace(c))).ToLowerInvariant()!="(r0/r)^2")
            return "这次请用 (r0/r)^2 复现基准。完成练习后可以自由编写公式。";
        if(lab.Id=="brush"&&(law.CurveDomain!=2||law.Curve.Length!=129||Math.Abs(law.Curve[64]-value)>1e-10))
            return $"保持上限 2 L，把第 64 号节点值精确设为 {value:G4}。";
        return null;
    }

    public static void Apply(Experiment e,Law law)
    {
        var lab=e.Lab??throw new SimulationFault("请先开始定律练习。");
        if(!lab.Card.IsLaw||lab.Ready||e.Main.Steps!=0)throw new SimulationFault("请从定律练习的起点设置参数。");
        if(CheckSetup(e,law) is {} issue)throw new SimulationFault(issue);
        e.Main.Preflight(law);
        e.Edit(w=>w.Law=law.Copy(),"练习 · "+lab.Card.Title);
        lab.Ready=true;lab.Samples.Clear();e.Lab=lab;lab.Record(e);
    }
}

public readonly record struct LabPoint(double Time,double A,double B,double C)
{
    public double this[int index]=>index switch{0=>A,1=>B,_=>C};
}

public sealed class LabSession
{
    private static readonly double SolarSeconds=new Units().Seconds;
    public bool Hidden {get;set;}
    public string Id {get;set;}="";
    public int Choice {get;set;}
    public long Target {get;set;}
    public bool Ready {get;set;}
    public List<LabPoint> Samples {get;set;}=[];
    [JsonIgnore] public LabCard Card=>Laboratory.Card(Id);
    [JsonIgnore] public double Value=>Card.Values[Choice];
    [JsonIgnore] public long Stride=>Math.Max(1,(Target+511)/512);
    public void Validate(Experiment e)
    {
        static void Require(bool ok){
            if(!ok)throw new ArgumentException("教学实验的参数、分组或观测记录不完整。");
        }
        Require(Id==e.Scenario&&Choice>=0&&Choice<Card.Values.Length&&Target is >=1 and <=1_000_000);
        long step=e.Main.Steps;
        Require(step<=Target&&(Ready||Card.IsLaw&&!Hidden&&step==0)&&e.Now.Frames[0].Time==0);
        var canonical=Laboratory.Create(Id,Choice,e.Main.Planar,Ready);
        Require(Target==canonical.Lab!.Target&&e.Worlds.Length==canonical.Worlds.Length&&
            Math.Abs(e.Main.Time-step*e.Main.Dt)<1e-9*Math.Max(1,e.Main.Time));
        // Only display settings may change during a retained lesson. Do not
        // compare positions bit-for-bit across operating systems.
        var seeds=e.Now.Frames[0].Worlds;
        for(int j=0;j<e.Worlds.Length;j++){
            var model=canonical.Worlds[j];
            foreach(var g in new[]{seeds[j],e.Worlds[j]}){
                Require(g.Name==model.Name&&g.Planar==model.Planar&&!g.Tree&&g.Contact==model.Contact&&
                    Math.Abs(g.Dt-model.Dt)<1e-13*model.Dt&&g.Bodies.Count==model.Bodies.Count);
                var law=g.Law;
                if(Card.IsLaw&&j==1&&Ready){
                    Require(Laboratory.ExerciseIssue(this,law)==null);
                    if(Id=="damping")Require(g.Balance()!=null);
                }else Require(law.Standard&&!law.SignedPairs&&law.Soft==0&&law.G==1&&
                    law.P==model.Law.P&&law.R0==model.Law.R0);
                if(Id=="precession")Require(g.Orbit.Peri.Count>0&&g.Orbit.Peri[0].N==0);
                for(int i=0;i<g.Bodies.Count;i++){
                    var b=g.Bodies[i];var initial=model.Bodies[i];
                    Require(b.Id==initial.Id&&b.Mode==initial.Mode&&b.Mass==initial.Mass);
                    if(g.Steps==0)Require((b.R-initial.R).Length<1e-11&&(b.U-initial.U).Length<1e-11);
                }
            }
            Require(seeds[j].Steps==0);
        }
        long count=step/Stride+1+(step==Target&&step%Stride!=0?1:0);
        Require(Samples.Count==count&&Samples.Count<=514&&Samples[0].Time==0&&Samples[^1].Time<=e.Main.Time);
        for(int i=0;i<Samples.Count;i++){
            var p=Samples[i];double expected=Math.Min(i*Stride,Target)*e.Main.Dt;
            Require(Math.Abs(p.Time-expected)<1e-9*Math.Max(1,expected)&&(i==0||p.Time>Samples[i-1].Time)&&
                Math.Max(Math.Abs(p.A),Math.Max(Math.Abs(p.B),Math.Abs(p.C)))<1e20);
        }
        var current=Compute(e);
        Require(double.IsFinite(current.A+current.B+current.C));
        if(Samples[^1].Time==e.Main.Time)for(int k=0;k<3;k++)
            Require(Math.Abs(Samples[^1][k]-current[k])<1e-8*Math.Max(1,Math.Abs(current[k])));
    }
    public void Record(Experiment e)
    {
        long n=e.Main.Steps;
        if(n>Target||n%Stride!=0&&n!=Target||n!=0&&!Ready)return;
        if(Samples.Count!=0&&Samples[^1].Time==e.Main.Time)return;
        var point=Compute(e);
        if(!double.IsFinite(point.A+point.B+point.C))throw new SimulationFault("观测值超出数值范围。");
        Samples.Add(point);
    }
    private static double Lift(double raw,double last)=>last+Math.IEEERemainder(raw-last,360);
    public LabPoint Read(Experiment e)=>Samples.Count>0&&Samples[^1].Time==e.Main.Time?Samples[^1]:Compute(e);
    private LabPoint Compute(Experiment e)
    {
        var g=e.Worlds[0];var start=e.Now.Frames[0].Worlds[0];
        var t=g.Time;
        var a=g.Bodies[0];var b=g.Bodies[1];
        var r=b.R-a.R;var u=b.U-a.U;
        var last=Samples.Count==0?default:Samples[^1];
        static V Gap(World w)=>w.Bodies[1].R-w.Bodies[0].R;
        static V Speed(World w)=>w.Bodies[1].U-w.Bodies[0].U;
        double Separation(int j)=>(Gap(e.Worlds[j])-r).Length;
        var z=e.Worlds[^1];
        switch(Id){
            case "ellipse":return new(t,r.Length,u.Length,r.Cross(u).Length*.5);
            case "launch":
                var el=(Elements.Kepler(a,b,g.Law)??throw new ArgumentException("观测需要有效的二体轨道要素。"));
                return new(t,el.Energy,el.E,r.Length);
            case "binary":
                var center=g.Measure(false).Center;
                double ra=(a.R-center).Length,rb=(b.R-center).Length;
                return new(t,ra,rb,Math.Abs(a.Mass*ra-b.Mass*rb));
            case "eight":case "triangle":
                var c=g.Bodies[2];
                double min=Math.Min(r.Length,Math.Min((c.R-a.R).Length,(c.R-b.R).Length));
                double max=Math.Max(r.Length,Math.Max((c.R-a.R).Length,(c.R-b.R).Length));
                return new(t,Id=="eight"?(a.R-start.Bodies[0].R).Length:max-min,min,max);
            case "lagrange":
                var basis=ReferenceFrame.CoRotating(a.R,a.U,b.R,b.U,V.K);
                double Drift(int i)=>(basis.Point(g.Bodies[i].R)-(start.Bodies[i].R-start.Bodies[0].R-Value*V.I)).Length;
                return new(t,Drift(2),Drift(5),r.Length);
            case "slingshot":
                var craft=g.Bodies[2];
                static double Specific(World w){
                    var ds=w.Bodies[2];var star=w.Bodies[0];
                    return .5*(ds.U-star.U).L2-star.Mass/(ds.R-star.R).Length;
                }
                return new(t,(craft.U-a.U).Length,(craft.U-b.U).Length,Specific(g)-Specific(start));
            case "resonance":
                var inner=(Elements.Kepler(a,b,g.Law)??throw new ArgumentException("观测需要有效的二体轨道要素。"));
                var far=g.Bodies[2];var outEl=(Elements.Kepler(a,far,g.Law)??throw new ArgumentException("外侧轨道无法计算。"));
                // λ = M + ϖ. Work from nonsingular mean longitude for the
                // near-circular outer orbit, using true longitude at e ≈ 0.
                static double Longitude(Elements el,V pos,V vel,double mu){
                    if(el.E<1e-12)return Math.Atan2(pos.Y,pos.X);
                    double anomaly=Math.Atan2(pos.Dot(vel)/Math.Sqrt(mu*el.A),1-pos.Length/el.A);
                    return anomaly-el.E*Math.Sin(anomaly)+Math.Atan2(el.Eccentricity.Y,el.Eccentricity.X);
                }
                double phi=2*Longitude(outEl,far.R-a.R,far.U-a.U,a.Mass+far.Mass)
                    -Longitude(inner,r,u,a.Mass)-Math.Atan2(inner.Eccentricity.Y,inner.Eccentricity.X);
                return new(t,Lift(phi*Precision.Degrees,last.A),outEl.Period/inner.Period,inner.E);
            case "precession":
                var first=g.Orbit.Peri;var second=e.Worlds[1].Orbit.Peri;
                int index=Math.Min(first.Count,second.Count)-1;
                return new(t,(second[index].Angle-first[index].Angle)*Precision.Degrees,index,Separation(1));
            case "solar":
                var earth=g.Bodies[3];
                double Period(Body body)=>(Elements.Kepler(a,body,g.Law)??throw new ArgumentException("行星轨道无法计算。")).Period*SolarSeconds/86400;
                var rel=earth.R-a.R;
                var from=start.Bodies[3].R-start.Bodies[0].R;
                var pole=from.Cross(start.Bodies[3].U-start.Bodies[0].U).Unit();
                double angle=Math.Atan2(pole.Dot(from.Cross(rel)),from.Dot(rel))*Precision.Degrees;
                return new(t,Period(earth),Period(g.Bodies[5]),Lift(angle,last.C));
            case "chaos":return new(t,Separation(1),Separation(3),(b.R-g.Bodies[2].R).Length);
            case "formula":return new(t,Separation(1),(Speed(z)-u).Length,Gap(z).Length);
            case "brush":return new(t,z.Law.CurveAt(Gap(z).Length),Separation(1),Gap(z).Length);
            case "damping":
                if(!Ready)return new(t,0,0,0);
                var work=z.Balance()??throw new ArgumentException("阻力实验缺少功与耗散读数。");
                return new(t,work.Change,work.Dissipated,work.Residual);
            default:throw new InvalidOperationException("无法读取实验。");
        }
    }
}
