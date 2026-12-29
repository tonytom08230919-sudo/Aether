using Aether.Physics;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.Intrinsics;
using System.Security.Cryptography;
using System.Text.Json;

internal static class DirectChecks
{
    private static void Need(bool ok,string label)
    {
        if(!ok)throw new InvalidDataException(label);
    }
    private static void Same(World a,World b)
    {
        Need(a.Time==b.Time&&a.Steps==b.Steps&&a.Events.SequenceEqual(b.Events),"event order");
        Need(a.Bodies.Count==b.Bodies.Count&&a.Bodies.Zip(b.Bodies).All(q=>
            q.First.Id==q.Second.Id&&q.First.R==q.Second.R&&q.First.U==q.Second.U),"direct trajectories");
    }
    private static World Cluster(int n,bool planar=false)
    {
        var w=Presets.Cluster(n,42,planar).Main;
        w.Tree=false;w.RestartSegment();return w;
    }
    public static void Register(Action<string,Action> test)
    {
        test("paired solver timing uses matching physical intervals, supports cancellation and leaves the source unchanged",()=>{
            var w=Presets.Cluster(651,52).Main;w.Step();
            var before=JsonSerializer.Serialize(w);
            var timed=SolverStudy.Run(w,.70,true);
            Need(timed.Start==w.Time&&timed.End==w.Time+(timed.Steps+timed.Warmup)*w.Dt,"timed interval");
            var a=w.Copy(false);a.Tree=false;a.RestartSegment();
            var b=w.Copy(false);b.Opening=.7;b.RestartSegment();
            for(int i=0;i<timed.Steps+timed.Warmup;i++){a.Step();b.Step();}
            Need(ScaleStudy.Compare(a,b)==timed.Gap,"same endpoints");
            foreach(var t in new[]{timed.Direct,timed.Tree})
                Need(t.RehearsalMs>0&&t.Spread>=0&&t.Milliseconds.Length==3&&t.Milliseconds.All(x=>x>0)&&t.Median==t.Milliseconds.Order().ElementAt(1)&&
                    t.SimulatedPerSecond==w.Dt*1000/t.Median,"timing units");
            try{SolverStudy.Run(w,.5,true,new CancellationToken(true));throw new Exception("ignored cancellation");}
            catch(OperationCanceledException){}
            Need(before==JsonSerializer.Serialize(w),"mutated original");
        });
        test("native SIMD, tail lanes and parallel blocks reproduce scalar trajectories, crossing times and signed gravity",()=>{
            foreach(int n in new[]{127,128,129,255,257,641,771}){
                var a=Cluster(n,n%2==0);
                a.Law.G=n==255?-.8:.82;a.Law.R0=2.485;
                if(n==129||n==771)a.Law.Soft=0;
                var x=a.Bodies[1];var y=a.Bodies[7];
                // Cross the whole encounter slab within one drift.
                y.R=x.R+new V(.35,0);y.U=x.U-new V(.71/a.Dt,0);y.Radius=.009;
                a.RestartSegment();
                // Charge is +1 throughout. Signed pairs force the general scalar integrator.
                var b=a.Copy();b.Law.SignedPairs=true;b.RestartSegment();
                for(int i=0;i<12;i++){
                    var prior=a.Measure();a.Prepare(a.Dt);
                    Need(prior==a.Measure(),"uncommitted energy became visible");
                    a.Commit();b.Step();Same(a,b);
                    Need(Math.Abs(a.Measure().Potential-b.Measure().Potential)<2e-12,"potential drift");
                    Need(a.Measure(false).Potential==0&&a.Measure()==a.Copy(false).Measure(),"cached measurement");
                }
                Need(a.Events.Any(e=>e.Kind=="近遇"&&e.A==x.Id&&e.B==y.Id&&e.Time<a.Dt),"missed swept encounter");
            }
        });
        test("dense encounters keep the first 256 ordered pairs and unsoftened coincidences abort before commit",()=>{
            var a=Cluster(257,true);
            foreach(var body in a.Bodies){body.R=default;body.U=default;}
            a.RestartSegment();var b=a.Copy();b.Law.SignedPairs=true;b.RestartSegment();
            a.Step();b.Step();Same(a,b);
            Need(a.Events.Count(e=>e.Kind=="近遇")==256&&a.Measure()==a.Copy().Measure(),"truncated encounter batch");
            a.Law.Soft=0;a.RestartSegment();
            try{a.Step();throw new Exception("zero distance accepted");}
            catch(SimulationFault ex){Need(ex.Message.Contains("距离为零")&&a.Steps==1,"fault path");}
            a.Law.G=0;a.RestartSegment();a.Step();
            Need(a.Steps==2&&a.Measure().Energy==0,"zero gravity");
        });
        test("large direct restart retains measurements across compact project files and source-mode changes",()=>{
            var e=Presets.Cluster(2048,61);
            e.Edit(w=>w.Tree=false,"逐对");
            for(int i=0;i<11;i++)e.Advance();
            const string path="artifacts/check-files/direct.aether";
            ProjectFile.Save(path,e);var b=ProjectFile.Read(path);
            Same(e.Main,b.Main);
            Need(e.Main.Measure()==b.Main.Measure(),"fresh project measurement");
            for(int i=0;i<9;i++){e.Advance();b.Advance();}
            Same(e.Main,b.Main);
            var w=b.Main;
            w.Bodies[7].Mode=Gravity.Passive;w.RestartSegment();w.Step();
            Need(w.Measure()==w.Copy().Measure()&&w.SourceCount==2047,"stale staged potential");
        });
    }

