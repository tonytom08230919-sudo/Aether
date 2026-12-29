using Aether.Physics;
using System.Text.Json;
using static HistoryChecks;

internal static class ImpactChecks
{
    private static void Near(double got,double expected,double tolerance=2e-12)
        =>Require(Math.Abs(got-expected)<tolerance,$"{got:R} vs {expected:R}");

    private static Experiment Pair(Contact mode,double offset=0,bool planar=true)
    {
        var w=new World{Contact=mode,Dt=.25,Planar=planar,Seed=17,Elasticity=.35};
        w.Law.G=0;
        Body Left(int sign){
            var b=Presets.NewBody(Kind.Asteroid);
            b.R=new(-sign,sign*offset*.5);b.U=new(10*sign,0);
            b.Mass=1;b.Radius=.125;b.Name=sign==1?"甲":"乙";
            b.Tilt=.73;b.Spin=sign*.2;return b;
        }
        w.Add(Left(1));w.Add(Left(-1));
        return Experiment.Create(w,"高速对撞");
    }

    private static V SpinAndOrbit(World w)
        =>w.Bodies.Aggregate(w.Measure().Angular,(sum,b)=>sum+b.SpinMomentum);

    internal static void Register(Action<string,Action> test)
    {
        test("contact and fly-by step refinement hold branch time and endpoints fixed",()=>{
            var rows=new List<object>();
            object[] State(World w)=>w.Bodies.Select(b=>(object)new {b.Id,b.Mass,b.Radius,b.R,b.U}).ToArray();
            foreach(int factor in new[]{1,2,4,8}){
                var e=Presets.Make("impact");
                if(factor!=1)e.ChangeStep(1d/(1024*factor));
                Go(e,1280*factor);
                var hit=e.Main.Events.Single(evt=>evt.Impact!=null);
                var original=State(e.Main);
                e.BranchAt(287d/1024,"固定分支时刻");
                Require(e.Main.Steps==287*factor);
                e.Edit(w=>w.Bodies[2].U=w.Bodies[2].U with{X=-.95},"赤砂 · 只改 vX");
                Go(e,(1280-287)*factor);
                Require(e.Main.Time==1.25&&e.Main.Bodies.Count==3&&e.Main.Events.All(evt=>evt.Impact==null));
                rows.Add(new{h=e.Main.Dt,hit.Time,hit.Step,original,alternative=State(e.Main)});
            }
            File.WriteAllText("artifacts/evidence/encounter-refine.json",JsonSerializer.Serialize(rows));
        });
        test("interval analysis refuses crossing a collision and permits segments on either side",()=>{
            var e=Presets.Make("impact");Go(e,1280);
            var item=e.Main.Events.Single(x=>x.Impact!=null);
            var saved=e.Main.Copy();
            foreach(bool refine in new[]{true,false}){
                Throws<SimulationFault>(()=>IntervalStudy.Run(e,0,e.Main.Time,5,refine));
                var before=IntervalStudy.Run(e,0,item.Before!.Value,13,refine);
                var after=IntervalStudy.Run(e,item.After!.Value,e.Main.Time,13,refine);
                Require(before.LastTime==item.Before&&after.FirstTime==item.After&&after.LastTime==e.Main.Time);
                Require(before.Segments[0].Seed[0].Bodies.Count==3&&after.Segments[0].Seed[0].Bodies.Count==2);
                Same(saved,e.Main);
            }
        });
        test("swept high speed impact and remaining drift at e=1, .35 and zero",()=>{
            var report=new List<object>();
            foreach(double e in new[]{1,.35,0}){
                var run=Pair(e==1?Contact.Bounce:Contact.Inelastic);var w=run.Main;
                w.Elasticity=e;
                var before=w.Measure();
                run.Advance();
                var hit=w.Events.Single(x=>x.Impact!=null);
                Near(hit.Time,.0875);
                Near(w.Bodies[0].R.X,-.125-1.625*e);Near(w.Bodies[1].R.X,.125+1.625*e);
                Near(w.Bodies[0].U.X,-10*e);Near(w.Bodies[1].U.X,10*e);
                Near(w.Measure().Kinetic,before.Kinetic*e*e);
                Near(hit.Impact!.KineticChange,-100*(1-e*e));
                Require(hit.Before==0&&hit.After==.25&&hit.Step==1);
                Go(run,2);Require(w.Events.Count(x=>x.Impact!=null)==1);
                report.Add(new{e,hit});
            }
            File.WriteAllText("artifacts/evidence/impulses.json",JsonSerializer.Serialize(report));
        });
        test("sequential contacts inside one drift, ordered by time rather than list index",()=>{
            var e=Pair(Contact.Bounce);
            e.Edit(w=>{
                var left=w.Bodies[0];var right=w.Bodies[1];right.U=default;
                var middle=left.Copy();middle.Id=0;middle.Name="丙";middle.R=middle.U=default;w.Add(middle);
            },"第三颗天体");
            e.Advance();
            var impacts=e.Main.Events.Where(x=>x.Impact!=null).ToArray();
            Require(impacts.Length==2&&impacts[0].B==3&&impacts[1].B==3);
            Near(impacts[0].Time,.075);Near(impacts[1].Time,.15);
            var b=e.Main.Bodies;
            Near(b[0].R.X,-.25);Near(b[2].R.X,.75);Near(b[1].R.X,2);
            Near(b[1].U.X,10);Near(b[2].U.X,0);Near(b[0].U.X,0);
        });
        test("follow a participant in a later collision within the same step, retain correct paths",()=>{
            var w=new World{Contact=Contact.Merge,Dt=.25};
            w.Law.G=0;
            foreach(var y in new[]{0d,4d})foreach(var sign in new[]{-1d,1d}){
                var b=Presets.NewBody(Kind.Rock);
                b.Name="成员 "+w.NextId;b.Mass=1;b.Radius=.1;
                b.R=new(sign,y);b.U=new((y==0?-10:-6)*sign,0);
                w.Add(b);
            }
            var e=Experiment.Create(w,"两对接触");e.View.Selected=e.View.Follow=4;
            e.Advance();
            var list=e.Main.Events.Where(s=>s.Impact!=null).ToArray();
            Require(list.Length==2&&list[0].Time<list[1].Time&&list[0].Step==list[1].Step);
            Require(e.View.Selected==3&&e.View.Follow==3&&w.Bodies.Count==2);
            Require(e.Now.BeforeImpacts.Single().Paths!.Select(t=>t.Id).SequenceEqual([3,4]));
            foreach(var evt in list){
                var start=e.Now.Visit(0,evt,true)[0];var end=e.Now.Visit(0,evt,false)[0];
                Require(start.Steps==0&&start.Bodies.Count==4);start.Step();Same(start,w);Same(end,w);
            }
            var last=list[^1];
            w.Events[w.Events.IndexOf(last)]=last with{Impact=last.Impact! with{Products=[0]}};
            Throws<ArgumentException>(e.Validate);
        });
        test("inelastic impulse records immediate binding for an initially unbound pair",()=>{
            var e=Pair(Contact.Inelastic);
            e.Edit(w=>{w.Law.G=.25;w.Elasticity=.02;},"耗散接触");
            e.Advance();
            var impulse=e.Main.Events.Single(evt=>evt.Kind=="碰撞");
            var captured=e.Main.Events.Single(evt=>evt.Kind=="捕获");
            Require(captured.Step==impulse.Step&&captured.Time==impulse.Time&&captured.A==1&&captured.B==2);
        });
        test("unequal masses, glancing collision, passive and disabled particles",()=>{
            var e=Pair(Contact.Bounce,.12);
            e.Edit(w=>{
                w.Bodies[1].Mass=3;
                foreach(var mode in new[]{Gravity.Passive,Gravity.None}){
                    var b=Presets.NewBody(Kind.Probe);b.Mode=mode;b.Radius=.5;b.R=new(.45,0);w.Add(b);
                }
            },"不同质量");
            var old=e.Main.Measure();e.Advance();var m=e.Main.Measure();
            Near(m.Kinetic,old.Kinetic);Near((m.Momentum-old.Momentum).Length,0);
            Near((m.Angular-old.Angular).Length,0);
            Require(e.Main.Events.Count(x=>x.Impact!=null)==1&&e.Main.Bodies[0].U.Y!=0);
            foreach(var b in e.Main.Bodies.Skip(2))Require(b.R==new V(.45,0)&&b.U==V.Zero);
            e=Pair(Contact.Bounce,.250000001);e.Advance();
            Require(e.Main.Events.All(x=>x.Impact==null));Near(e.Main.First!.R.X,1.5);
        });
        test("no tunnelling at high speed, ignored crossings, and separating contacts",()=>{
            var e=Pair(Contact.Ignore);e.ChangeStep(.1);
            e.Advance();Require(e.Main.Bodies[0].R==e.Main.Bodies[1].R);
            e.Advance();Require(e.Main.Bodies.Count==2&&e.Main.Events.All(x=>x.Impact==null));
            e=Pair(Contact.Merge);
            e.Edit(w=>{
                w.Bodies[0].R=new(-.125,0);w.Bodies[1].R=new(.125,0);
                w.Bodies[0].U=-V.I;w.Bodies[1].U=V.I;
            },"相离");e.Advance();Require(e.Main.Bodies.Count==2);
        });
        test("inclined merge and six fragments conserve mass, volume, momentum and total angular momentum",()=>{
            var reports=new List<object>();
            foreach(bool planar in new[]{true,false})
            foreach(var mode in new[]{Contact.Merge,Contact.Fragment}){
                var e=Pair(mode,.11,planar);
                e.Edit(w=>{
                    w.Bodies[0].Mass=2.7;w.Bodies[0].Radius=.11;w.Bodies[0].Spin=3;
                    foreach(var b in w.Bodies){
                        b.R=b.R.Rotate(V.I,planar?0:.72)+new V(.31,.15);
                        b.U=b.U.Rotate(V.I,planar?0:.72)+new V(.7,.16,planar?0:.18);
                    }
                },"斜向撞击");
                var w=e.Main;var m=w.Measure();var total=SpinAndOrbit(w);
                e.Advance();
                int count=mode==Contact.Merge?1:6;
                var hit=w.Events.Single(x=>x.Impact!=null);var delta=hit.Impact!;
                Require(w.Bodies.Count==count&&delta.Products.Length==count&&!w.Overlap());
                Near(w.Measure().Mass,m.Mass);
                Near((m.Momentum-w.Measure().Momentum).Length,0);
                Near((m.Center+m.Drift*w.Dt-w.Measure().Center).Length,0);
                Near((total-SpinAndOrbit(w)).Length,0);
                Near(delta.MassChange,0);Near(delta.VolumeChange,0);Near(delta.MomentumChange,0);Near(delta.AngularChange,0);
                Require(!planar||w.Bodies.All(b=>b.R.Z==0&&b.U.Z==0));
                var file="artifacts/check-files/impact-"+mode+"-"+planar+".aether";
                ProjectFile.Save(file,e);var re=ProjectFile.Read(file);
                var saved=re.Main.Events.Single(x=>x.Impact!=null);
                re.BranchOn(0,saved,true);
                Require(re.Main.Seed==17&&re.Main.Bodies.Count==2);
                re.Advance();Same(w,re.Main);
                Require(JsonSerializer.Serialize(w.Events)==JsonSerializer.Serialize(re.Main.Events),"event log differs");
                reports.Add(new{planar,mode=mode.ToString(),hit});
            }
            File.WriteAllText("artifacts/evidence/impact-budget.json",JsonSerializer.Serialize(reports));
        });
        test("different seeds change fragment orientation, preserve all IDs and linear momentum",()=>{
            var a=Pair(Contact.Fragment);var b=Pair(Contact.Fragment);
            b.Edit(w=>w.Seed=661,"种子");
            a.Advance();b.Advance();
            Require(a.Main.Bodies[0].R!=b.Main.Bodies[0].R&&a.Main.Seed!=b.Main.Seed);
            Require(a.Main.Bodies.Select(p=>p.Id).SequenceEqual(b.Main.Bodies.Select(p=>p.Id)));
            Near((a.Main.Measure().Momentum-b.Main.Measure().Momentum).Length,0);
        });
        test("abort grouped collision candidates without leaking a random seed, impact or partial snapshot",()=>{
            var e=Pair(Contact.Fragment);e.Compare([2,2,2,2]);var d=e.Worlds[3];
            d.Contact=Contact.Stop;
            Throws<SimulationFault>(e.Advance);
            Require(e.Now.BeforeImpacts.Count==0&&e.Worlds.All(w=>w.Seed==17&&w.Steps==0&&w.Bodies.Count==2));
            Require(e.Worlds.Take(3).All(w=>w.Events.Count==0)&&d.Events.Single().Kind=="接触暂停");
            d.Contact=Contact.Fragment;e.Advance();Require(e.Now.BeforeImpacts.Count==1);
            for(int i=1;i<4;i++)Same(e.Worlds[0],e.Worlds[i]);
        });
        test("archive both branches, edit vx exactly once, replay original impact after a fresh read",()=>{
            foreach(bool planar in new[]{true,false}){
                var e=Presets.Make("impact",planar);
                Go(e,1280);
                var original=e.Main.Copy();
                var hit=original.Events.Single(x=>x.Kind=="合并");
                Require(hit.A==2&&hit.B==3&&hit.Impact!=null&&original.Bodies.Count==2);
                var before=e.Now.Visit(0,hit,true);var after=e.Now.Visit(0,hit,false);
                Require(before[0].Steps+1==after[0].Steps&&before[0].Bodies.Count==3&&after[0].Bodies.Count==2);
                e.BranchEarlier(0,hit);
                var start=e.Main.Copy();
                Require(e.Selected?.Id==3&&e.Main.Bodies.Count==3);
                e.Edit(w=>w.Bodies[2].U=w.Bodies[2].U with{X=-.95},"赤砂 · 只改 vX");
                for(int i=0;i<3;i++){
                    var b=e.Main.Bodies[i];var a=start.Bodies[i];
                    Require(a.R==b.R&&a.U.Y==b.U.Y&&a.U.Z==b.U.Z&&(i==2?b.U.X==-.95:b.U.X==a.U.X));
                }
                e.Now.Title="改道 · 赤砂擦肩而过";
                e.Title="相遇与合并 · 双时间线";
                Go(e,(int)(original.Steps-e.Main.Steps));
                Require(e.Main.Bodies.Count==3&&e.Main.Events.All(x=>!x.ContactEvent));
                var alternate=e.Main.Copy();
                e.SwitchTimeline(0);
                var file=planar?"artifacts/check-files/impact-planar.aether":"artifacts/evidence/相遇与合并 · 双时间线.aether";
                ProjectFile.Save(file,e);
                string review="artifacts/check-files/replay-"+Guid.NewGuid().ToString("N");
                Require(Portability.VerifyEncounter(file,review),File.ReadAllText(Path.Combine(review,"encounter.json")));
                var bad=ProjectFile.Read(file);
                bad.Branches[0].Worlds[0].Bodies[2].R+=V.I*.01;
                string tampered=Path.Combine(review,"wrong.aether");
                ProjectFile.Save(tampered,bad);
                Require(!Portability.VerifyEncounter(tampered,Path.Combine(review,"negative")));
                var re=ProjectFile.Read(file);
                Require(re.Now.BeforeImpacts.Count==1&&re.Branches.Count==1);
                Same(original,re.Main);re.SwitchTimeline(0);Same(alternate,re.Main);
                Require(re.Now.BeforeEdits.Count==1);
                re.SwitchTimeline(0);var old=re.Main.Events.Single(x=>x.Kind=="合并");
                var rerun=re.Branches.Single();
                var originalEdit=rerun.Worlds[0].Events.Single(item=>item.EditEvent);
                var rewound=rerun.Visit(0,originalEdit,true)[0];
                Same(rewound,start);
                Require(start.Tracks.Zip(rewound.Tracks,(u,v)=>u.Points.SequenceEqual(v.Points)).All(x=>x)&&
                    start.Orbit.Series.SequenceEqual(rewound.Orbit.Series),"lost pre-edit observations");
                re.ChangeStep(.001);Go(re,2);
                re.BranchOn(0,old,true);Same(before[0],re.Main);
                re.Advance();Same(after[0],re.Main);
                Go(re,(int)(original.Steps-re.Main.Steps));Same(original,re.Main);
                Require(JsonSerializer.Serialize(re.Main.Events)==JsonSerializer.Serialize(original.Events));
                if(!planar)File.WriteAllText("artifacts/evidence/fork.json",JsonSerializer.Serialize(new{
                    originalStep=original.Steps,original.Time,hit,startStep=start.Steps,startTime=start.Time,
                    before=start.Bodies[2].U,after=start.Bodies[2].U with{X=-.95},
                    alternateCount=alternate.Bodies.Count,originalCount=original.Bodies.Count,reproduced=true}));
            }
        });
    }
}
