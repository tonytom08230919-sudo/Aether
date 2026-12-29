namespace Aether.Physics;

// Frozen-force comparison and finite-horizon replay answer different
// questions. Each integration is fresh, has no contacts, and keeps the same
// softening. The half step is a convergence check, not an exact solution.
public sealed record StateGap(double PositionRms,double PositionMax,double SpeedRms,double SpeedMax);
public sealed record ScaleStudy(double Start,double H,int Steps,int Targets,double Theta,bool Quadrupole,
    StateGap OpeningGap,StateGap StepGap,StateGap CombinedGap,double MomentumDrift,double AngularDrift)
{
    public static int SuggestedSteps(World w)
    {
        long product=(long)w.SourceCount*w.Bodies.Count;
        return product switch{>48_000_000=>0,>9_000_000=>4,>2_000_000=>8,<=4096=>768,_=>48};
    }
    public static StateGap Compare(World a,World b)
    {
        if(a.Bodies.Count!=b.Bodies.Count||a.Bodies.Count==0)throw new ArgumentException("对照天体数量不一致。");
        double r=0,v=0,maxR=0,maxV=0;int count=0;
        for(int i=0;i<a.Bodies.Count;i++){
            var x=a.Bodies[i];var y=b.Bodies[i];
            if(x.Id!=y.Id||x.Mode!=y.Mode)throw new ArgumentException("对照天体身份不一致。");
            if(x.Mode==Gravity.None)continue;
            var dr=(x.R-y.R).L2;var dv=(x.U-y.U).L2;
            r+=dr;v+=dv;maxR=Math.Max(maxR,dr);maxV=Math.Max(maxV,dv);count++;
        }
        if(count==0||!double.IsFinite(r+v))throw new SimulationFault("没有可以比较的有限读数。");
        return new(Math.Sqrt(r/count),Math.Sqrt(maxR),Math.Sqrt(v/count),Math.Sqrt(maxV));
    }
    public static ScaleStudy Run(World world,double theta,bool quadrupole,CancellationToken stop=default)
    {
        int n=SuggestedSteps(world);
        if(n==0)throw new SimulationFault("短程逐对复算工作量过大。请先在较小的星团上比较，或用快照抽检。");
        if(world.Bodies.Count<2||world.SourceCount==0||!world.Law.Standard||world.Law.SignedPairs||world.Law.P!=2||
           !(theta is >=.05 and <=1))throw new SimulationFault("短程复核需要纯平方反比引力和至少一个引力源。");
        World Start(bool tree,double h){
            stop.ThrowIfCancellationRequested();
            var w=world.Copy(false);
            w.Dt=h;w.Contact=Contact.Ignore;w.Tree=tree;w.Opening=theta;w.Quadrupole=quadrupole;
            w.RestartSegment();return w;
        }
        var coarse=Start(false,world.Dt);var fine=Start(false,world.Dt*.5);
        var approx=Start(true,world.Dt);
        var initial=approx.Measure(false);
        for(int i=0;i<n;i++){
            stop.ThrowIfCancellationRequested();coarse.Step(false);
            stop.ThrowIfCancellationRequested();fine.Step(false);
            stop.ThrowIfCancellationRequested();fine.Step(false);
            stop.ThrowIfCancellationRequested();approx.Step(false);
        }
        var totals=approx.Measure(false);
        return new(world.Time,world.Dt,n,world.Bodies.Count(b=>b.Mode!=Gravity.None),theta,quadrupole,
            Compare(approx,coarse),Compare(coarse,fine),Compare(approx,fine),
            (totals.Momentum-initial.Momentum).Length,(totals.Angular-initial.Angular).Length);
    }
}
