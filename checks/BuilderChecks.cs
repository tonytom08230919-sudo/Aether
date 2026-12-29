using Aether.Physics;
using static HistoryChecks;

internal static class BuilderChecks
{
    public static void Register(Action<string,Action> test)
    {
        test("seeded planetary systems, moons, triples and belts in 2D and 3D",()=>{
            foreach(bool planar in new[]{true,false})
            foreach(var type in Enum.GetValues<Formation>()){
                var a=Presets.Make("blank",planar);var b=Presets.Make("blank",planar);
                var config=Arrangement.Suggest(a.Main,-1,type,37015);
                if(type==Formation.Stars)config=config with {Count=2};
                var preview=SystemBuilder.Preview(a.Main,-1,config);
                var changed=SystemBuilder.Preview(a.Main,-1,config with{Seed=37016});
                Require(a.Main.Bodies.Count==0&&a.Main.NextId==1&&a.Main.Steps==0&&a.Now.BeforeEdits.Count==0);
                Require(preview.Members[0].R!=changed.Members[0].R&&preview.ShortestPeriod>0);
                a.Compose(-1,config);b.Compose(-1,config);
                var w=a.Main;
                Require(w.Bodies.Count==config.Count+1&&w.SourceCount==(config.Passive?1:config.Count+1));
                Require(w.Bodies.Select(p=>p.Id).Distinct().Count()==w.Bodies.Count);
                Require(w.Bodies.Skip(1).Select(p=>p.R).SequenceEqual(preview.Members.Select(p=>p.R)));
                Require(w.Bodies.All(p=>p.R.Z==0&&p.U.Z==0)==planar);
                Require(w.Measure().Momentum.Length<1e-14&&w.Measure().Center.Length<1e-14);
                Go(a,244);Go(b,244);Same(w,b.Main);a.Validate();
                Require(w.Measure().Momentum.Length<1e-12);
            }
        });
        test("add to a moving parent without moving another system, restore after editing",()=>{
            var e=Presets.Make("haven");Go(e,41);var before=e.Main.Copy();
            var host=before.Bodies[2];
            var config=Arrangement.Suggest(before,host.Id,Formation.Satellites,1107);
            e.Compose(host.Id,config);
            for(int i=0;i<5;i++)if(i!=2)Require(e.Main.Bodies[i].R==before.Bodies[i].R&&e.Main.Bodies[i].U==before.Bodies[i].U);
            var subsystem=new World{Bodies=[e.Main.Bodies[2],..e.Main.Bodies.Skip(5)]}.Measure(false);
            Require((subsystem.Center-host.R).Length<1e-14&&(subsystem.Drift-host.U).Length<1e-14);
            const string file="artifacts/check-files/formation.aether";
            ProjectFile.Save(file,e);var other=ProjectFile.Read(file);
            Require(other.Main.LatestArrangement==config&&other.Main.Events[^1].Note.Contains("1107"));
            other.UndoEdit();Same(before,other.Main);
        });
        test("passive belt leaves originals unchanged, mutual belt has backreaction",()=>{
            var lab=Presets.Make("binary");var ctrl=Presets.Make("binary");var heavy=Presets.Make("binary");
            var cfg=Arrangement.Suggest(lab.Main,1,Formation.Belt,1901) with {Count=36};
            lab.Compose(1,cfg);heavy.Compose(1,cfg with {Passive=false});
            Require(lab.Main.SourceCount==2&&heavy.Main.SourceCount==38);
            Go(ctrl,128);Go(lab,128);Go(heavy,128);
            for(int i=0;i<2;i++){
                Require(lab.Main.Bodies[i].R==ctrl.Main.Bodies[i].R&&lab.Main.Bodies[i].U==ctrl.Main.Bodies[i].U);
                Require(heavy.Main.Bodies[i].R!=ctrl.Main.Bodies[i].R);
            }
        });
        test("single-member belt honors its only visible start distance",()=>{
            var w=Presets.Make("blank").Main;
            var single=Arrangement.Suggest(w,-1,Formation.Belt) with{Count=1,Inner=.85,Outer=4.2};
            var layout=SystemBuilder.Preview(w,-1,single);
            Require(Math.Abs((layout.Members.Single().R-layout.Primary.R).Length-.85)<1e-12);
        });
        test("invalid formation requests are atomic and never consume IDs",()=>{
            var e=Presets.Make("haven");var original=e.Main.Copy();
            var r=Arrangement.Suggest(e.Main,1,Formation.Stars);
            foreach(var invalid in new[]{r with{Count=3},r with{Count=2,Outer=r.Inner},r with{Inner=1e-9},
                r with{MassScale=double.NaN},r with{TiltDegrees=-1},r with{Eccentricity=1},r with{Passive=true}}){
                Throws<SimulationFault>(()=>e.Compose(1,invalid));Same(original,e.Main);
            }
            Throws<SimulationFault>(()=>e.Compose(-1,r));
            Require(e.Now.BeforeEdits.Count==0&&e.Main.LatestArrangement==null);
            e.Edit(w=>w.Law.P=2.001,"特殊引力");
            Throws<SimulationFault>(()=>e.Compose(1,r));Require(e.Now.BeforeEdits.Count==1);
        });
        test("time-independent optical materials and spin persist without affecting dynamics",()=>{
            var a=Presets.Make("haven");var b=Presets.Make("haven");
            a.Edit(w=>{
                var p=w.Bodies[1];p.Surface=Kind.Ice;p.AxisAzimuth=1.5;p.Tilt=2.1;p.Phase=-.45;p.Spin=1.25;p.Size=3e6;
                p.Color="5cdfa2";p.Rings=true;
            },"外观");
            Go(a,450);Go(b,450);
            const string file="artifacts/check-files/appearance.aether";ProjectFile.Save(file,a);
            var other=ProjectFile.Read(file);var q=other.Main.Bodies[1];
            Require(q.Kind==Kind.Ocean&&q.Look==Kind.Ice&&q.Spin==1.25&&q.AxisAzimuth==1.5&&q.Phase==-.45&&q.Rings);
            Go(other,350);Go(b,350);
            for(int i=0;i<5;i++)Require(other.Main.Bodies[i].R==b.Main.Bodies[i].R&&other.Main.Bodies[i].U==b.Main.Bodies[i].U);
        });
    }
}
