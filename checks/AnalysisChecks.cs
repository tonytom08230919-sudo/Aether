using Aether.Physics;
using System.Text.Json;

static class AnalysisChecks
{
    private static void Expect(bool ok,string why="unexpected result")
    {
        if(!ok)throw new Exception(why);
    }
    private static void Fail<T>(Action action) where T:Exception
    {
        try{action();}catch(T){return;}
        throw new Exception($"Expected {typeof(T).Name}");
    }
    private static void Advance(Experiment e,int n){for(int i=0;i<n;i++)e.Advance();}
    public static void Register(Action<string,Action> test)
    {
        test("inclined rotating basis and relative speed invariants",()=>{
            var w=Presets.Binary();
            var drift=new V(.1,.3,-.4);
            foreach(var body in w.Bodies){
                body.R=body.R.Rotate(V.I,1.19)+new V(.1,-.2,.3);
                body.U=body.U.Rotate(V.I,1.19)+drift;
            }
            w.RestartSegment();
            for(int i=0;i<8192;i++){
                w.Step();
                if(i%137!=0)continue;
                var a=w.Bodies[0];var b=w.Bodies[1];
                foreach(int kind in new[]{0,1,2,3,4,5}){
                    var frame=ReferenceFrame.Resolve(w,new ViewSettings{Frame=kind,ReferenceId=b.Id});
                    Expect(frame.Kind==kind&&(frame.ToWorld(frame.Point(b.R))-b.R).Length<1e-13);
                    var x=frame.Point(b.R)-frame.Point(a.R);
                    var v=frame.Velocity(b.R,b.U)-frame.Velocity(a.R,a.U);
                    Expect(Math.Abs(x.Length-(b.R-a.R).Length)<1e-13);
                    Expect(Math.Abs(x.Unit().Dot(v)-(b.R-a.R).Unit().Dot(b.U-a.U))<1e-13);
                    if(kind==3)Expect(x.X>0&&Math.Abs(x.Y)+Math.Abs(x.Z)+Math.Abs(v.Y)+Math.Abs(v.Z)<1e-12);
                    if(kind==0)Expect((frame.Drift-drift).Length<1e-13);
                    if(kind is 2 or 4)Expect(frame.Point(b.R)==default&&frame.Velocity(b.R,b.U)==default);
                }
            }
        });
        test("moving basis derivative by centered finite difference and degenerate guards",()=>{
            V x=new(.4,.2,-.7),v=new(-.7,.1,.3),q=new(.3,-.2,.6),u=new(.1,.6,.7);
            ReferenceFrame Frame(double t)=>ReferenceFrame.CoRotating(q+t*u,u,x+t*v,v,V.K);
            V At(double t)=>Frame(t).Point(V.I+t*V.K);
            var actual=(At(1e-5)-At(-1e-5))/(2e-5);
            Expect((Frame(0).Velocity(V.I,V.K)-actual).Length<1e-9);
            Expect(ReferenceFrame.CoRotating(x,v,x,v,V.K).Kind==5);
            Expect(ReferenceFrame.Resolve(Presets.Binary(),new ViewSettings{Frame=4,ReferenceId=9}).Kind==5);
        });
        test("perturb all position and velocity axes from a nonzero time without changing the source",()=>{
            foreach(var axis in Enum.GetValues<PerturbAxis>()){
                var e=Presets.Make("ellipse");Advance(e,238);
                var original=e.Main.Copy();
                e.Compare([2,2,2,2],-2e-7,axis);
                var direction=((int)axis%3) switch{0=>V.I,1=>V.J,_=>V.K};
                for(int j=0;j<4;j++){
                    var w=e.Worlds[j];var b=w.Bodies[1];var old=original.Bodies[1];
                    V d=direction*(-2e-7*j);
                    Expect(w.Time==original.Time&&w.First!.R==original.First!.R&&w.Law.P==2);
                    Expect(b.R==old.R+(axis<=PerturbAxis.Z?d:default)&&b.U==old.U+(axis>PerturbAxis.Z?d:default));
                }
                Advance(e,500);Expect(e.Branches[0].Worlds[0].Time==original.Time);
            }
        });
        test("reject vertical, unresolved and mixed-law perturbations without creating a branch",()=>{
            var e=Presets.Make("precession",true);
            Fail<SimulationFault>(()=>e.Compare([2,2],.1,PerturbAxis.Z));
            Fail<SimulationFault>(()=>e.Compare([2,2],.1,PerturbAxis.Vz));
            Fail<SimulationFault>(()=>e.Compare([2,2],1e-25));
            Fail<SimulationFault>(()=>e.Compare([2,2.001],.001));
            Expect(e.Branches.Count==0&&e.Four);
        });
        test("non-overlapping sample grids only compare identical timestamps",()=>{
            var e=Presets.Make("precession");var a=e.Worlds[0];var b=e.Worlds[1];
            a.SampleEvery=7;b.SampleEvery=11;Advance(e,775);
            var d=ComparisonSeries.Aligned(a.Orbit.Series,b.Orbit.Series).ToArray();
            Expect(d.Length==11&&d[^1].Time==770*a.Dt&&d[0].Position==0&&d[^1].Velocity>0);
        });
        test("recover decimated data with non-binary dt, closed endpoints and exact historical state",()=>{
            var e=Presets.Make("ellipse");e.ChangeStep(.001);e.Main.SampleEvery=1;
            e.Now.MaxFrames=8;
            Advance(e,1123);var atStart=e.Main.Copy();Advance(e,248);var atEnd=e.Main.Copy();
            Advance(e,25800);Expect(e.Main.Orbit.SeriesStride>1);
            string before=JsonSerializer.Serialize(e);
            var report=IntervalStudy.Run(e,atStart.Time,atEnd.Time,1,true);
            Expect(report.FirstTime==atStart.Time&&report.LastTime==atEnd.Time&&report.Rows==249);
            var s=report.Segments.Single();
            Expect(s.Seed[0].Bodies[1].R==atStart.Bodies[1].R&&s.Points.Last().U==atEnd.Bodies[1].U-atEnd.Bodies[0].U);
            Expect(s.Differences.Single().Position is >0 and <1e-5);
            Expect(before==JsonSerializer.Serialize(e),"source modified by study");
        });
        test("split edits, unchanged groups, half-step refinement and independent replay fixture",()=>{
            var e=Presets.Make("precession");e.Now.MaxFrames=10;Advance(e,2718);
            e.Active=1;e.Edit(w=>w.Law.P=2.002,"B");e.Edit(w=>w.Law.R0=1.04,"B again");
            Advance(e,6213);e.ChangeStep(1d/2048);Advance(e,15223);
            string path="artifacts/check-files/study.aether";ProjectFile.Save(path,e);
            var loaded=ProjectFile.Read(path);
            var report=IntervalStudy.Run(loaded,.05127,e.Main.Time,13,true);
            Expect(report.Segments.Length==3);
            var segments=report.Segments;
            Expect(segments[0].LastStep==2717&&segments[1].FirstStep==2718&&segments[1].LastStep==8930&&segments[2].FirstStep==8931);
            Expect(segments[0].Seed[1].Law.P==2.001&&segments[1].Seed[1].Law.P==2.002&&segments[1].Seed[1].Law.R0==1.04);
            Expect(segments[0].Seed[0].Dt==1d/1024&&segments[2].Seed[0].Dt==1d/2048);
            foreach(var w in e.Worlds){
                var end=segments[^1].Points.Last(p=>p.Group==w.Name);
                Expect(end.R==w.Bodies[1].R-w.Bodies[0].R&&end.U==w.Bodies[1].U-w.Bodies[0].U);
            }
            var folder="artifacts/evidence/interval-"+Guid.NewGuid().ToString("N")[..8];
            IntervalExport.Write(folder,report);
            Fail<IOException>(()=>IntervalExport.Write(folder,report));
            Expect(File.ReadLines(Path.Combine(folder,"observations.csv")).Count()==report.Rows+1);
            File.WriteAllText("artifacts/evidence/interval-path.txt",Path.GetFullPath(folder));
        });
        test("single step and invalid intervals, no implicit clamping or partial publication",()=>{
            var e=Presets.Make("precession");Advance(e,25);double h=e.Main.Dt;
            var point=IntervalStudy.Run(e,2*h,2*h,2,true);
            Expect(point.Rows==4&&point.CommonSteps==0&&point.Segments[0].Differences.Length==0);
            Fail<SimulationFault>(()=>IntervalStudy.Run(e,2.1*h,2.9*h));
            Fail<SimulationFault>(()=>IntervalStudy.Run(e,4*h,3*h));
            Fail<SimulationFault>(()=>IntervalStudy.Run(e,-h,h));
            Fail<SimulationFault>(()=>IntervalStudy.Run(e,double.NaN,h));
            Fail<OperationCanceledException>(()=>IntervalStudy.Run(e,0,h,token:new(true)));
            var dest="artifacts/check-files/cancelled-"+Guid.NewGuid().ToString("N");
            Fail<OperationCanceledException>(()=>IntervalExport.Write(dest,point,new(true)));
            Expect(!Directory.Exists(dest));
        });
        test("inapplicable quantities stay absent for a single body and dissipative forces",()=>{
            var e=Presets.Make("ellipse");e.Edit(w=>{w.Bodies.RemoveAt(1);w.Law.Drag=.17;},"single");Advance(e,32);
            var point=IntervalStudy.Run(e,0,e.Main.Time).Segments[0].Points[^1];
            Expect(point.Target==null&&point.U==null&&point.R==null&&!double.IsFinite(point.Totals.Energy));
            var file="artifacts/check-files/one-body.csv";
            ProjectFile.ExportCsv(file,e);
            var cells=File.ReadLines(file).Last().Split(',');
            Expect(cells.Skip(6).Take(7).All(string.IsNullOrEmpty)&&cells[15]=="","missing pair or energy represented as a zero");
        });
        test("inconsistent common step counter and truncated transfer rejected",()=>{
            var e=Presets.Make("precession");Advance(e,16);
            var file="artifacts/check-files/transfer.aether";ProjectFile.Save(file,e);
            File.WriteAllBytes(file,File.ReadAllBytes(file)[..^1]);
            Fail<InvalidDataException>(()=>ProjectFile.Read(file));
            e.Worlds[3].Steps++;Fail<ArgumentException>(e.Validate);
        });
        test("undefined centre and radial direction are absent in both export formats",()=>{
            var e=Presets.Make("ellipse");
            e.Edit(w=>{
                foreach(var b in w.Bodies){b.Mode=Gravity.Passive;b.R=default;}
            },"no sources");
            var w=e.Main;
            Expect(double.IsNaN(w.Observe(w.Bodies[1].Id,w.Bodies[0].Id).RadialSpeed));
            Expect(ReferenceFrame.Resolve(w,new ViewSettings{Frame=0}).Kind==5);
            var folder="artifacts/check-files/no-source-"+Guid.NewGuid().ToString("N");
            IntervalExport.Write(folder,IntervalStudy.Run(e,0,0));
            var row=File.ReadLines(Path.Combine(folder,"observations.csv")).Last().Split(',');
            Expect(row[13]=="0"&&row[15]==""&&row.Skip(20).Take(6).All(string.IsNullOrEmpty));
            ProjectFile.ExportCsv(Path.Combine(folder,"quick.csv"),e);
            Expect(File.ReadLines(Path.Combine(folder,"quick.csv")).Last().Split(',').Skip(19).Take(6).All(string.IsNullOrEmpty));
        });
        test("nearby relative state remains resolved with a distant observing body",()=>{
            var moving=ReferenceFrame.Translation(4,2,new V(1e20,-1e20,1e20),new V(1e20,1e20,1e20));
            var near=new V(1e-5,2e-6,3e-7);var speed=new V(-.1,.04,.035);
            Expect(moving.Turn(near)==near&&moving.RelativeVelocity(near,speed)==speed);
            var rotating=ReferenceFrame.CoRotating(default,default,new V(1,0),new V(0,2),V.K);
            Expect((rotating.RelativeVelocity(near,speed)-(speed-2*V.K.Cross(near))).Length<1e-14);
        });
    }
}
