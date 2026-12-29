using System.Text.Json.Serialization;
namespace Aether.Physics;

// An override replaces the sign product, never the exponent, cutoff, or G.
// Link by persistent body numbers so sorting and list edits cannot retarget a force.
public readonly record struct PairLink(int A,int B,int Factor);
public readonly record struct Drive(int Id,V Acceleration);
public readonly record struct ForceProbe(double Radius,double Speed,double Time,double EffectiveG,
    int PairSign,bool InRange,bool Reversed,double Curve,double? Expression,double RadialForce);
public sealed partial class Law
{
    public const int MaxLinks=128;
    public PairLink[] Pairs {get;set;}=[];
    public Drive[] Extras {get;set;}=[];
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool LegacyVelocity {get;set;}
    private ScalarFormula? Program {
        get {
            if(Formula.Length==0)return null;
            if(_program==null||_source!=Formula)Compile();
            return _program;
        }
    }
    [JsonIgnore] public bool UsesSpeed=>Program?.UsesSpeed==true;
    [JsonIgnore] public bool UsesTime=>Wave!=0||Program?.UsesTime==true;
    [JsonIgnore] public bool ImplicitSpeed=>!LegacyVelocity&&UsesSpeed;
    [JsonIgnore] public bool Driven=>Drag>0||Field!=V.Zero||Extras.Length>0;
    private void ValidateLinks()
    {
        if(Pairs.Length>MaxLinks||Pairs.Any(p=>p.A<=0||p.B<=p.A||p.Factor is < -1 or >1)||
            Pairs.Select(p=>(p.A,p.B)).Distinct().Count()!=Pairs.Length)
            throw new ArgumentException("配对规则重复或天体编号、方向无效。");
        if(Extras.Length>MaxLinks||Extras.Any(d=>d.Id<=0||!double.IsFinite(d.Acceleration.L2)||d.Acceleration==V.Zero)||
            Extras.Select(d=>d.Id).Distinct().Count()!=Extras.Length)
            throw new ArgumentException("单体加速度重复或数值无效。");
    }
    internal void CheckTargets(HashSet<int> ids,bool planar)
    {
        if(Pairs.Any(p=>!ids.Contains(p.A)||!ids.Contains(p.B))||Extras.Any(d=>!ids.Contains(d.Id)))
            throw new ArgumentException("定律引用了已不存在的天体。");
        if(planar&&Extras.Any(d=>d.Acceleration.Z!=0))
            throw new ArgumentException("二维运动的单体加速度不能包含 Z 分量。");
    }
    public int? PairOverride(int a,int b)
    {
        if(a>b)(a,b)=(b,a);
        foreach(var p in Pairs)if(p.A==a&&p.B==b)return p.Factor;
        return null;
    }
    public int Sign(Body a,Body b)=>(Pairs.Length==0?null:PairOverride(a.Id,b.Id))??(SignedPairs?a.Charge*b.Charge:1);
    public void SetPair(int a,int b,int? factor)
    {
        if(a>b)(a,b)=(b,a);
        if(a<1||a==b||factor is < -1 or >1)throw new ArgumentException("请选择两个不同的天体和有效的配对方向。");
        var rest=Pairs.Where(p=>p.A!=a||p.B!=b).ToList();
        if(factor is int k)rest.Add(new(a,b,k));
        if(rest.Count>MaxLinks)throw new ArgumentException("最多可指定 128 对天体。");
        Pairs=[..rest.OrderBy(p=>p.A).ThenBy(p=>p.B)];
    }
    public V Extra(int id)
    {
        foreach(var d in Extras)if(d.Id==id)return d.Acceleration;
        return default;
    }
    public void SetExtra(int id,V acceleration)
    {
        if(id<1||!double.IsFinite(acceleration.L2))throw new ArgumentException("请检查单体加速度和天体编号。");
        var rest=Extras.Where(d=>d.Id!=id).ToList();
        if(acceleration!=V.Zero)rest.Add(new(id,acceleration));
        if(rest.Count>MaxLinks)throw new ArgumentException("最多可指定 128 颗天体的额外加速度。");
        Extras=[..rest.OrderBy(d=>d.Id)];
    }
    public void Forget(int id)
    {
        Pairs=Pairs.Where(p=>p.A!=id&&p.B!=id).ToArray();
        Extras=Extras.Where(d=>d.Id!=id).ToArray();
    }
    public double CurveAt(double r)
    {
        if(!double.IsFinite(r)||r<0)throw new ArgumentException("请使用非负的有限距离。");
        if(Curve.Length<2)return 1;
        if(r>=CurveDomain)return Curve[^1];
        var f=r/CurveDomain*(Curve.Length-1);
        var j=Math.Min((int)f,Curve.Length-2);
        return Curve[j]+(Curve[j+1]-Curve[j])*(f-j);
    }
    internal double Coefficient(double dist2,Body a,Body b,double speed,double t,double g)
    {
        if(g==0&&Formula.Length==0)return 0;
        int sign=Sign(a,b);
        if(sign==0)return 0;
        if(!double.IsFinite(dist2))throw new SimulationFault("天体距离超出数值范围，请缩小长度尺度。");
        double r2=dist2+Soft*Soft;
        if(r2<=0)throw new SimulationFault($"「{a.Name}」与「{b.Name}」距离为零，请拆开天体或使用软化。",a:a.Id,b:b.Id);
        if(Range!=0&&Math.Sqrt(dist2)>Range)return 0;
        double r=Math.Sqrt(r2);
        double f=P==2?g/(r2*r):g/(R0*R0*r)*Math.Pow(R0/r,P);
        if(sign<0)f=-f;
        if(RepelRadius!=0||Formula.Length!=0||Curve.Length!=0){
            try{
                f*=a.Id<b.Id?Modifier(Math.Sqrt(dist2),a.Mass,b.Mass,speed,t):Modifier(Math.Sqrt(dist2),b.Mass,a.Mass,speed,t);
            }catch(SimulationFault ex){
                throw new SimulationFault($"#{a.Id} 与 #{b.Id} · {ex.Message}",a:a.Id,b:b.Id);
            }
        }
        if(!double.IsFinite(f))throw new SimulationFault("幂律计算超出精度范围，请检查指数和距离。",a:a.Id,b:b.Id);
        return f;
    }
    // Same force as the integrator. Positive denotes attraction along target → source.
    public ForceProbe Probe(Body target,Body source,double radius,double speed,double time)
    {
        if(radius<0||speed<0||!double.IsFinite(radius+speed+time)||target.Id==source.Id)
            throw new ArgumentException("核对需要两颗不同天体，距离和速率不得为负。");
        var sign=Sign(target,source);
        bool within=Range==0||radius<=Range;
        double g=Constant(time);
        bool active=target.Mode!=Gravity.None&&source.Mode==Gravity.Mutual&&within&&sign!=0;
        double radial=active?Coefficient(radius*radius,target,source,speed,time,g)*target.Mass*source.Mass*radius:0;
        if(!double.IsFinite(radial))throw new SimulationFault("力超出数值范围，请检查质量与距离。");
        (var a,var b)=target.Id<source.Id?(target,source):(source,target);
        double? expr=active?Program?.Eval(radius,a.Mass,b.Mass,speed,time,R0,P,G)??1:null;
        return new(radius,speed,time,g,sign,within,radius<RepelRadius,CurveAt(radius),expr,radial);
    }
}
