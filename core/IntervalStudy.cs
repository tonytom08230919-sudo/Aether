using System.Text.Json.Serialization;

namespace Aether.Physics;

// The CSV and the in-app study use the very same replay. A segment starts from
// a post-edit snapshot and ends before the next one. No integration crosses an edit.
public sealed record IntervalStudy(double RequestedFrom,double RequestedTo,Units Units,string Model,
    IntervalSegment[] Segments,bool Refined)
{
    public int Version=>2;
    public int Rows=>Segments.Sum(s=>s.Points.Count);
    public long CommonSteps=>Segments.Sum(s=>s.LastStep-s.FirstStep);
    public double FirstTime=>Segments[0].FirstTime;
    public double LastTime=>Segments[^1].LastTime;
    public const int MaxRows=240000;
    public const int MaxSteps=2_000_000;

    public static IntervalStudy Run(Experiment experiment,double from,double to,int stride=0,
        bool refine=false,CancellationToken token=default)
    {
        var timeline=experiment.Now;
        if(!double.IsFinite(from)||!double.IsFinite(to)||from<timeline.Frames[0].Time||to>timeline.Time||from>to)
            throw new SimulationFault("请选择保留历史内的起止时刻。");
        if(stride is <0 or >MaxSteps)throw new SimulationFault("请检查采样步数。");
        var start=timeline.Frames.FindLastIndex(f=>f.Time<=from);
        var anchors=timeline.Frames.Skip(start).TakeWhile(f=>f.Time<=to)
            .Where((f,i)=>i==0||f.Edited).ToArray();
        var segments=new List<IntervalSegment>();
        long work=0;
        int steps=0,rows=0;
        for(int i=0;i<anchors.Length;i++){
            token.ThrowIfCancellationRequested();
            var frame=anchors[i];
            double next=i+1<anchors.Length?anchors[i+1].Time:double.PositiveInfinity;
            var group=Timeline.Snapshot(frame.Worlds);
            var first=group[0];
            int spacing=stride==0?Math.Max(1,group.Min(w=>w.SampleEvery)):stride;
            long cost=group.Sum(w=>(long)Math.Max(1,w.Bodies.Count)*Math.Max(1,w.SourceCount));
            void Advance(World[] target)
            {
                token.ThrowIfCancellationRequested();
                work+=cost;
                if(work>350_000_000||target==group&&++steps>MaxSteps)
                    throw new SimulationFault("复算量过大，请缩短区间或选择较小的系统。");
                Timeline.Advance(target,false);
            }
            // Use actual accumulated timestamps (including non-binary dt). Do
            // not round the requested start down to a sample outside the range.
            while(first.Time<from&&first.Time<next)Advance(group);
            if(first.Time>=next||first.Time>to)continue;
            var seed=Timeline.Snapshot(group);
            var fine=refine?Timeline.Snapshot(group):null;
            if(fine!=null)foreach(var w in fine)w.Dt*=.5;
            var segment=new IntervalSegment(segments.Count,seed,spacing);
            long lastWritten=-1;
            void Capture()
            {
                foreach(var g in group){
                    if(++rows>MaxRows)throw new SimulationFault("数据表过长，请增加采样间隔或缩短区间。");
                    segment.Points.Add(IntervalPoint.Measure(g));
                }
                lastWritten=first.Steps;
            }
            void RecordPeri(int j)
            {
                var list=group[j].Orbit.Peri;
                if(list.Count==0)return;
                var p=list[^1];
                if(p.Time<segment.FirstTime||p.Time>to||p.Time>=next)return;
                var events=segment.Events[j];
                if(events.Count==0||events[^1].N!=p.N)events.Add(p);
            }
            Capture();
            for(int j=0;j<group.Length;j++)RecordPeri(j);
            while(first.Time+first.Dt<=to&&first.Time+first.Dt<next){
                Advance(group);
                if(fine!=null){Advance(fine);Advance(fine);}
                for(int j=0;j<group.Length;j++){
                    // An impact starts a new log without a saved edit anchor.
                    // Do not silently compare unlike bodies or mix reference energies.
                    if(group[j].Orbit.StartTime!=seed[j].Orbit.StartTime||
                       fine!=null&&fine[j].Orbit.StartTime!=seed[j].Orbit.StartTime)
                        throw new SimulationFault("区间内发生接触并重置了观测对象，请在接触前后分别复算。");
                    RecordPeri(j);
                }
                if((first.Steps-segment.FirstStep)%spacing==0)Capture();
            }
            if(lastWritten!=first.Steps)Capture();
            segment.Complete(group,fine);
            segments.Add(segment);
        }
        if(segments.Count==0)throw new SimulationFault("区间内没有完整的积分时刻，请扩大范围。");
        return new(from,to,experiment.Units.Copy(),experiment.Model,segments.ToArray(),refine);
    }
}

public sealed class IntervalSegment(int index,World[] seed,int stride)
{
    public int Index {get;}=index;
    public World[] Seed {get;}=seed;
    public int Stride {get;}=stride;
    public long FirstStep=>Seed[0].Steps;
    public double FirstTime=>Seed[0].Time;
    public long LastStep {get;private set;}
    public double LastTime {get;private set;}
    public IntervalDifference[] Differences {get;private set;}=[];
    [JsonIgnore] public List<IntervalPoint> Points {get;}=[];
    [JsonIgnore] public List<Periapsis>[] Events {get;}=seed.Select(_=>new List<Periapsis>()).ToArray();
    internal void Complete(World[] group,World[]? fine)
    {
        LastTime=group[0].Time;LastStep=group[0].Steps;
        if(fine==null||FirstStep==LastStep)return;
        Differences=group.Select((w,i)=>{
            var g=fine[i];
            if(Math.Abs(w.Time-g.Time)>Math.Max(Math.Abs(w.Time)*1e-9,w.Dt*.0001))
                throw new SimulationFault("半步复算的时钟偏差过大，请缩短区间。");
            double dr=0,du=0;
            for(int k=0;k<w.Bodies.Count;k++){
                dr=Math.Max(dr,(w.Bodies[k].R-g.Bodies[k].R).Length);
                du=Math.Max(du,(w.Bodies[k].U-g.Bodies[k].U).Length);
            }
            if(!double.IsFinite(dr+du))throw new SimulationFault("步长差超出有限数值范围。");
            return new IntervalDifference(w.Name,dr,du);
        }).ToArray();
    }
}

public sealed record IntervalDifference(string Group,double Position,double Velocity);
public sealed record IntervalPoint(long Step,double Time,string Group,int? Origin,int? Target,
    V? R,V? U,Measures Totals,double Error,EnergyBalance? Balance)
{
    public static IntervalPoint Measure(World w)
    {
        var a=w.PairOrigin;var b=w.PairTarget;
        var m=w.Measure();
        return new(w.Steps,w.Time,w.Name,a?.Id,b?.Id,b?.R-a?.R,b?.U-a?.U,m,w.Orbit.RelativeError(m),w.Balance());
    }
}
