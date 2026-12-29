using System.Diagnostics;

namespace Aether.Physics;

// Paired, warmed measurements of the same physical interval. A scan times a
// single-threaded force snapshot. This study exercises the normal stepper,
// including the native parallel path, event handling and observation samples.
public sealed record StepTiming(double RehearsalMs,double[] Milliseconds,double Median,double SimulatedPerSecond)
{
    public double Spread=>Milliseconds.Max()/Milliseconds.Min()-1;
}
public sealed record SolverStudy(double Start,double End,double H,int Warmup,int Steps,int Targets,
    double Theta,bool Quadrupole,StepTiming Direct,StepTiming Tree,StateGap Gap)
{
    public static int SuggestedSteps(World w)
    {
        long pairs=(long)w.SourceCount*w.Bodies.Count;
        if(pairs>48_000_000)return 0;
        if(w.Bodies.Count>10000)return 16;
        return pairs switch{>9_000_000=>12,>2_000_000=>24,>50_000=>48,>4096=>96,_=>384};
    }

    public static SolverStudy Run(World world,double theta,bool quadrupole,CancellationToken stop=default)
    {
        stop.ThrowIfCancellationRequested();
        if(world.Bodies.Count<2||world.SourceCount==0||!world.Law.Standard||world.Law.P!=2||
           world.Law.SignedPairs||!(theta is >=.05 and <=1))
            throw new SimulationFault("本机测速需要纯平方反比引力和至少一个双向引力源。");
        int n=SuggestedSteps(world);
        if(n==0)throw new SimulationFault("当前规模的逐对计算量过大，请先用较小的副本测速。");
        const int warmup=2,repeats=3;
        // Preserve a full unscored pass for each method. The first visit to a
        // solver may trigger JIT optimizations well after its first two steps.
        var direct=new double[repeats+1];var tree=new double[repeats+1];
        World TimeOne(bool approximate,int round){
            stop.ThrowIfCancellationRequested();
            var w=world.Copy(false);
            w.Tree=approximate;w.Opening=theta;w.Quadrupole=quadrupole;w.Contact=Contact.Ignore;
            w.RestartSegment();
            for(int i=0;i<warmup;i++){stop.ThrowIfCancellationRequested();w.Step();}
            var start=Stopwatch.GetTimestamp();
            for(int i=0;i<n;i++){stop.ThrowIfCancellationRequested();w.Step();}
            double elapsed=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if(!(elapsed>0&&double.IsFinite(elapsed)))throw new SimulationFault("计时分辨率不足，请重试。");
            (approximate?tree:direct)[round]=elapsed/n;
            return w;
        }
        StepTiming Summary(double[] all){
            var ms=all[1..];
            double median=ms.Order().ElementAt(repeats/2);
            return new(all[0],ms,median,world.Dt*1000/median);
        }
        StateGap? gap=null;double end=0;
        for(int round=0;round<=repeats;round++){
            bool treeFirst=round%2==0;
            var a=TimeOne(treeFirst,round);var b=TimeOne(!treeFirst,round);
            if(a.Steps!=b.Steps||a.Time!=b.Time)throw new SimulationFault("两路测速未对齐。");
            var next=ScaleStudy.Compare(a,b);
            if(gap!=null&&gap!=next)throw new SimulationFault("重复测速的轨道结果不一致。");
            gap=next;end=a.Time;
        }
        stop.ThrowIfCancellationRequested();
        return new(world.Time,end,world.Dt,warmup,n,world.Bodies.Count(b=>b.Mode!=Gravity.None),
            theta,quadrupole,Summary(direct),Summary(tree),gap!);
    }
}
