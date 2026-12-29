using System.Globalization;
using System.Text.Json.Serialization;

namespace Aether.Physics;

public readonly record struct V(double X, double Y, double Z=0)
{
    public static readonly V Zero = default, I = new(1,0,0), J = new(0,1,0), K = new(0,0,1);
    [JsonIgnore] public double L2 => X*X+Y*Y+Z*Z;
    [JsonIgnore] public double Length => Math.Sqrt(L2);
    [JsonIgnore] public bool Finite => double.IsFinite(X)&&double.IsFinite(Y)&&double.IsFinite(Z);
    public static V operator +(V a, V b) => new(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
    public static V operator -(V a, V b) => new(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
    public static V operator -(V a) => new(-a.X,-a.Y,-a.Z);
    public static V operator *(V a,double s) => new(a.X*s,a.Y*s,a.Z*s);
    public static V operator *(double s,V a) => a*s;
    public static V operator /(V a,double s) => new(a.X/s,a.Y/s,a.Z/s);
    public double Dot(V b) => X*b.X+Y*b.Y+Z*b.Z;
    public V Cross(V b) => new(Y*b.Z-Z*b.Y,Z*b.X-X*b.Z,X*b.Y-Y*b.X);
    public V Unit(V fallback=default) => L2>1e-60?this/Length:fallback;
    public V Flat() => new(X,Y,0);
    public V Rotate(V axis, double angle)
    {
        var (s,c)=Math.SinCos(angle);
        return this*c+axis.Cross(this)*s+axis*(Dot(axis)*(1-c));
    }
    public V InBasis(V u,V v,V w) => new(Dot(u),Dot(v),Dot(w));
    public string Format(string fmt="G5") => string.Join("  ",new[]{X,Y,Z}.Select(v=>v.ToString(fmt,CultureInfo.InvariantCulture)));
}

public enum Kind { Star, Ocean, Gas, Rock, Moon, Ice, Comet, Probe, Asteroid }
public enum Contact { Ignore, Stop, Bounce, Inelastic, Merge, Fragment }
public enum Gravity { Mutual, Passive, None }

public sealed class Body
{
    public int Id {get; set;}
    public string Name {get; set;}="";
    public Kind Kind {get; set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Kind? Surface {get;set;}
    [JsonIgnore] public Kind Look=>Surface??Kind;
    public V R {get; set;}
    public V U {get; set;}
    public double Mass {get; set;}=0.001;
    public double Radius {get; set;}=0.003;
    public double Size {get; set;}=1;
    public string Color {get; set;}="73c6f5";
    public double Tilt {get; set;}=0.2;
    public double Spin {get; set;}=0.35;
    public double Phase {get; set;}
    public double AxisAzimuth {get; set;}
    public bool Rings {get; set;}
    public Gravity Mode {get; set;}
    public int Charge {get; set;}=1;
    [JsonIgnore] public V Axis => new(Math.Sin(Tilt)*Math.Cos(AxisAzimuth),Math.Sin(Tilt)*Math.Sin(AxisAzimuth),Math.Cos(Tilt));
    [JsonIgnore] public double Density => 3*Mass/(4*Math.PI*Radius*Radius*Radius);
    [JsonIgnore] public double Inertia => .4*Mass*Radius*Radius;
    [JsonIgnore] public V SpinMomentum => Axis*(Spin*Inertia);
    internal void SetSpin(V momentum)
    {
        Spin=momentum.Length/Inertia;
        Tilt=Math.Atan2(Math.Sqrt(momentum.X*momentum.X+momentum.Y*momentum.Y),momentum.Z);
        AxisAzimuth=Math.Atan2(momentum.Y,momentum.X);
    }
    public Body Copy() => (Body)MemberwiseClone();
    public void Validate()
    {
        if (Id<0||string.IsNullOrWhiteSpace(Name)||Name.Length>80||Color is not {Length:6}||!Color.All(Uri.IsHexDigit)||
            !Enum.IsDefined(Mode)||!Enum.IsDefined(Kind)||!Enum.IsDefined(Look)||Charge is not (1 or -1)||!(Mass is >0 and <=1e40)||
            !(Radius is >0 and <1e30)||!(Size is >0 and <=1e10)||!R.Finite||!U.Finite||
            !double.IsFinite(Spin+Phase+Tilt+AxisAzimuth)||!double.IsFinite(R.L2+U.L2)||!(Density>0&&double.IsFinite(Density)))
            throw new ArgumentException("天体参数无效，请检查质量、半径、坐标和速度。");
    }
}

public sealed class Units
{
    public double Meters {get;set;}=149597870700.0;
    public double Kilograms {get;set;}=1.98847e30;
    public double Seconds {get;set;}=5022566.95133688;
    public bool Real {get;set;}
    [JsonIgnore] public double DistanceFactor => Real?Meters/1000:1;
    [JsonIgnore] public double SpeedFactor => Real?Meters/Seconds/1000:1;
    [JsonIgnore] public double MassFactor => Real?Kilograms:1;
    [JsonIgnore] public double TimeFactor => Real?Seconds/86400:1;
    [JsonIgnore] public string Distance => Real?"km":"L";
    [JsonIgnore] public string Speed => Real?"km/s":"L/T";
    [JsonIgnore] public string Time => Real?"d":"T";
    [JsonIgnore] public string Mass => Real?"kg":"M";
    public Units Copy() => (Units)MemberwiseClone();
    public void Validate()
    {
        if(!(Meters>0&&Kilograms>0&&Seconds>0&&double.IsFinite(Meters+Kilograms+Seconds)))throw new ArgumentException("单位尺度无效。");
    }
}

public sealed partial class Law
{
    public double G {get;set;}=1;
    public double P {get;set;}=2;
    public double R0 {get;set;}=1;
    public double Soft {get;set;}
    public double Range {get;set;}
    public double RepelRadius {get;set;}
    public double Wave {get;set;}
    public double Period {get;set;}=6.283185307179586;
    public double Drag {get;set;}
    public V Field {get;set;}
    public bool SignedPairs {get;set;}
    // A user expression returns a dimensionless multiplier on the central force.
    public string Formula {get;set;}="";
    public double[] Curve {get;set;}=[];
    public double CurveDomain {get;set;}=3;
    private ScalarFormula? _program;
    private string _source="";
    [JsonIgnore] public bool Standard => StaticPower&&Drag==0&&Field==V.Zero&&Extras.Length==0&&Pairs.Length==0;
    [JsonIgnore] public bool HasPotential => StaticPower&&Drag==0&&Field==V.Zero&&Extras.Length==0;
    [JsonIgnore] public bool StaticPower => Wave==0&&RepelRadius==0&&Range==0&&Curve.Length==0&&Formula.Length==0;
    public Law Copy()
    {
        var copy=(Law)MemberwiseClone();
        copy.Curve=(double[])Curve.Clone();
        copy.Pairs=[..Pairs];copy.Extras=[..Extras];
        // Compiled expressions are immutable. Each draft has its own source
        // and recompiles only when the user changes that source.
        return copy;
    }
    public void Validate()
    {
        if(!double.IsFinite(G+P+R0+Soft+Range+RepelRadius+Wave+Period+Drag+CurveDomain)||
           !(R0>0&&Period>0&&Soft>=0&&Range>=0&&RepelRadius>=0&&CurveDomain>0&&Drag>=0)||
           !Field.Finite||!double.IsFinite(Field.L2)||Curve.Length is 1 or >1024||Curve.Any(x=>!double.IsFinite(x)))
            throw new ArgumentException("请检查参考距离、周期、作用范围或外力。");
        ValidateLinks();
        if(Formula.Length!=0&&(_program==null||_source!=Formula))Compile();
    }
    private void Compile()
    {
        _program=new ScalarFormula(Formula);
        _source=Formula;
    }
    public double Constant(double time)
    {
        if(Wave==0)return G;
        double g=G*(1+Wave*Math.Sin(Math.Tau*time/Period));
        if(!double.IsFinite(g))throw new SimulationFault("周期调制超出数值范围，请增大周期或减小调制幅度。");
        return g;
    }
    public double Modifier(double r,double m1,double m2,double speed,double time)
    {
        if(Range>0&&r>Range)return 0;
        var k=RepelRadius>0&&r<RepelRadius?-1.0:1.0;
        if(Curve.Length>1)k*=CurveAt(r);
        if(Formula.Length>0){
            if(_program==null||_source!=Formula)Compile();
            k*=_program!.Eval(r,m1,m2,speed,time,R0,P,G);
        }
        return k;
    }
    // Potential per unit mass product, zero at r0 for all p. This also covers p=1.
    public double Potential(double distance)
    {
        if(!StaticPower)return double.NaN;
        if(G==0)return 0;
        double r=Soft==0?distance:Math.Sqrt(distance*distance+Soft*Soft);
        if(P==2&&r>0)return (G/R0)*((r-R0)/r);
        double x=Math.Log(r/R0);
        double k=1-P;
        return G/R0*(k==0?x:Math.Abs(x*k)<1e-5?x*(1+k*x/2+k*k*x*x/6): (Math.Exp(k*x)-1)/k);
    }
}

// Time is the observed (possibly interpolated) instant. Replay always uses
// whole, committed steps. Both endpoints survive later edits to the timestep.
public sealed record SimEvent(double Time,string Kind,int A,int B,string Note,
    long Step=-1,double? Before=null,double? After=null,long Serial=0,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] ImpactRecord? Impact=null)
{
    [JsonIgnore] public bool ContactEvent=>Kind is "合并" or "破碎" or "碰撞" or "接触暂停";
    [JsonIgnore] public bool EditEvent=>Serial>0&&Kind is "编辑" or "外观" or "步长";
}
public sealed record ImpactRecord(Contact Rule, double NormalSpeed, double Restitution,
    int[] Products, double Mass, double MassChange, double MomentumChange,
    double AngularChange, double KineticChange, double VolumeChange, int Seed,
    V Center,V Velocity,V Normal)
{
    // Products are ordered stable IDs. A save / reload or a replay creates a
    // new array, so record equality must compare the IDs rather than its address.
    public bool Equals(ImpactRecord? other)
        =>ReferenceEquals(this,other)||other!=null&&Rule==other.Rule&&NormalSpeed==other.NormalSpeed&&
            Restitution==other.Restitution&&Products.AsSpan().SequenceEqual(other.Products)&&
            Mass==other.Mass&&MassChange==other.MassChange&&MomentumChange==other.MomentumChange&&
            AngularChange==other.AngularChange&&KineticChange==other.KineticChange&&VolumeChange==other.VolumeChange&&
            Seed==other.Seed&&Center==other.Center&&Velocity==other.Velocity&&Normal==other.Normal;
    public override int GetHashCode()
    {
        var h=new HashCode();h.Add(Rule);h.Add(NormalSpeed);h.Add(Restitution);
        foreach(int id in Products)h.Add(id);
        h.Add(Mass);h.Add(MassChange);h.Add(MomentumChange);h.Add(AngularChange);
        h.Add(KineticChange);h.Add(VolumeChange);h.Add(Seed);h.Add(Center);h.Add(Velocity);h.Add(Normal);
        return h.ToHashCode();
    }
}
public sealed record Periapsis(int N,double Time,double Angle,double Distance,double Speed);
public readonly record struct Measures(V Center,V Drift,V Momentum,V Angular,double Kinetic,double Potential,double Mass)
{
    public double Energy => Kinetic+Potential;
}
public sealed record Sample(double Time, V R,V U,double Energy,double Angular,double Momentum,double Error,double Step=0,V Center=default,V Drift=default);
public readonly record struct Point(double Time,V Position,double Speed,double Acceleration,double SpecificEnergy,double Distance);
public sealed class Track
{
    public int BodyId {get;set;}
    public List<Point> Points {get;set;}=[];
    public int Stride {get;set;}=1;
    public Track Copy()=>new(){BodyId=BodyId,Points=[..Points],Stride=Stride};
    public void Add(Point p,long sample,int limit)
    {
        if(sample%Stride!=0)return;
        if(Points.Count>=limit){
            int w=0; for(int i=0;i<Points.Count;i+=2)Points[w++]=Points[i];
            Points.RemoveRange(w,Points.Count-w);
            Stride=Math.Min(Stride*2,1<<22);
        }
        Points.Add(p);
    }
}

public sealed class SimulationFault(string message,string group="",string kind="失稳",int a=-1,int b=-1):Exception(message)
{
    public string Group=>group;
    public string Kind=>kind;
    public int A=>a;
    public int B=>b;
}