    // Separate processes exercise hardware widths, a single thread and the scalar fallback.
    // The per-step hash covers every position and velocity. Retain the final snapshot
    // with masses so the energy can also be recomputed without .NET.
    private static string Hash(byte[] data)=>Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
    public static void Run(string folder,string profile)
    {
        Directory.CreateDirectory(folder);
        int bits=Vector512.IsHardwareAccelerated?512:Vector.IsHardwareAccelerated?Vector<double>.Count*64:0;
        int cores=Environment.ProcessorCount;
        var records=new List<object>();
        foreach(var (count,planar,steps) in new (int,bool,int)[]{
            (129,false,64),(257,true,64),(641,false,64),(2048,false,48),(6000,true,24),(6000,false,24)}){
            var w=Cluster(count,planar);
            int dim=planar?2:3;
            if(count==129){w.Law.Soft=0;w.Law.G=.71;w.Law.R0=2.4;}
            if(count==257){w.Law.G=-.42;w.Law.R0=.67;}
            w.RestartSegment();
            var initial=w.Measure();
            using var memory=new MemoryStream();using var writer=new BinaryWriter(memory);
            var samples=new List<double>();
            for(int i=0;i<steps;i++){
                var tick=Stopwatch.GetTimestamp();
                w.Step();var m=w.Measure();
                double elapsed=Stopwatch.GetElapsedTime(tick).TotalMilliseconds;
                if(i>=4)samples.Add(elapsed);
                Need(double.IsFinite(m.Energy),"non-finite energy");
                HorizonChecks.Write(writer,w);
            }
            var measured=w.Measure();Need(measured==w.Copy(false).Measure(),"cached vs reloaded energy");
            var file=$"state-{dim}d-{count}.bin";
            using var state=new MemoryStream();
            using(var snapshot=new BinaryWriter(state)){
                foreach(var b in w.Bodies)snapshot.Write(b.Mass);
                HorizonChecks.Write(snapshot,w);
            }
            var payload=state.ToArray();
            if(profile=="native")File.WriteAllBytes(Path.Combine(folder,file),payload);
            var times=samples.Order().ToArray();
            records.Add(new{count,dim,steps,seed=w.Seed,h=w.Dt,g=w.Law.G,r0=w.Law.R0,epsilon=w.Law.Soft,
                file,state=Hash(payload),path=Hash(memory.ToArray()),events=w.Events.Count,
                log=Hash(JsonSerializer.SerializeToUtf8Bytes(w.Events)),full=Hash(JsonSerializer.SerializeToUtf8Bytes(w)),
                potential=measured.Potential,kinetic=measured.Kinetic,energy0=initial.Energy,
                samples,median=times[(times.Length-1)/2]});
        }
        string assembly=Hash(File.ReadAllBytes(typeof(World).Assembly.Location));
        File.WriteAllText(Path.Combine(folder,profile+".json"),JsonSerializer.Serialize(new{profile,assembly,cores,bits,records}));
        Console.WriteLine($"PASS {profile} {cores} threads / {bits} bit, {records.Count} direct cases");
    }
}
