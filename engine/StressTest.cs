using Godot;
using Aether.Physics;
using System.Diagnostics;
namespace Aether;

public partial class Main
{
    private IEnumerable<int> StressTest()
    {
        var win=GetWindow();
        var target=new Vector2I(2560,1440);
        win.Borderless=true;win.Size=target;
        yield return 8;
        var texture=GetViewport().GetTexture();
        var monitor=win.CurrentScreen;var desktop=DisplayServer.ScreenGetSize(monitor);
        var scale=DisplayServer.ScreenGetScale(monitor);
        bool Stable()=>win.Size==target&&Size==target&&texture.GetSize()==target&&monitor==win.CurrentScreen&&
            scale==DisplayServer.ScreenGetScale(monitor)&&desktop==DisplayServer.ScreenGetSize(monitor);
        AssertUi(Stable(),"2560 × 1440 client, viewport and texture");
        var rows=new List<object>();
        var traces=new Dictionary<string,List<double>>();
        var cases=new (string mode,int n)[]{("pair",8),("pair",64),("pair",256),("pair",768),("pair",2048),("pair",6000),
            ("tree",768),("tree",2048),("tree",6000),
            ("disc",6000),("belt",2048),("belt",10000),("belt",60000)};
        bool studio=_demo=="artperf";
        if(studio)cases=Presets.Plates.Select((plate,n)=>(plate.Id,n)).ToArray();
        double duration=double.TryParse(Arg("duration","3"),out var d)?Math.Clamp(d,1.5,60):3;
        using var proc=Process.GetCurrentProcess();
        foreach(var (mode,n) in cases){
            Pause();
            var s=studio?Presets.Art(mode):mode=="belt"?Presets.Make("belt",false,42,n):Presets.Cluster(n,42,mode=="disc");
            if(mode=="pair"){
                s.Edit(w=>w.Tree=false,"逐对直接计算");
                s.Now=Timeline.From(s.Worlds,"直算");
            }
            var audit=s.Main.Tree?s.Main.Audit(s.Main.Opening,n):null;
            Load(s,false);
            double azimuth=View.Yaw,elevation=View.Elevation,extent=Span;
            _mouse=new(-1,-1);View.Quality=1;_dirty=true;
            var startup=Stopwatch.GetTimestamp();
            do{yield return 1;}while(Stopwatch.GetElapsedTime(startup).TotalSeconds<Math.Min(3,duration*.5));
            var clock=new FrameIntervals();
            double elapsed=0,simStart=W.Time;long steps=W.Steps;
            int previous=-1;bool unchanged=Stable();
            long last=steps;var commits=new List<int>();
            var times=clock.Milliseconds;
            while(elapsed<duration){
                elapsed=clock.Record();
                if(times.Count>0)commits.Add((int)(W.Steps-last));
                last=W.Steps;
                if((int)elapsed!=previous){previous=(int)elapsed;unchanged&=Stable();}
                if(elapsed>=duration)break;
                View.Yaw=studio?azimuth+.26*Math.Sin(elapsed*.6):elapsed*.31;
                View.Elevation=studio?elevation+.09*Math.Sin(elapsed*.5):.72+.38*Math.Sin(elapsed);_dirty=true;
                Span=(studio?extent:mode=="belt"?4.2:4.7)*(1+.09*Math.Sin(elapsed*.79));
                yield return 1;
            }
            Pause();
            AssertUi(clock.Complete,mode+" recorded every frame interval");
            var key=studio?mode:mode+"-"+n;
            var ordered=times.OrderBy(z=>z).ToArray();
            double Q(double p)=>ordered[(int)Math.Ceiling(ordered.Length*p)-1];
            proc.Refresh();
            traces[key]=times;
            var finalAudit=W.Tree?W.Audit(W.Opening,n):null;
            rows.Add(new{experiment=key,planar=W.Planar,sources=W.SourceCount,passive=W.Bodies.Count(b=>b.Mode==Gravity.Passive),
                retained=W.Tracks.Sum(t=>t.Points.Count),ribbons=UseRibbons&&View.ShowTracks,
                initialStep=steps,finalStep=W.Steps,initialTime=simStart,finalTime=W.Time,opening=W.Tree?W.Opening:0,
                tree=W.Tree,quadrupole=W.Tree&&W.Quadrupole,seed=W.Seed,soft=W.Law.Soft,pauses=clock.Pauses,
                elapsedTicks=clock.ElapsedTicks,peakMiB=proc.PeakWorkingSet64/1048576.0,unchanged,
                batched=_cosmos.Batched,seconds=elapsed,frames=times.Count,fps=times.Count/elapsed,median=Q(.5),p95=Q(.95),p99=Q(.99),max=ordered[^1],
                requested=s.Speed,actual=(W.Time-simStart)/elapsed,h=W.Dt,steps=W.Steps-steps,workingMiB=proc.WorkingSet64/1048576.0,audit,finalAudit});
            Evidence("timings",traces);
            Evidence(key+"-steps",commits);
            Evidence("scale",new{gpu=RenderingServer.GetVideoAdapterName(),resolution=Size.ToString(),display=desktop.ToString(),
                dpi=DisplayServer.ScreenGetDpi(monitor),scale,renderer=RenderingServer.GetCurrentRenderingMethod(),
                client=win.Size.ToString(),texture=texture.GetSize().ToString(),quality=View.Quality,
                cores=System.Environment.ProcessorCount,frequency=Stopwatch.Frequency,rows});
            AssertUi(unchanged&&Stable()&&W.Time-simStart==(W.Steps-steps)*W.Dt&&commits.Sum()==W.Steps-steps,
                key+" stable surface and complete fixed-step accounting");
            AssertUi(W.Steps>steps&&_toast==""&&_fault==""&&_cosmos.Projected.Count>0,key);
            if(n>=6000||studio){yield return 3;Still(key);}
        }
    }
}
