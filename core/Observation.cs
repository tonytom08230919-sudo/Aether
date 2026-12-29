namespace Aether.Physics;

public readonly record struct Contribution(int Id,string Name,V Acceleration,double Distance);

public sealed record Observation(
    int Target,int Origin,V RelativePosition,V RelativeVelocity,V Acceleration,V Force,V Momentum,V Angular,
    V Radial,V Tangent,V Normal,double CurvatureRadius,double Kinetic,double? Potential,
    Elements? Kepler,Measures System,Contribution[] Causes)
{
    public double RadialSpeed=>RelativePosition.L2>0?RelativeVelocity.Dot(Radial):double.NaN;
    public double ArealSpeed=>RelativePosition.Cross(RelativeVelocity).Length*.5;
    public double SemiMinor=>Kepler is {A:>0,E:<1} e?e.A*Math.Sqrt(1-e.E*e.E):double.NaN;
    public string OrbitType=>Kepler is not { } el?"不适用":
        double.IsPositiveInfinity(el.A)?"抛物线":el.E<1e-8?"圆轨道":el.E<1?"椭圆":"双曲线";
}

public sealed partial class World
{
    public Observation Observe(int targetId,int originId)
    {
        int i=Bodies.FindIndex(b=>b.Id==targetId);
        int j=Bodies.FindIndex(b=>b.Id==originId);
        if(i<0||j<0||i==j)throw new ArgumentException("请选择两颗不同的天体。");
        var body=Bodies[i];var source=Bodies[j];
        var r=body.R-source.R;var u=body.U-source.U;
        V a=Acceleration(i),ar=a-Acceleration(j);
        var tangent=u.Unit();var normalComponent=ar-tangent.Dot(ar)*tangent;
        double curvature=normalComponent.L2>1e-52&&u.L2>1e-52?u.L2/normalComponent.Length:double.PositiveInfinity;
        var forces=new List<Contribution>();
        double potential=0;
        bool valid=Law.HasPotential&&body.Mode!=Gravity.None;
        for(int k=0;k<Bodies.Count;k++){
            var other=Bodies[k];if(k==i||other.Mode!=Gravity.Mutual)continue;
            var d=(other.R-body.R).Length;
            var component=PairAcceleration(i,k);
            if(component.L2>0)forces.Add(new(other.Id,other.Name,component,d));
            if(valid&&Law.Sign(body,other)!=0)potential+=Law.Potential(d)*other.Mass*body.Mass*Law.Sign(body,other);
        }
        void AddDrive(int number,string name,V vector){
            if(Planar)vector=vector.Flat();
            if(vector.L2>0)forces.Add(new(number,name,vector,0));
        }
        AddDrive(-1,"均匀外场",Law.Field);
        AddDrive(-2,"单体加速度",Law.Extra(body.Id));
        AddDrive(-3,"线性阻力",-Law.Drag*body.U);
        var elements=Elements.Kepler(source,body,Law);
        return new(targetId,originId,r,u,a,a*body.Mass,body.Mass*body.U,body.R.Cross(body.U)*body.Mass,
            r.Unit(),tangent,normalComponent.Unit(),curvature,.5*body.Mass*body.U.L2,
            valid&&double.IsFinite(potential)?potential:null,elements,Measure(),forces.OrderByDescending(f=>f.Acceleration.L2).ToArray());
    }
}
