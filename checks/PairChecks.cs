using Aether.Physics;
using static HistoryChecks;
using System.Text.Json;

internal static class PairChecks
{
    private const string Files="artifacts/check-files/";
    public static void Register(Action<string,Action> test)
    {
        foreach(bool planar in new[]{true,false}){
            test("stable observer, inertial samples and moving basis preserve all forces / "+(planar?"2D":"3D"),()=>{
                var e=Presets.Make("eight",planar);var original=Presets.Make("eight",planar);
                Go(e,260);Go(original,260);var before=e.Main.Copy();
                e.TrackPair(2,3);var w=e.Main;
                Require(w.Orbit.Source==2&&w.Orbit.Target==3&&w.Orbit.StartTime==before.Time&&
                        w.Orbit.Series.Count==1&&w.PairOrigin==w.Bodies[1]&&w.PairTarget==w.Bodies[2]);
                Same(w,before);
                Go(e,14200);Go(original,14200);Same(w,original.Main);
                Require(w.Events.Any(s=>s.Kind=="近心点")&&
                        w.Events.Where(s=>s.Kind is "公转" or "近心点" or "远心点").All(s=>s.A==2&&s.B==3));
                var sample=w.Orbit.Series[^1];var at=e.Now.Seek(sample.Time)[0];
                Require(sample.R==at.Bodies[2].R-at.Bodies[1].R&&sample.U==at.Bodies[2].U-at.Bodies[1].U);
                var station=w.PairOrigin!;var b=w.PairTarget!;
                var frame=ReferenceFrame.Resolve(w,new(){Frame=3});
                Require(frame.Kind==3&&frame.Index==1&&frame.Point(station.R)==V.Zero);
                var p=frame.Point(b.R);var u=frame.Velocity(b.R,b.U);
                Require(p.X>0&&Math.Abs(p.Y)+Math.Abs(p.Z)+Math.Abs(u.Y)+Math.Abs(u.Z)<1e-12);
                e.Validate();
                string save=Files+"observer-"+planar+".aether";ProjectFile.Save(save,e);e=ProjectFile.Read(save);
                Require(w.SamePair(e.Main)&&e.Main.Orbit.Series.SequenceEqual(w.Orbit.Series));
                e.Display(e.Now.BeforeEdit(0));Require(e.Main.Watch==null&&e.Main.Orbit.Target==2);
                e.GoLive();e.DefaultPair();Require(e.Main.Watch==null&&e.Main.Orbit.Source==1&&e.Main.Orbit.Target==2);
                e.UndoEdit();Require(e.Main.SamePair(w));e.GoLive();e.Validate();
            });
        }
        test("watch lists beyond index 128 record the correct body accelerations and track histories",()=>{
            var e=Presets.Make("haven");
            e.Edit(w=>{
                for(int i=6;i<=138;i++){
                    var b=Presets.NewBody(Kind.Asteroid);b.Mode=Gravity.Passive;
                    b.R=new(3.7+i*.04,.8,.3);b.U=new(-.03,.23);w.Add(b);
                }
                w.SampleEvery=1;w.Contact=Contact.Ignore;
            },"添加被动天体");
            e.TrackPair(1,137);Go(e,18);
            Require(e.Main.Bindings.Any(b=>b.Target==137));
            e.TrackPair(136,132);Go(e,67);
            var w=e.Main;Require(w.Tracks.Count==130&&w.Tracks[^2].BodyId==136&&w.Tracks[^1].BodyId==132);
            foreach(var t in w.Tracks.TakeLast(2)){
                int i=t.BodyId-1;
                var p=t.Points[^1];var b=w.Bodies[i];Require(p.Position==b.R);
                Require(Math.Abs(p.Acceleration-w.Acceleration(i).Length)<1e-11);
            }
            var restored=e.Now.SeekStep(32)[0];Require(restored.Tracks.Count==130&&restored.SamePair(w));
            Require(restored.Tracks[^1].Points[^1].Position==restored.PairTarget!.R);
            Require(w.Orbit.Series[^1].R==w.Bodies[131].R-w.Bodies[135].R);
            e.Validate();
        });
        test("lost observer after a merge or a removal falls back to a clean segment and rewinds",()=>{
            var e=Presets.Make("impact",true);
            e.TrackPair(2,3);Go(e,647);
            Require(e.Main.Watch==null&&e.Main.Orbit.Source==1&&e.Main.Orbit.Target==2);
            Require(e.Main.Events.Any(s=>s.Kind=="观测")&&e.Main.Orbit.StartTime==e.Main.Time);
            var impact=e.Main.Events.Single(s=>s.Kind=="合并");
            e.Display(e.Now.AtEvent(0,impact,true));Require(e.Main.Watch==new OrbitPair(2,3));
            e.Advance();Require(!e.Reviewing&&e.Main.Watch==null);
            e=Presets.Make("haven");e.TrackPair(3,4);Go(e,23);
            e.Edit(w=>w.Bodies.RemoveAt(2),"移除");
            Require(e.Main.Watch==null&&e.Main.Events[^1].Note.Contains("恢复默认"));
            e.UndoEdit();Require(e.Main.Watch==new OrbitPair(3,4));
        });
        test("one synchronized choice is atomic across four groups and failed targets preserve history",()=>{
            var e=Presets.Make("haven");e.Compare([1.95,2,2.02,2.14]);e.Active=1;
            e.TrackPair(2,3);Require(e.Worlds[1].Watch!=null&&!e.Worlds[0].SamePair(e.Worlds[1]));
            e.TrackPair(3,4,true);Go(e,14);
            Require(e.Worlds.All(w=>w.SamePair(e.Main))&&e.Now.BeforeEdits.Count==2);
            e.Active=2;e.Edit(w=>w.Bodies.RemoveAt(3),"移除 #4");
            var stored=JsonSerializer.Serialize(e.Now);e.Active=0;
            Throws<SimulationFault>(()=>e.TrackPair(1,4,true));
            Throws<SimulationFault>(()=>e.TrackPair(1,1));
            Throws<SimulationFault>(()=>e.Compare([2,2],1e-4,PerturbAxis.X,994));
            Require(stored==JsonSerializer.Serialize(e.Now));
            e.TrackPair(2,5,true);e.Validate();
            var challenge=Presets.Puzzle(1);
            Throws<SimulationFault>(()=>challenge.TrackPair(2,1));
        });
        test("custom exponents, arbitrary and default perturbation targets do not reorder any bodies",()=>{
            var e=Presets.Make("haven");e.TrackPair(3,4);var baseline=e.Main.Copy();
            e.Compare([2,2,2,2],.004,PerturbAxis.Vy,5);
            for(int i=0;i<4;i++){
                var w=e.Worlds[i];
                Require(w.Watch==new OrbitPair(3,4));
                for(int j=0;j<5;j++){
                    var p=w.Bodies[j];var q=baseline.Bodies[j];
                    Require(p.Id==q.Id&&p.R==q.R&&p.U==q.U+V.J*(j==4?.004*i:0));
                }
            }
            e.Compare([2,2],.037,PerturbAxis.Z);Require(e.Worlds[1].Bodies[3].R==baseline.Bodies[3].R+V.K*.037);
            double[] pset=[1.98,2,2.03,2.11];e.Compare(pset);
            Require(e.Worlds.Select(w=>w.Law.P).SequenceEqual(pset));
            e.Validate();
        });
        test("independently replayable pair switch and CSV values carry exact source and target IDs",()=>{
            var e=Presets.Make("eight",false);Go(e,1024);e.TrackPair(3,1);
            Go(e,12900);
            var study=IntervalStudy.Run(e,0,e.Main.Time,19,true);
            Require(study.Segments.Length==2&&study.Segments[0].Points.All(p=>p.Origin==1&&p.Target==2)&&
                    study.Segments[1].Points.All(p=>p.Origin==3&&p.Target==1));
            var end=study.Segments[1].Points[^1];
            Require(end.R==e.Main.First!.R-e.Main.Bodies[2].R&&end.U==e.Main.First.U-e.Main.Bodies[2].U);
            var dir="artifacts/evidence/pair-interval";
            if(Directory.Exists(dir))dir+="-"+Guid.NewGuid().ToString("N");
            IntervalExport.Write(dir,study);
            ProjectFile.ExportCsv(Files+"pairs.csv",e);
            var lines=File.ReadAllLines(Files+"pairs.csv");
            Require(lines.Length>5&&lines[0].EndsWith("origin_id,target_id")&&lines.Skip(1).All(l=>l.EndsWith(",3,1")));
        });
    }
}
