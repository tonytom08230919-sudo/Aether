using System.Text.Json.Serialization;

namespace Aether.Physics;

// For multi-body motion a two-body energy sign is local to the chosen primary.
// Require a finite band around zero and several steps on the new side. This
// rejects grazing sign noise. A transition is not proof of permanent binding.
public sealed class BindingState
{
    public int Target {get;set;}
    public int State {get;set;}
    public int Consecutive {get;set;}
    public double Distance {get;set;}
    public bool Departed {get;set;}
    public BindingState Copy()=>(BindingState)MemberwiseClone();
}

public sealed partial class World
{
    public List<BindingState> Bindings {get;set;}=[];
    private readonly List<(int I,int J,double At)> _approaches=[];
    private const double Band=1e-4;
    [JsonIgnore] public bool CanObserveBinding=>!Tree&&Law is {Standard:true,P:2,Soft:0,G:>0,SignedPairs:false}
        &&Bodies.Count>=2&&PairOrigin?.Mode==Gravity.Mutual;

    private static int Sign(double ratio)=>ratio>Band?1:ratio< -Band?-1:0;
    private double BindingRatio(Body target,double distance,V velocity)
    {
        double mu=Law.G*(PairOrigin!.Mass+(target.Mode==Gravity.Mutual?target.Mass:0));
        return velocity.L2*.5*distance/mu-1;
    }
    private void StartBindings()
    {
        Bindings.Clear();
        if(!CanObserveBinding)return;
        var a=PairOrigin!;
        foreach(var b in TracedBodies()){
            if(b==a||b.Mode==Gravity.None)continue;
            double r=(b.R-a.R).Length;
            if(r>0)Bindings.Add(new(){Target=b.Id,State=Sign(BindingRatio(b,r,b.U-a.U)),Distance=r});
        }
    }
    private void ObserveBindings()
    {
        if(!CanObserveBinding)return;
        if(Bindings.Count==0)StartBindings();
        int i=0,origin=OriginIndex,target=TargetIndex;
        foreach(var record in Bindings){
            if(target>=128&&record.Target==Bodies[target].Id)i=target;
            while(i<Bodies.Count&&Bodies[i].Id!=record.Target)i++;
            if(i>=Bodies.Count)break;
            var r=_pos[i]-_pos[origin];var u=_vel[i]-_vel[origin];double d=r.Length;
            var b=Bodies[i++];var a=Bodies[origin];
            if(d<=0)continue;
            int sign=Sign(BindingRatio(b,d,u));
            if(record.State==0){record.State=sign;continue;}
            if(sign==0||sign==record.State)record.Consecutive=0;
            else if(Bodies.Count>2&&++record.Consecutive>=3){
                record.State=sign;record.Consecutive=0;record.Departed=false;
                if(sign<0){
                    DuringStep("捕获",a.Id,b.Id,$"{b.Name} 相对 {a.Name} 的瞬时二体比能转负，可能暂时束缚",Time+_dt,_dt);
                    if(b==Bodies[target])Orbit.Escaped=false;
                }
            }
            // For an initially open orbit, wait until well away from the
            // starting distance. For a loss of binding use the same distance
            // test or a sustained outward energy transition.
            if(record.State>0&&sign>0&&!record.Departed&&r.Dot(u)>0&&d>=20*record.Distance){
                record.Departed=true;
                DuringStep("逃逸",a.Id,b.Id,$"{b.Name} 远离 {a.Name}，距离达段初 20 倍且瞬时二体比能为正",Time+_dt,_dt);
                if(b==Bodies[target])Orbit.Escaped=true;
            }
        }
    }
    private void RecordApproaches()
    {
        foreach(var (i,j,at) in _approaches){
            var a=Bodies[i];var b=Bodies[j];
            DuringStep("近遇",a.Id,b.Id,$"{a.Name} 与 {b.Name} 相距不超过物理半径和的 3 倍",Time+at*_dt,_dt);
        }
    }

    // First root of |d + s * delta|² = radius² along the actual drift segment.
    // Use the rationalized root to retain precision for a nearby boundary.
    internal static double Entry(V d,V delta,double radius)
    {
        double gap=d.L2-radius*radius;
        if(gap<=0)return 0;
        double dot=d.Dot(delta);
        if(dot>=0||delta.L2==0)return double.PositiveInfinity;
        double disc=radius*radius*delta.L2-d.Cross(delta).L2;
        if(disc<0)return double.PositiveInfinity;
        return gap/(Math.Sqrt(disc)-dot);
    }
}
