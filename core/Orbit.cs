namespace Aether.Physics;

public sealed class OrbitLog
{
    public int Source {get; set;}
    public int Target {get; set;}
    public V Normal {get; set;}
    public V Start {get; set;}
    public double Azimuth {get; set;}
    public double InitialAzimuth {get; set;}
    public double StartTime {get; set;}
    public double StartRadius {get; set;}
    public double Minimum {get; set;}=double.MaxValue;
    public double Maximum {get; set;}
    public double LastPeak {get;set;}
    public double LastTrough {get;set;}
    public int Revolutions {get;set;}
    public List<Periapsis> Peri {get;set;}=[];
    public List<Sample> Series {get;set;}=[];
    public double Energy0 {get;set;}
    public double Scale {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public WorkLog? Work {get;set;}
    public V Momentum0 {get;set;}
    public V Angular0 {get;set;}
    public bool Available {get;set;}
    public bool Escaped {get;set;}
    public bool Circular {get;set;}
    public int SeriesStride {get;set;}=1;
    public OrbitLog Copy(bool data=true)
    {
        var c=(OrbitLog)MemberwiseClone();c.Peri=data?[..Peri]:[];c.Series=data?[..Series]:[];
        c.Work=Work?.Copy();
        return c;
    }
    public void Begin(World w)
    {
        StartTime=w.Time;
        var totals=w.Measure();
        Energy0=double.IsFinite(totals.Energy)?totals.Energy:0;
        Scale=Math.Max(totals.Kinetic+Math.Abs(double.IsFinite(totals.Potential)?totals.Potential:0),1e-30);
        Momentum0=totals.Momentum;Angular0=totals.Angular;
        if(w.Bodies.Count<2)return;
        var a=w.PairOrigin!;var b=w.PairTarget!;
        Source=a.Id;Target=b.Id;
        var r=b.R-a.R;var u=b.U-a.U;
        StartRadius=Minimum=Maximum=r.Length;
        Start=r.Unit(); Normal=r.Cross(u).Unit();
        Available=StartRadius>0&&Normal.L2>0.5;
        if(!Available)return;
        var ar=w.Acceleration(w.TargetIndex)-w.Acceleration(w.OriginIndex);
        var radial2=r.Dot(ar)+u.L2;
        var stationary=Math.Abs(r.Dot(u))<=1e-12*Math.Max(r.Length*u.Length,1e-22);
        Circular=w.Bodies.Count==2&&w.Law.Standard&&stationary&&Math.Abs(radial2)<1e-11*Math.Max(u.L2,1e-30);
        if(!Circular&&stationary&&radial2>0){
            Peri.Add(new(0,w.Time,0,StartRadius,u.Length));LastTrough=StartRadius;
        }
    }
    public double RelativeError(Measures m)=>double.IsFinite(m.Energy)?(m.Energy-Energy0)/Scale:double.NaN;
    public void Capture(World w,long number)
    {
        if(number%SeriesStride!=0)return;
        if(Series.Count>=8192){
            var j=0;for(int i=0;i<Series.Count;i+=2)Series[j++]=Series[i];
            Series.RemoveRange(j,Series.Count-j); SeriesStride*=2;
        }
        V r=default,u=default;
        if(w.PairOrigin is {} a&&w.PairTarget is {} b){r=b.R-a.R;u=b.U-a.U;}
        var m=w.Measure(); var err=RelativeError(m);
        Series.Add(new(w.Time,r,u,double.IsFinite(m.Energy)?m.Energy:0,m.Angular.Length,m.Momentum.Length,double.IsFinite(err)?err:0,w.Dt,m.Center,m.Drift));
    }
    // Cubic Hermite interpolation is done between integration steps, not rendered frames.
    public static (V R,V U) Interpolate(V x,V u,V y,V v,double dt,double f)
    {
        var a=3*(y-x)-dt*(2*u+v);
        var b=2*(x-y)+dt*(u+v);
        return (x+f*(dt*u+f*(a+b*f)), u+(f/dt)*(2*a+3*f*b));
    }
    public void Observe(World w,V x,V u,V y,V v,double dt)
    {
        if(!Available)return;
        var d=y.Length;
        Minimum=Math.Min(Minimum,d); Maximum=Math.Max(Maximum,d);
        var angle=Math.Atan2(Normal.Dot(x.Cross(y)),x.Dot(y)-x.Dot(Normal)*y.Dot(Normal));
        var before=Azimuth;
        Azimuth+=angle;
        if(Azimuth>=(Revolutions+1)*Math.Tau){
            Revolutions++;w.DuringStep("公转",Source,Target,$"累计方位超过 {Revolutions} 圈",w.Time+dt,dt);
        }
        if(Circular)return;
        double a=x.Dot(u),b=y.Dot(v);
        bool low=a<0&&b>=0;
        if(!low&&!(a>0&&b<=0))return;
        double l=0,h=1;
        for(int i=0;i<35;i++){
            double f=0.5*(l+h);var mid=Interpolate(x,u,y,v,dt,f);
            if((mid.R.Dot(mid.U)<0)==low)l=f;else h=f;
        }
        var q=Interpolate(x,u,y,v,dt,(l+h)*0.5);
        double time=w.Time+dt*(l+h)*0.5;
        if(time-StartTime<dt*0.2)return;
        if(low){
            if(Peri.Count>0&&time-Peri[^1].Time<dt*1.1)return;
            double phase=before+Math.Atan2(Normal.Dot(x.Cross(q.R)),x.Dot(q.R)-x.Dot(Normal)*q.R.Dot(Normal));
            if(Peri.Count==0)InitialAzimuth=phase;
            int n=Peri.Count==0?0:Peri[^1].N+1;
            double drift=phase-InitialAzimuth-n*Math.Tau;
            LastTrough=q.R.Length;
            if(Peri.Count>=4096)Peri.RemoveRange(0,1024);
            Peri.Add(new(n,time,drift,LastTrough,q.U.Length));
            w.DuringStep("近心点",Source,Target,$"第 {n} 次 · r = {LastTrough:G6}",time,dt);
        }else{
            LastPeak=q.R.Length;
            w.DuringStep("远心点",Source,Target,$"r = {LastPeak:G6}",time,dt);
        }
    }
}

public readonly record struct Elements(double A,double E,double Peri,double Apo,double Period,double Inclination,double Energy,V Eccentricity)
{
    public static Elements? Kepler(Body a,Body b,Law law)
    {
        if(!law.Standard||law.Soft!=0||law.P!=2||law.G<=0||a.Mode==Gravity.None||b.Mode==Gravity.None||
           law.SignedPairs&&a.Charge*b.Charge<0)return null;
        double mu=law.G*((a.Mode==Gravity.Mutual?a.Mass:0)+(b.Mode==Gravity.Mutual?b.Mass:0));
        V r=b.R-a.R,u=b.U-a.U;var h=r.Cross(u);
        if(mu<=0||r.L2==0||h.L2==0)return null;
        double energy=u.L2/2-mu/r.Length;
        var ev=u.Cross(h)/mu-r.Unit();var e=ev.Length;
        double major=Math.Abs(energy)<1e-13*mu/r.Length?double.PositiveInfinity:-mu/(2*energy);
        var bound=double.IsFinite(major)&&major>0&&e<1;
        return new(major,e,h.L2/mu/(1+e),bound?major*(1+e):double.PositiveInfinity,
                   bound?Math.Tau*Math.Sqrt(major*major*major/mu):double.PositiveInfinity,
                   Math.Acos(Math.Clamp(h.Z/h.Length,-1,1)),energy,ev);
    }
}
