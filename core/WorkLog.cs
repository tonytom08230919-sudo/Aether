namespace Aether.Physics;

// The mechanical energy here is translational kinetic plus internal pair
// potential. Work by constant accelerations is evaluated from displacement.
// Loss from each exact drag substep comes from its kinetic energy decrement,
// independently of the potential and of the integrator's truncation error.
public readonly record struct EnergyBalance(double Energy,double Change,double Dissipated,double Work,
    double Residual,double DragPower,double DrivePower);
internal struct WorkDelta
{
    public double Dissipated,Work;
    public void Accumulate(World w,Body body,V displacement,V before,V afterKick,double damping)
    {
        double mass=body.Mass;
        Dissipated+=.5*mass*(1-damping)*(1+damping)*(before.L2+afterKick.L2);
        Work+=mass*(w.Law.Field+w.Law.Extra(body.Id)).Dot(displacement);
    }
}
public sealed class WorkLog
{
    public double Energy0 {get;set;}
    public double Dissipated {get;set;}
    public double Work {get;set;}
    public WorkLog Copy()=>(WorkLog)MemberwiseClone();
    internal static WorkLog Start(World w)
    {
        var log=new WorkLog{Energy0=w.InternalEnergy()};
        if(!double.IsFinite(log.Energy0))throw new SimulationFault("外力实验的初始机械能无效，请检查距离和参数。");
        return log;
    }
    internal void CheckDelta(WorkDelta d)
    {
        if(!double.IsFinite(Dissipated+d.Dissipated)||!double.IsFinite(Work+d.Work))
            throw new SimulationFault("外力做功超出数值范围，请减小加速度或步长。");
    }
    internal void Add(WorkDelta d){Dissipated+=d.Dissipated;Work+=d.Work;}
    internal void Validate(World w)
    {
        if(w.Tree||!w.Law.Driven||!w.Law.StaticPower||Dissipated<0||!double.IsFinite(Dissipated+Work+Energy0))
            throw new ArgumentException("外力做功记录与当前定律不一致。");
    }
}

public sealed partial class World
{
    private V[] _trialSpeed=[];
    private WorkDelta _workDelta;

    // For multipliers depending on relative speed the second Verlet kick
    // is implicit. Hold drift positions and pre-kick speeds fixed. Reject
    // the whole candidate on non-convergence rather than reducing h silently.
    private void SolveFinalKick(V[] x,V[] half,V[] a,double time,double h)
    {
        int n=Bodies.Count;
        if(_trialSpeed.Length<n)_trialSpeed=new V[n];
        for(int i=0;i<n;i++)_trialSpeed[i]=half[i]+a[i]*h;
        for(int it=0;it<24;it++){
            Forces(x,_trialSpeed,a,time,false);
            bool done=true;
            for(int i=0;i<n;i++){
                var next=half[i]+a[i]*h;
                if(!double.IsFinite(next.L2))throw new SimulationFault("速度公式的迭代值溢出，请检查公式并减小步长。");
                if((next-_trialSpeed[i]).L2>1e-28*Math.Max(1,next.L2))done=false;
                _trialSpeed[i]=next;
            }
            if(done)return;
        }
        throw new SimulationFault("速度公式在 24 次迭代内未收敛，已保留上一步。请减小步长或减弱速度项。");
    }
    internal double InternalEnergy()
    {
        if(Tree||!Law.StaticPower)return double.NaN;
        double energy=Measure(false).Kinetic;
        for(int i=0;i<Bodies.Count;i++){
            var a=Bodies[i];if(a.Mode!=Gravity.Mutual)continue;
            for(int j=i+1;j<Bodies.Count;j++){
                var b=Bodies[j];if(b.Mode!=Gravity.Mutual)continue;
                int sign=Law.Sign(a,b);
                if(sign!=0)energy+=sign*a.Mass*b.Mass*Law.Potential((a.R-b.R).Length);
            }
        }
        return energy;
    }
    public EnergyBalance? Balance()
    {
        if(Orbit.Work is not {} log)return null;
        double energy=InternalEnergy(),change=energy-log.Energy0;
        double drive=0;
        foreach(var b in Bodies)if(b.Mode==Gravity.Mutual)
            drive+=b.Mass*(Law.Field+Law.Extra(b.Id)).Dot(b.U);
        double loss=-2*Law.Drag*Measure(false).Kinetic;
        double residual=change-log.Work+log.Dissipated;
        if(!double.IsFinite(residual+energy+drive+loss))return null;
        return new(energy,change,log.Dissipated,log.Work,residual,loss,drive);
    }
    // A read-only preflight for a draft. A disabled or out-of-range pair
    // cannot trigger an irrelevant singular expression.
    public void Preflight(Law draft)
    {
        draft.Validate();
        var ids=Bodies.Select(b=>b.Id).ToHashSet();
        draft.CheckTargets(ids,Planar);
        var test=Copy(false);
        test.Law=draft.Copy();
        test.RestartSegment();
        test.Prepare(Dt);
    }
}
