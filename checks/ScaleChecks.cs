using System.IO.Compression;
using System.Text.Json;
using Aether.Physics;

internal static class ScaleChecks
{
    private static void Require(bool value,string message="scale check")
    {
        if(!value)throw new InvalidDataException(message);
    }
    private static void Advance(Experiment e,int n){for(int i=0;i<n;i++)e.Advance();}
    private static bool Identical(World a,World b)=>a.Steps==b.Steps&&a.Time==b.Time&&a.Tree==b.Tree&&
        a.Opening==b.Opening&&a.Quadrupole==b.Quadrupole&&a.Bodies.Count==b.Bodies.Count&&
        a.Bodies.Zip(b.Bodies).All(p=>p.First.Id==p.Second.Id&&p.First.R==p.Second.R&&p.First.U==p.Second.U&&
        p.First.Name==p.Second.Name&&p.First.Mass==p.Second.Mass&&p.First.Color==p.Second.Color);
    public static void Register(Action<string,Action> test)
    {
        test("opening scan reuses the exact direct reference, honors both error bounds, and never mutates the solver",()=>{
            var world=Presets.Cluster(2048,42).Main;
            var basis=world.Copy();
            var scan=world.Scan(OpeningScan.Candidates,6000);
            Require(scan.Length==6&&scan.All(r=>r.Targets==2048&&r.DirectMs==scan[0].DirectMs));
            foreach(var row in scan){
                var one=world.Audit(row.Opening,6000);
                Require(one.RelativeRms==row.RelativeRms&&one.P95Relative==row.P95Relative);
            }
            Require(OpeningScan.Suggest(scan,0,0)==null&&OpeningScan.Suggest(scan,1,1)!.Opening==.85);
            Require(OpeningScan.Suggest(scan,1,scan[1].P95Relative)!.Opening==.30);
            Require(OpeningScan.Suggest(scan,scan[2].RelativeRms,1)!.Opening==.40);
            bool cancelled=false;
            try{world.Scan([.3],stop:new CancellationToken(true));}catch(OperationCanceledException){cancelled=true;}
            Require(cancelled&&Identical(world,basis));
            world.Law.G=0;Require(OpeningScan.Suggest(world.Scan([.55]),1,1)==null);
        });
        test("weak resultant refinement caps outliers in dense fixtures and preserves unselected targets",()=>{
            foreach(bool flat in new[]{true,false})foreach(int seed in new[]{42,911,8457}){
                var w=Presets.Cluster(6000,seed,flat).Main;
                int count=0,deep=0;
                var report=w.Audit(.55,6000,trace:(_,_,after,before,level)=>{
                    if(level==1)Require(after==before);
                    else{Require(level==2||level==4);count++;if(level==4)deep++;}
                });
                Require(count==report.Refined&&deep==report.DeepRefined&&count>0&&count<1200);
                Require(report.PeakRelative<.03&&report.RelativeRms<.002,"6000-body snapshot");
                if(flat)Require(report.PeakRelative<report.InitialPeakRelative);
                var mono=w.Audit(.55,6000,quadrupole:false);
                Require(mono.Refined==0&&mono.InitialPeakRelative==mono.PeakRelative);
            }
        });
        test("softened quadrupoles, two geometries, three openings and a second seed",()=>{
            foreach(bool planar in new[]{false,true})foreach(int seed in new[]{42,911}){
                var w=Presets.Cluster(768,seed,planar).Main;
                var a=w.Audit(.55);var mono=w.Audit(.55,quadrupole:false);
                Require(a.Targets==768&&a.RelativeRms<.002&&a.RelativeRms<.28*mono.RelativeRms&&a.P95Relative<.01);
                Require(w.Audit(.30).RelativeRms<a.RelativeRms&&a.RelativeRms<w.Audit(.80).RelativeRms);
                Require(w.Audit(.55,64).NetResidual<0&&a.NetResidual>=0&&w.Steps==0);
                var copy=w.Copy();copy.Quadrupole=false;copy.Invalidate();
                var expected=copy.Copy();
                for(int i=0;i<15;i++){copy.Step();expected.Step();}
                Require(Identical(copy,expected)&&copy.Bodies[8].R!=w.Bodies[8].R);
            }
        });
        test("only mutual masses source the tree, zero field, excluded targets and coincident leaves",()=>{
            var w=Presets.Cluster(320,501,true).Main;
            var r=w.Copy();
            var p=Presets.NewBody(Kind.Probe);
            p.R=new(.25,1.5);p.Mass=1e8;w.Add(p);
            var ghost=p.Copy();ghost.Mode=Gravity.None;ghost.Id=0;w.Add(ghost);
            w.RestartSegment();var a=w.Audit(.55);
            Require(a.Sources==320&&a.Targets==321&&a.RelativeCount==321&&a.Count==322);
            for(int k=0;k<16;k++){w.Step();r.Step();}
            Require(w.Bodies.Take(320).Zip(r.Bodies).All(x=>x.First.R==x.Second.R&&x.First.U==x.Second.U));
            Require(ghost.U==default&&p.U!=default);
            w.Law.G=0;w.Law.Soft=0;w.Bodies[0].R=w.Bodies[1].R;w.RestartSegment();
            var zero=w.Audit(.55);Require(zero.PeakAbsolute==0&&zero.RelativeCount==0&&zero.RelativeRms<0);
            w.Step();
            w.Law.G=1;w.Bodies[0].R=w.Bodies[1].R;w.RestartSegment();
            try{w.Step();throw new Exception("accepted unsoftened overlap");}catch(SimulationFault){}
            w.Law.Soft=.015;
            for(int i=0;i<65;i++)w.Bodies[i].R=V.I;
            w.RestartSegment();w.Step();w.Validate();
            try{w.Audit(double.NaN);throw new Exception("accepted NaN opening");}catch(ArgumentOutOfRangeException){}
        });
        test("same-state three-way replay, no source mutation, cancel and incompatible inputs",()=>{
            var e=Presets.Cluster(256,42,true);Advance(e,43);
            var w=e.Main;
            var before=JsonSerializer.Serialize(e);
            var s=ScaleStudy.Run(w,.55,true);
            Require(s.Targets==256&&s.Steps==48&&s.StepGap.SpeedRms>0&&s.OpeningGap.SpeedRms>0);
            Require(s.CombinedGap.PositionRms<=s.OpeningGap.PositionRms+s.StepGap.PositionRms);
            try{ScaleStudy.Run(w,.4,true,new CancellationToken(true));throw new Exception("ignored cancellation");}
            catch(OperationCanceledException){}
            Require(before==JsonSerializer.Serialize(e));
            w.Law.P=2.001;
            try{ScaleStudy.Run(w,.55,true);throw new Exception("accepted non-Newtonian law");}catch(SimulationFault){}
        });
        test("optimized reciprocal loop agrees exactly with the general integrator and records close passages",()=>{
            var w=Presets.Cluster(200,49).Main;w.Tree=false;
            w.Bodies[6].R=w.Bodies[3].R+new V(.0006,0);w.Bodies[6].U=w.Bodies[3].U+new V(-1,0);
            w.RestartSegment();
            var other=w.Copy();other.Law.SignedPairs=true;other.RestartSegment();
            for(int k=0;k<48;k++){w.Step();other.Step();}
            Require(w.Events.Any(p=>p.Kind=="近遇")&&w.Events.SequenceEqual(other.Events)&&Identical(w,other));
        });
        test("compact body blocks restore independent histories, binary vectors and corrected attributes",()=>{
            var e=Presets.Cluster(2048,177);Advance(e,21);
            e.Edit(w=>{var b=w.Bodies[17];b.Mass=2e-5;b.Color="de3fb8";b.Spin=-.8;b.Surface=Kind.Gas;},"test");
            Advance(e,5);e.BranchAt(e.Main.Time,"镜像");
            e.Edit(w=>{w.Quadrupole=false;w.Bodies[18].Name="新名字";},"monopole");
            string path="artifacts/check-files/blocks.aether";ProjectFile.Save(path,e);
            var s=ProjectFile.Read(path);
            Require(Identical(e.Main,s.Main)&&Identical(e.Branches[0].Worlds[0],s.Branches[0].Worlds[0]));
            Require(!s.Main.Quadrupole&&s.Branches[0].Worlds[0].Quadrupole&&s.Main.Bodies[17].Surface==Kind.Gas);
            Advance(s,3);Advance(e,3);Require(Identical(e.Main,s.Main));
            var original=s.Branches[0].Worlds[0].Bodies[17];s.Main.Bodies[17].Color="000000";
            Require(original.Color=="de3fb8"&&s.Now.Frames[0].Worlds[0].Bodies[17].Color=="de3fb8");
            using var file=File.OpenRead(path);file.Position=9;
            using var gzip=new GZipStream(file,CompressionMode.Decompress);
            var raw=new StreamReader(gzip).ReadToEnd();
            Require(raw.Contains("\"Basis\":0"));
            foreach(var broken in new[]{raw.Replace("\"Basis\":0","\"Basis\":999"),raw.Replace("\"Format\":"+Experiment.CurrentFormat,"\"Format\":3"),
                     raw.Replace("\"State\":\"","\"State\":\"AAAA")}){
                using(var output=File.Create(path+".invalid")){
                    output.Write("AETHER01\n"u8);
                    using var z=new GZipStream(output,CompressionLevel.Fastest);z.Write(System.Text.Encoding.UTF8.GetBytes(broken));
                }
                try{ProjectFile.Read(path+".invalid");throw new Exception("accepted malformed block");}catch(InvalidDataException){}
            }
        });
        test("camera color, falloff, exposure and a previous branch are independent",()=>{
            var e=Presets.Make("eight",true);e.View.Art.Enabled=true;e.View.Art.Palette=6;
            e.View.Art.Shadow="cbd0de";e.BranchAt(0,"color");e.View.Art.Shadow="ffaa48";
            e.SwitchTimeline(0);Require(e.View.Art.Shadow=="cbd0de");
            e.View.Art.Fade=double.NaN;
            try{e.Validate();throw new Exception("NaN fade accepted");}catch(ArgumentException){}
            e.View.Art.Fade=0;e.View.Art.Shadow="#bad";
            try{e.Validate();throw new Exception("bad swatch accepted");}catch(ArgumentException){}
            e.View.Art.Shadow="ff503b";e.View.Art.ParticleLight=double.NaN;
            try{e.Validate();throw new Exception("invalid particle brightness");}catch(ArgumentException){}
            var old=JsonSerializer.Deserialize<ArtStyle>("{}");
            Require(old!.ParticleLight==1&&Presets.Art("lace",false).View.Art.ParticleLight==1);
        });
    }
    // The large fixtures are generated explicitly. Keep normal developer tests fast.
    public static void Evidence(string dir)
    {
        Directory.CreateDirectory(dir);
        void Save(string key,object data)=>File.WriteAllText(Path.Combine(dir,key+".json"),JsonSerializer.Serialize(data));
        foreach(bool planar in new[]{true,false})foreach(int n in new[]{64,768,2048,6000}){
            string key=$"cluster-{(planar?2:3)}d-{n}";
            var exp=Presets.Cluster(n,42,planar);var w=exp.Main;
            var starts=w.Bodies.Select(b=>new{b.Id,b.Mass,b.R,b.U}).ToArray();
            var vectors=new List<object>();
            var audits=new[]{w.Audit(.55,n,false),w.Audit(.30,n),w.Audit(.55,n,true,
                trace:(id,reference,approximate,initial,level)=>vectors.Add(new{id,reference,approximate,initial,level})),w.Audit(.80,n)};
            var review=ScaleStudy.Run(w,.55,true);
            var direct=w.Copy(false);direct.Tree=false;direct.RestartSegment();
            var refined=direct.Copy(false);refined.Dt*=.5;refined.RestartSegment();
            var previous=direct.Copy(false);previous.Dt=1d/128;previous.RestartSegment();
            var end=new List<object>();
            object Positions(World g)=>g.Bodies.Select(b=>new{b.R,b.U}).ToArray();
            for(int i=1;i<=review.Steps;i++){
                exp.Advance();direct.Step(false);refined.Step(false);refined.Step(false);
                if(i==1||i==review.Steps||i==review.Steps/2)end.Add(new{step=i,time=w.Time,
                    tree=Positions(w),direct=Positions(direct),half=Positions(refined)});
            }
            Require(ScaleStudy.Compare(w,direct)==review.OpeningGap&&ScaleStudy.Compare(direct,refined)==review.StepGap,key);
            while(previous.Time<w.Time)previous.Step(false);
            Require(previous.Time==w.Time,"old and new steps reach same horizon");
            var legacy=Positions(previous);
            var follow=new List<object>();
            if(n>=768){
                foreach(double t in new[]{.25,.5,1,2}){
                    while(w.Time<t)exp.Advance();
                    var measured=w.Audit(w.Opening,n);
                    var m=w.Measure(false);
                    follow.Add(new{w.Time,w.Steps,measured,momentum=(m.Momentum-w.Orbit.Momentum0).Length,
                        angular=(m.Angular-w.Orbit.Angular0).Length});
                }
            }
            Save(key,new{planar,n,w.Seed,w.Dt,w.Law.G,w.Law.Soft,starts,vectors,audits,review,end,legacy,follow});
            Console.WriteLine($"PASS {key} rms {audits[2].RelativeRms:G4}, dR {review.OpeningGap.PositionRms:G4}, dt {review.StepGap.PositionRms:G4}");
        }
        var belt=Presets.Make("belt",false,42,60000);
        var twins=Presets.Make("belt",false,42,1);
        twins.Edit(w=>w.Bodies.RemoveAt(2),"remove passive");
        var indices=new[]{0,1,2,5,101,511,9003,15797,39010,57002,60001};
        object Capture()=>new{belt.Main.Steps,belt.Main.Time,values=indices.Select(i=>{
            var b=belt.Main.Bodies[i];return new{b.Id,b.Mode,b.Mass,b.R,b.U};
        }).ToArray()};
        var captures=new List<object>{Capture()};
        for(int i=1;i<=256;i++){
            belt.Advance();twins.Advance();
            Require(belt.Main.Bodies.Take(2).Zip(twins.Main.Bodies).All(p=>p.First.R==p.Second.R&&p.First.U==p.Second.U),"back reaction");
            if(i%32==0)captures.Add(Capture());
        }
        var state=belt.Main.Copy();belt.BranchAt(belt.Main.Time,"六万粒子 · 副本");
        belt.Edit(w=>w.Bodies[60001].U+=new V(0,.1),"change last particle");
        Advance(belt,6);
        string path=Path.Combine(dir,"belt.aether");ProjectFile.Save(path,belt);
        var loaded=ProjectFile.Read(path);
        Require(Identical(loaded.Main,belt.Main)&&Identical(loaded.Branches[0].Worlds[0],state));
        Advance(loaded,12);Advance(belt,12);Require(Identical(belt.Main,loaded.Main));
        using var input=File.OpenRead(path);input.Position=9;
        using var unzip=new GZipStream(input,CompressionMode.Decompress);
        long expanded=0;var scratch=new byte[65536];int length;
        while((length=unzip.Read(scratch))>0)expanded+=length;
        Save("belt",new{count=60000,sources=2,noBackReactionSteps=256,continuedSteps=12,splitStep=state.Steps,
            state.Seed,state.Dt,expanded,bytes=input.Length,captures,frames=belt.Branches[0].Frames.Count});
        Console.WriteLine($"PASS 60000 probes, compact archive {input.Length} bytes / expanded {expanded} bytes");
    }
}
