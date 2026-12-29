using Aether.Physics;
using System.Text.Json;

static class Suite
{
    static string dir="artifacts/evidence";
    static int failed,passed;
    static readonly List<object> reports=[];
    public static void Run()
    {
        Directory.CreateDirectory(dir);Directory.CreateDirectory("artifacts/check-files");
        void Check(bool ok,string reason="assertion failed"){if(!ok)throw new Exception(reason);}
        void Near(double x,double y,double tol=1e-10)=>Check(Math.Abs(x-y)<tol,$"{x:G10} ≠ {y:G10}, tolerance {tol:G4}");
        void Go(Experiment exp,int steps){for(int i=0;i<steps;i++)exp.Advance();}
        void Compare(World a,World b,double tol=1e-13){
            Near(a.Time,b.Time,tol);Check(a.Steps==b.Steps);Check(a.Bodies.Count==b.Bodies.Count);
            for(int i=0;i<a.Bodies.Count;i++){
                Near((a.Bodies[i].R-b.Bodies[i].R).Length,0,tol);
                Near((a.Bodies[i].U-b.Bodies[i].U).Length,0,tol);
            }
        }
        void Case(string name,Action run){
            try{run();passed++;Console.WriteLine($"PASS {name}");reports.Add(new{name,ok=true});}
            catch(Exception ex){failed++;Console.WriteLine("FAIL "+name+" "+ex);reports.Add(new{name,ok=false,detail=ex.Message});}
        }
        AnalysisChecks.Register(Case);
        HistoryChecks.Register(Case);
        PlaybackChecks.Register(Case);
        PairChecks.Register(Case);
        ImpactChecks.Register(Case);
        ImpactSweep.Register(Case);
        BuilderChecks.Register(Case);
        TeachingChecks.Register(Case);
        ForceChecks.Register(Case);
        ScaleChecks.Register(Case);
        DirectChecks.Register(Case);
        ChallengeChecks.Register(Case);
        foreach(var (id,_,_) in Presets.Library){
            Case("scenario / "+id,()=>{
                var e=Presets.Make(id);Go(e,id=="belt"?80:1024);e.Validate();
                string f="artifacts/check-files/"+id+".aether";
                ProjectFile.Save(f,e);
                var s=ProjectFile.Read(f);
                Go(e,12);Go(s,12);
                for(int j=0;j<e.Worlds.Length;j++)Compare(e.Worlds[j],s.Worlds[j]);
            });
        }
        Case("four independent copies, same initial state",()=>{
            var s=Presets.Make("ellipse"); s.Compare([2,2,2,2]);
            var baseline=Presets.Make("ellipse");Go(s,2048);
            foreach(var w in s.Worlds)Compare(s.Main,w);
            s.Active=1;s.Edit(w=>w.Law.P=2.1,"p");s.View.Visible[1]=false;
            for(int j=0;j<8;j++){s.Active=j%4;s.View.Ortho=!s.View.Ortho;s.View.Quality=(j%3);Go(s,128);}
            Go(baseline,3072);
            foreach(int k in new[]{0,2,3})Compare(s.Worlds[k],baseline.Main);
            Check((s.Worlds[1].Bodies[1].R-s.Worlds[0].Bodies[1].R).Length>1e-4);
            s.View.Visible[1]=true;Check(s.Worlds[1].Tracks[0].Points.Count>=80);
        });
        Case("failing candidate does not advance any world",()=>{
            var e=Presets.Make("precession");Go(e,20);var saved=Timeline.Snapshot(e.Worlds);
            e.Worlds[3].Law.Formula="sqrt(-1)";e.Worlds[3].Invalidate();
            bool fault=false;try{e.Advance();}catch(SimulationFault){fault=true;}
            Check(fault);for(int i=0;i<4;i++)Compare(e.Worlds[i],saved[i]);
        });
        Case("inclined versus 2D",()=>{
            var a=Presets.Binary(2.001,true);var b=Presets.Binary(2.001);
            foreach(var z in b.Bodies){z.R=z.R.Rotate(V.I,1.169);z.U=z.U.Rotate(V.I,1.169);}
            b.RestartSegment();for(int i=0;i<55012;i++){a.Step();b.Step();}
            Near((a.Bodies[1].R-b.Bodies[1].R.Rotate(V.I,-1.169)).Length,0,5e-9);
            Near(a.Orbit.Peri[^1].Angle,b.Orbit.Peri[^1].Angle,1e-8);
        });
        Case("projection keeps original",()=>{
            var s=Presets.Make("ellipse");s.Edit(w=>{
                w.Bodies[0].R=new(0,0,2);w.Bodies[1].R=new(3,0,-2);
                foreach(var z in w.Bodies)z.Radius=2;
            },"3-4-5"); var original=s.Main.Copy();
            s.View.Ortho=true;Check(!s.Main.Overlap());s.ConvertDimension(true,V.K);
            Check(s.Main.Overlap());Near((s.Main.Bodies[0].R-s.Main.Bodies[1].R).Length,3);
            s.SwitchTimeline(0);Compare(original,s.Main);Check(!s.Main.Planar);
        });
        Case("analytic elements and units",()=>{
            var w=Presets.Binary();var e=Elements.Kepler(w.Bodies[0],w.Bodies[1],w.Law)!.Value;
            Near(e.E,.05);Near(e.Peri,1);
            var s=Presets.Make("haven");var backup=s.Main.Copy();
            s.Units.Real=true;
            foreach(var b in s.Main.Bodies){Near((b.R*s.Units.DistanceFactor/s.Units.DistanceFactor-b.R).Length,0);}
            s.Units.Real=false;Compare(backup,s.Main);w.Law.P=1.999;
            Check(Elements.Kepler(w.Bodies[0],w.Bodies[1],w.Law)==null);
        });
        Case("circular apsidal direction is undefined",()=>{
            var s=Presets.Make("launch");Go(s,9000);Check(s.Main.Orbit.Circular&&s.Main.Orbit.Peri.Count==0);
        });
        Case("passive particles and external forces",()=>{
            var s=Presets.Make("belt",false,42,256);var control=s.Main.Copy(false);
            control.Bodies.RemoveRange(2,control.Bodies.Count-2);control.RestartSegment();
            for(int i=0;i<1024;i++){s.Advance();control.Step();}
            for(int k=0;k<2;k++)Near((s.Main.Bodies[k].R-control.Bodies[k].R).Length,0,1e-14);
            var f=s.Main.Law;f.Drag=.2;Check(!f.HasPotential);
        });
        Case("force derivative and p=1 limit",()=>{
            var law=new Law{R0=2.3,G=3.5};
            foreach(double p in new[]{1,1+1e-12,2,2.001,3}){
                law.P=p;double r=1.4,d=1e-5;
                double f=(law.Potential(r+d)-law.Potential(r-d))/(2*d);
                Near(f,law.G/Math.Pow(law.R0,2)*Math.Pow(law.R0/r,p),1e-8);
            }
        });
        Case("formula grammar, signed charge and new energy baseline",()=>{
            var s=Presets.Make("ellipse");
            Near(new ScalarFormula("1 + sin(pi/2)*r^2 - abs(-v) + max(-2,1)").Eval(3,1,1,2,0,1,2,1),9);
            foreach(string source in new[]{"()","File.Delete()","Infinity","1.2.3","1/0","sin()","2 r"}){
                bool reject=false;try{new ScalarFormula(source).Eval(1,1,1,1,1,1,2,1);}catch(Exception){reject=true;}Check(reject);
            }
            var old=s.Main.Acceleration(1);s.Edit(w=>{w.Law.SignedPairs=true;w.Bodies[0].Charge=-1;},"排斥");
            Near((s.Main.Acceleration(1)+old).Length,0);Go(s,50);s.Edit(w=>w.Law.P=1,"修改");
            Near(s.Main.Orbit.RelativeError(s.Main.Measure()),0);
        });
        Case("event restore before collision, replay and branch",()=>{
            foreach(var mode in new[]{Contact.Merge,Contact.Bounce,Contact.Inelastic,Contact.Fragment}){
                var w=Presets.Binary();w.Contact=mode;w.Law.G=0;
                w.Bodies[0].U=V.I;w.Bodies[1].U=-V.I;w.Bodies[0].Radius=.1;w.Bodies[1].Radius=.1;
                var s=Experiment.Create(w,"碰撞");var m=w.Measure();Go(s,230);
                Check(w.Events.Any());Near((w.Measure().Momentum-m.Momentum).Length,0);
                Near(w.Measure().Mass,m.Mass);
                int count=mode==Contact.Merge?1:mode==Contact.Fragment?6:2;
                Check(w.Bodies.Count==count);
                var old=w.Copy();s.BranchAt(.32,"回放");Check(s.Main.Bodies.Count==2);
                Go(s,(int)(old.Steps-s.Main.Steps));Compare(s.Main,old);
                s.SwitchTimeline(0);Compare(s.Main,old);
            }
        });
        Case("corrupt imports, backup saves, history continuity",()=>{
            string path="artifacts/check-files/archive.aether";
            var s=Presets.Make("precession");Go(s,18000);s.BranchAt(12.7,"历史");Go(s,1200);
            ProjectFile.Save(path,s);Go(s,1);ProjectFile.Save(path,s);
            var clone=ProjectFile.Read(path);
            Check(ProjectFile.Read(path+".previous").Main.Steps==s.Main.Steps-1);
            Check(clone.Branches.Count==1);
            Go(s,1035);Go(clone,1035);
            for(int i=0;i<4;i++){Compare(s.Worlds[i],clone.Worlds[i]); Check(s.Worlds[i].Orbit.Peri.SequenceEqual(clone.Worlds[i].Orbit.Peri));}
            ProjectFile.ExportCsv("artifacts/check-files/analysis.csv",clone,10,13);
            var data=File.ReadAllBytes(path);File.WriteAllBytes(path+".broken",data[..(data.Length/2)]);
            bool failed=false;try{ProjectFile.Read(path+".broken");}catch(InvalidDataException){failed=true;}Check(failed);
        });
        Case("stable mass order and analytic acceleration match committed dynamics",()=>{
            var w=Presets.Binary();w.Law.Formula="m1+3*m2";w.Dt=1e-7;w.RestartSegment();
            var v=w.Bodies[1].U;var a=w.Acceleration(1);
            Near(a.X,-.9*1.2);
            w.Step();Near(((w.Bodies[1].U-v)/w.Dt-a).Length,0,1e-6);
            Near(w.Measure().Momentum.Length,0,1e-13);
        });
        Case("restore co-timed edits after save and replay past a thinned change",()=>{
            var e=Presets.Make("ellipse");e.Now.MaxFrames=9;
            Go(e,310);e.Edit(q=>q.Law.P=2.04,"first");e.Edit(q=>q.Law.G=.98,"second");
            Go(e,860);var prior=e.Main.Copy();Go(e,7400);
            ProjectFile.Save("artifacts/check-files/edits.aether",e);
            e=ProjectFile.Read("artifacts/check-files/edits.aether");
            var rewound=e.Preview(prior.Time)[0];Compare(prior,rewound);
            e.UndoEdit();Near(e.Main.Law.G,1);Near(e.Main.Law.P,2.04);
            e.UndoEdit();Near(e.Main.Law.P,2);Near(e.Main.Law.G,1);Check(e.Reviewing&&e.Branches.Count==0&&e.Recording.BeforeEdits.Count==2);
        });
        Case("projected third-body overlap preserves both timelines",()=>{
            var w=Presets.Binary();var third=Presets.NewBody(Kind.Star,"第三星");
            third.R=w.First!.R+V.K;w.Add(third);
            var exp=Experiment.Create(w,"空间");exp.ConvertDimension(true,V.K);
            Check(exp.Main.Planar&&exp.Main.Overlap()&&exp.Branches[^1].Worlds[0].Bodies[2].R.Z==1);
            ProjectFile.Save("artifacts/check-files/conflict.aether",exp);
            var other=ProjectFile.Read("artifacts/check-files/conflict.aether");
            bool fault=false;try{other.Advance();}catch(SimulationFault){fault=true;}
            Check(fault&&other.Now.Steps==0);
            other.Edit(s=>s.Bodies[2].R+=V.J,"解决重叠");other.Advance();
        });
        Case("individual sample step and unaffected group identifiers in CSV",()=>{
            var s=Presets.Make("precession");Go(s,100);s.ChangeStep(1d/2048);Go(s,60);
            var series=s.Main.Orbit.Series;Near(series[0].Step,1d/1024);Near(series[^1].Step,1d/2048);
            s.Exclude(0);ProjectFile.ExportCsv("artifacts/check-files/filtered.csv",s);
            var csv=File.ReadAllLines("artifacts/check-files/filtered.csv");
            Check(csv[1].StartsWith("2,")&&csv[^1].StartsWith("4,"));
        });
        Case("backs out all candidates if contact resolution would exceed bounds",()=>{
            var s=Presets.Make("precession");
            var active=s.Worlds[3];
            active.Contact=Contact.Merge;active.Bodies[0].Radius=.7;active.Bodies[1].Radius=.7;
            active.Bodies[0].Mass=8e39;active.Bodies[1].Mass=8e39;active.Law.G=0;
            active.RestartSegment();
            bool fault=false;try{s.Advance();}catch(SimulationFault){fault=true;}
            Check(fault&&s.Worlds.All(g=>g.Steps==0&&g.Bodies.Count==2));
        });
        Case("custom multiplier reconstructs Newtonian force over one cycle",()=>{
            var a=Presets.Binary();var b=Presets.Binary();b.Law.P=0;b.Law.Formula="(r0/r)^2";b.RestartSegment();
            for(int i=0;i<3580;i++){a.Step(false);b.Step(false);}
            Compare(a,b,3e-11);Check(!b.Law.HasPotential);
            Check(!Precision.Standard(Experiment.Create(b,"自定义")));
        });
        Case("pair diagnostics and particle split conserve forces",()=>{
            var w=Presets.Binary();
            var z=w.Observe(2,1);
            Near(z.Kepler!.Value.E,.05);Near(z.Kepler.Value.Peri,1);
            Near(z.SemiMinor,Math.Sqrt(1-.05*.05)/.95);
            Near(z.ArealSpeed,Math.Sqrt(1.05)/2);Near(z.CurvatureRadius,1.05);
            Near(z.Force.X,-.09);
            w.Law.Field=new V(.01,.02,.03);w.Law.Drag=.125;w.Law.SignedPairs=true;
            z=w.Observe(2,1);
            Near((z.Acceleration-z.Causes.Aggregate(V.Zero,(v,c)=>v+c.Acceleration)).Length,0);
            Check(z.Kepler==null&&z.Potential==null);
        });
        Case("Barnes-Hut opening tolerance, drift and repeatability",()=>{
            var rows=new List<ForceAudit>();
            foreach(bool planar in new[]{false,true}){
                var app=Presets.Cluster(768,42,planar);
                var w=app.Main;
                var data=new[]{.9,.55,.3,.12}.Select(theta=>w.Audit(theta)).ToArray();
                rows.AddRange(data);
                Check(data[1].RelativeRms<.03&&data[3].RelativeRms<data[1].RelativeRms/5);
                Check(!w.HasEnergy&&double.IsNaN(w.Measure().Energy));
                var direct=w.Copy();direct.Tree=false;direct.RestartSegment();
                for(int i=0;i<12;i++){app.Advance();direct.Step();}
                var err=Math.Sqrt(w.Bodies.Zip(direct.Bodies,(a,b)=>(a.R-b.R).L2).Average());
                Check(err<.001,"short term RMS "+err);
                if(planar)Check(w.Bodies.All(b=>b.R.Z==0&&b.U.Z==0));
                var path="artifacts/check-files/cluster.aether";
                ProjectFile.Save(path,app);var copy=ProjectFile.Read(path);Go(copy,5);Go(app,5);
                Compare(app.Main,copy.Main);Check(copy.Main.Tree);
            }
            File.WriteAllText(dir+"/tree-audit.json",JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true}));
        });
        Case("100 radial periods in all 4, with history and persisted orbits",()=>{
            var s=Presets.Make("precession");
            while(s.Worlds.Any(w=>w.Orbit.Peri.Count<101)&&s.Main.Time<730)s.Advance();
            var angles=new[]{0,18.02481,181.47732,1948.85841};
            for(int i=0;i<4;i++)Near(s.Worlds[i].Orbit.Peri[100].Angle*180/Math.PI,angles[i],.02);
            ProjectFile.Save("artifacts/evidence/四宇宙 · 百周期.aether",s);
            ProjectFile.ExportCsv("artifacts/evidence/四宇宙.csv",s);
        });
        File.WriteAllText(dir+"/tests.json",JsonSerializer.Serialize(new{passed,failed,reports},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"{passed} passed, {failed} failed");
        if(failed>0)Environment.ExitCode=1;
    }
}
