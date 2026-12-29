using Aether.Physics;
using System.IO.Compression;
using System.Text.Json;

static class ForceChecks
{
    const string Evidence="artifacts/evidence/";
    static void Check(bool ok,string message="law check failed"){if(!ok)throw new InvalidOperationException(message);}
    static void Near(double a,double b,double tol=1e-12)=>Check(Math.Abs(a-b)<tol,$"{a:R} ≠ {b:R} (tol {tol:G4})");
    static void Reject(Action action,string part=""){
        try{action();}catch(Exception e)when(e is SimulationFault or ArgumentException or InvalidDataException){
            Check(e.Message.Contains(part),e.Message);return;
        }
        throw new Exception("Unexpected success "+part);
    }
    static void Advance(Experiment e,int count){for(int i=0;i<count;i++)e.Advance();}
    static void Same(World x,World y)
    {
        Check(x.Time==y.Time&&x.Steps==y.Steps&&JsonSerializer.Serialize(x.Law)==JsonSerializer.Serialize(y.Law)&&
            x.Balance()==y.Balance()&&x.Bodies.Zip(y.Bodies).All(z=>z.First.R==z.Second.R&&z.First.U==z.Second.U));
    }
    public static void Register(Action<string,Action> test)
    {
        test("expression precedence, functions, bounded grammar and domain diagnostics",()=>{
            double Eval(string s)=>new ScalarFormula(s).Eval(.2,.8,.2,.3,1.5,1,2,3);
            Near(Eval("2^3^2 - 2^-2 - -2^2"),515.75);
            Near(Eval("min(1e-2, r) + max(m1,m2) + log(e) + cos(PI) + sqrt(4)"),2.81);
            Near(Eval("abs(-v) + tanh(0) + exp(0) + sin(pi*t) + (r0/r)^p/g"),.3+25d/3);
            Reject(()=>Eval("1/(v-0.3)"),"除数");Reject(()=>Eval("(-2)^.5"),"实数");
            Reject(()=>Eval("sqrt(r-1)"),"根号");Reject(()=>Eval("log(0)"),"对数");Reject(()=>Eval("exp(800)"),"溢出");
            Reject(()=>Eval(new string('1',321)),"320");Reject(()=>Eval(new string('-',40)+"1"),"解析");
            foreach(var s in new[]{"r,u","x = 1","sin(pi,2)","max(1)","1.2.3","(a)","1e800","M1.x","while(1)","2r"})Reject(()=>Eval(s));
            var draft=new Law{Formula="1/(1+v^2)"};draft.Validate();
            Check(draft.UsesSpeed&&!draft.UsesTime);
            var copy=draft.Copy();copy.Formula="cos(t)";
            Check(!copy.UsesSpeed&&copy.UsesTime&&draft.UsesSpeed);
        });
        test("129 exact control nodes, all midpoints, clamped tail, independent multipliers and signs",()=>{
            var w=Presets.Binary();var q=w.Law;
            q.CurveDomain=2;q.Curve=Enumerable.Range(0,129).Select(i=>Math.Sin(i*.125)).ToArray();
            for(int i=0;i<=128;i++){
                Near(q.CurveAt(i/64d),q.Curve[i]);
                if(i!=128)Near(q.CurveAt((i+.5)/64),.5*(q.Curve[i]+q.Curve[i+1]));
            }
            Near(q.CurveAt(500),q.Curve[^1]);
            Reject(()=>q.CurveAt(-.1));Reject(()=>new Law{Curve=[1]}.Validate());
            var b=w.Bodies[1];var a=w.Bodies[0];
            q.P=0;q.Range=1.25;q.RepelRadius=1;q.G=2;q.SignedPairs=true;
            q.Wave=.4;q.Period=2;q.Formula="m1+2*m2+v+t";a.Charge=-1;
            foreach(double r in new[]{.75,1,1.25,1.2501}){
                var probe=q.Probe(b,a,r,2,.5);
                double force=r>1.25?0:-.09*2*1.4*(r<1?-1:1)*Math.Sin(r*8)*3.6;
                Near(probe.RadialForce,force);Near(q.Probe(a,b,r,2,.5).RadialForce,force);
                Check(probe.InRange==(r<=1.25)&&probe.Reversed==(r<1));
            }
            q.Formula="1/(r-2)";Near(q.Probe(b,a,2,1,0).RadialForce,0);
            q.SetPair(a.Id,b.Id,0);Near(q.Probe(a,b,0,0,0).RadialForce,0);
        });
        test("explicit pair signs supersede charges symmetrically, retain momentum and potential",()=>{
            var w=Presets.Make("triangle").Main;
            var q=w.Law;q.SignedPairs=true;w.First!.Charge=-1;q.SetPair(2,1,1);q.SetPair(3,2,0);
            q.SetExtra(2,V.K);q.SetExtra(2,default);w.RestartSegment();
            Check(q.Sign(w.First,w.Bodies[1])==1&&q.Sign(w.First,w.Bodies[2])==-1&&q.PairOverride(2,3)==0);
            Check(w.PairAcceleration(1,2)==V.Zero&&w.PairAcceleration(2,1)==V.Zero);
            Check(w.HasEnergy&&!w.CanTree&&w.Measure().Momentum.Length<1e-12);
            Near(w.Measure().Potential,0);
            var clone=w.Copy();clone.Law.SetPair(1,2,null);Check(clone.Law.Pairs.Length==1&&w.Law.Pairs.Length==2);
            for(int j=0;j<300;j++)w.Step();
            Check(w.Measure().Momentum.Length<1e-12&&Math.Abs(w.Orbit.RelativeError(w.Measure()))<3e-6);
            Reject(()=>q.SetPair(1,1,1));Reject(()=>q.SetPair(1,2,-2));
            Reject(()=>{var x=w.Copy();x.Law.SetPair(1,4,1);x.Validate();},"不存在");
            Reject(()=>{var x=w.Copy();x.Law.Pairs=[new(1,2,1),new(1,2,0)];x.Validate();},"重复");
        });
        test("merge preserves surviving ID only, fragmentation drops old forces and restores on rewind",()=>{
            foreach(var mode in new[]{Contact.Merge,Contact.Fragment}){
                var w=Presets.Binary();
                w.Law.G=0;w.Contact=mode;w.Law.SetExtra(1,V.J*.01);w.Law.SetExtra(2,-V.J*.01);
                w.Law.SetPair(1,2,-1);w.Dt=.005;
                w.Bodies[0].U=V.I;w.Bodies[1].U=-V.I;
                foreach(var b in w.Bodies)b.Radius=.1;
                var e=Experiment.Create(w,"推力与接触");Advance(e,83);
                Check(w.Law.Pairs.Length==0&&w.Law.Extras.Length==(mode==Contact.Merge?1:0));
                if(mode==Contact.Merge)Check(w.Law.Extra(1)==V.J*.01);
                var before=e.Now.Visit(0,w.Events.Single(v=>v.Impact!=null),true)[0];
                Check(before.Law.Extras.Length==2&&before.Law.Pairs.Length==1);
                while(before.Steps<w.Steps)before.Step();
                Same(w,before);e.Validate();
            }
        });
        test("uniform field cancels from relative motion, drives respect body modes and planar projections",()=>{
            var e=Presets.Make("ellipse");var refWorld=e.Main.Copy();var field=new V(.05,-.15,.07);
            e.Edit(w=>w.Law.Field=field,"外场");
            for(int j=0;j<2048;j++){e.Advance();refWorld.Step();}
            var g=e.Main;
            for(int i=0;i<2;i++){
                Near((g.Bodies[i].R-refWorld.Bodies[i].R-field*(g.Time*g.Time*.5)).Length,0);
                Near((g.Bodies[i].U-refWorld.Bodies[i].U-field*g.Time).Length,0);
            }
            e.Edit(w=>{w.Law.Drag=.1;w.Law.SetExtra(2,new(.04,.05,.12));w.Bodies[1].Mode=Gravity.None;},"单体推力");
            var o=e.Main.Observe(2,1);
            Check(o.Causes.Length==3&&o.Causes.Select(v=>v.Id).Distinct().Count()==3);
            Near((o.Acceleration-o.Causes.Aggregate(V.Zero,(s,z)=>s+z.Acceleration)).Length,0);
            e.ConvertDimension(true,V.J);g=e.Main;
            Check(g.Law.Extra(2)==new V(.04,-.12)&&g.Law.Field==new V(.05,-.07));
            Advance(e,8);Check(g.Bodies.All(b=>b.R.Z==0&&b.U.Z==0));e.Validate();
            e.SwitchTimeline(0);Check(e.Main.Law.Extra(2).Z==.12);
        });
        test("exact linear drag loss, momentum and angular decay, zero centre invariant",()=>{
            var e=Presets.Make("binary");
            e.Edit(w=>{w.Law.Drag=.4;w.Law.G=0;foreach(var b in w.Bodies)b.U+=new V(.1,.2,-.1);},"线性阻力");
            var g=e.Main;var m=g.Measure();Advance(e,2560);
            double decay=Math.Exp(-.4*g.Time);
            Near((g.Measure().Momentum-m.Momentum*decay).Length,0);
            Near((g.Measure().Angular-m.Angular*decay).Length,0);
            var totals=g.Balance()!.Value;
            Near(totals.Residual,0);Near(totals.Dissipated,m.Kinetic*(1-decay*decay));
            Near(totals.DragPower,-.8*g.Measure().Kinetic);
            Check(!g.HasEnergy&&double.IsNaN(g.Measure().Energy)&&totals.DrivePower==0);
            var f=Presets.Make("binary");f.Edit(w=>w.Law.Drag=.08,"对称");Advance(f,3072);
            Near(f.Main.Measure().Momentum.Length,0);
        });
        test("work vs dissipation, replay past a transition, no work leaked by failed candidates",()=>{
            var e=Presets.Make("precession");
            e.Edit(w=>{
                w.Law.Drag=.1;w.Law.SetExtra(2,new(.04,.06,-.018));w.Law.Field=new(.012,.024,.05);
            },"外力");Advance(e,807);
            var c=e.Main.Copy();var info=c.Balance()!.Value;
            Check(Math.Abs(info.Residual)<1e-7&&Math.Abs(info.Work)>1e-5&&info.Dissipated>0);
            var d=e.Worlds[3];d.Law.Formula=$"1/(t-{d.Time+d.Dt:R})";d.Invalidate();
            Reject(e.Advance,"除数");Same(e.Main,c);d.Law.Formula="";d.Invalidate();Advance(e,112);
            e.Active=0;e.Edit(w=>w.Law.SetExtra(1,new(.02,0)),"推力");Advance(e,200);
            string path="artifacts/check-files/drive.aether";ProjectFile.Save(path,e);
            var s=ProjectFile.Read(path);
            Same(s.Now.SeekStep(807)[0],c);Same(e.Main,s.Main);Advance(e,380);Advance(s,380);Same(e.Main,s.Main);
            e.UndoEdit();Check(e.Main.Law.Extras.Length==1&&e.Main.Balance()!.Value.Dissipated>info.Dissipated);
        });
        test("invalid expressions and unstable velocity iteration reject the draft or step atomically",()=>{
            var e=Presets.Make("precession");
            var original=e.Main.Copy();
            Reject(()=>e.Main.Preflight(new Law{Formula="sqrt(r-2)"}),"根号");
            Same(e.Main,original);Check(e.Now.BeforeEdits.Count==0);
            var bad=e.Worlds[2];bad.Law.Formula="6000*v";bad.Invalidate();
            Reject(e.Advance,"未收敛");
            Check(e.Worlds.All(g=>g.Steps==0)&&bad.Events.Single().Kind=="失稳");
            Same(e.Main,original);
        });
        test("legacy speed formula retains explicit kicks across format migration and resave",()=>{
            var original=Presets.Make("ellipse");
            original.Edit(w=>{w.Law.Formula="1/(1+.2*v^2)";w.Law.LegacyVelocity=true;},"legacy");
            Advance(original,512);
            const string file="artifacts/check-files/old-speed.aether";
            using(var stream=File.Create(file)){
                stream.Write("AETHER01\n"u8);
                using var zip=new GZipStream(stream,CompressionLevel.Fastest);
                var raw=JsonSerializer.Serialize(original).Replace("\"Format\":"+Experiment.CurrentFormat,"\"Format\":2")
                    .Replace("power-vv2","power-vv1").Replace("\"LegacyVelocity\":true,","").Replace(",\"LegacyVelocity\":true","");
                Check(!raw.Contains("LegacyVelocity")&&raw.Contains("\"Format\":2"));
                zip.Write(System.Text.Encoding.UTF8.GetBytes(raw));
            }
            var e=ProjectFile.Read(file);
            Check(e.Format==Experiment.CurrentFormat&&e.Main.Law.LegacyVelocity);
            Advance(e,900);Advance(original,900);Same(e.Main,original.Main);
            ProjectFile.Save(file+".v3",e);var s=ProjectFile.Read(file+".v3");Advance(s,30);Advance(e,30);Same(s.Main,e.Main);
        });
        test("velocity-coupled formula + periodic modulation + drag converges quadratically, including 3D",()=>{
            var rows=new List<object>();
            var error=new double[3];World? previous=null;
            for(int k=0;k<4;k++){
                var w=Presets.Binary();
                w.Law.Formula="(m1+2*m2)/(1+0.12*v^2)+0.03*cos(t)";
                w.Law.Wave=.12;w.Law.Period=2.3;w.Law.Drag=.04;w.Law.Field=new(.006,-.012,.01);
                w.Law.SetExtra(2,new(.05,.01,.02));w.Dt=1d/(128<<k);w.RestartSegment();
                var seed=w.Copy(false);
                for(int i=0;i<(512<<k);i++)w.Step(false);
                rows.Add(new{seed,w.Time,w.Steps,w.Bodies});
                Check(!w.HasEnergy&&w.Balance()==null);
                if(previous!=null)error[k-1]=(w.Bodies[1].R-previous.Bodies[1].R).Length;
                previous=w;
            }
            for(int k=1;k<3;k++)Check(error[k-1]/error[k] is >3.8 and <4.2);
            File.WriteAllText(Evidence+"velocity-study.json",JsonSerializer.Serialize(rows));
        });
        test("mixed laws and drift measured in a nonzero-start interval with half-step replay",()=>{
            var e=Presets.Make("precession",false);
            e.Compare([2,2,2,2]);e.Branches.Clear();
            var a=e.Worlds[0];var b=e.Worlds[1];var c=e.Worlds[2];var d=e.Worlds[3];
            a.Law.Formula="(m1+2*m2)/(1+0.12*v^2)+0.03*cos(t)";
            a.Law.Wave=.12;a.Law.Period=2.3;a.Law.Drag=.04;a.Law.Field=new(.006,-.012,.01);
            a.Law.SetExtra(2,new(.05,.01,.02));
            b.Law.SetPair(1,2,-1);b.Law.Drag=.03;b.Law.Field=new(.012,.01);
            b.Law.SetExtra(1,new(-.001,.002,.015));b.Law.Soft=.02;
            c.Law.Formula="01+0.1*sin(t)+.05*v^2";c.Law.LegacyVelocity=true;
            c.Law.Range=2.8;c.Law.RepelRadius=.55;c.Law.CurveDomain=2;c.Law.Curve=[1,.98,.95,1.15,1.4];
            d.Law.Field=new(0,-.1);d.Law.SetPair(1,2,0);d.Law.SetExtra(2,new(.015,0));
            foreach(var group in e.Worlds){group.Contact=Contact.Ignore;group.SampleEvery=4;group.RestartSegment();}
            e.Now=Timeline.From(e.Worlds,"混合定律");Advance(e,1024);
            var study=IntervalStudy.Run(e,.25,1,6,true);
            IntervalExport.Write(Evidence+"mixed-interval",study);
            Check(study.Segments.Length==1&&study.Segments[0].Seed[1].Orbit.Work!.Dissipated>0);
            Check(Math.Abs(b.Balance()!.Value.Residual)<1e-7&&Math.Abs(d.Balance()!.Value.Residual)<1e-11);
            Check(!a.HasEnergy&&a.Balance()==null&&c.Law.LegacyVelocity&&!c.HasEnergy);
            ProjectFile.Save(Evidence+"mixed.aether",e);
            var copy=ProjectFile.Read(Evidence+"mixed.aether");Advance(e,128);Advance(copy,128);
            for(int j=0;j<4;j++)Same(e.Worlds[j],copy.Worlds[j]);
        });
        test("lesson files reject inconsistent lessons, missing samples and wrong force data",()=>{
            var e=Laboratory.Create("damping",0,true,true);Advance(e,64);
            var session=e.Lab!;session.Hidden=true;e.Validate();
            e.Main.Orbit.Work=null;Reject(e.Validate);
            var broken=Laboratory.Create("ellipse");Advance(broken,300);
            broken.Lab!.Samples.RemoveAt(1);Reject(broken.Validate);
            var pending=Laboratory.Create("formula");
            pending.Lab!.Choice=-1;Reject(pending.Validate);
            var missing=Laboratory.Create("precession");
            missing.Main.Orbit.Peri.Clear();Reject(missing.Validate);
            var changed=Laboratory.Create("resonance");changed.Main.Law.P=3;Reject(changed.Validate);
            var final=Laboratory.Create("solar");Advance(final,128);
            final.Lab!.Samples[^1]=final.Lab.Samples[^1] with{A=0};Reject(final.Validate);
            var brush=Laboratory.Create("brush",2,false,true);
            brush.Main.Law.Curve[64]=.9;Reject(brush.Validate);
            var fresh=Laboratory.Create("launch");fresh.Edit(w=>w.Law.Drag=.01,"新定律");
            Check(fresh.Lab==null);
        });
        test("100 radial cycles with the Newton formula, identical law fixture, sampled curve and work",()=>{
            var a=Presets.Binary();a.Dt=1d/1024;
            var b=a.Copy();b.Law.P=0;b.Law.Formula="(r0/r)^2";b.RestartSegment();
            double dr=0,dv=0;
            while(a.Orbit.Peri.Count<=100&&a.Time<710){
                a.Step(false);b.Step(false);
                dr=Math.Max(dr,(a.Bodies[1].R-b.Bodies[1].R).Length);
                dv=Math.Max(dv,(a.Bodies[1].U-b.Bodies[1].U).Length);
            }
            Check(b.Orbit.Peri.Count==101&&dr<5e-9&&dv<5e-9);
            double angle=(a.Orbit.Peri[100].Angle-b.Orbit.Peri[100].Angle)*Precision.Degrees;
            Near(angle,0,1e-6);
            var e=Presets.Make("precession",true);
            e.Compare([2,2,2,2]);e.Branches.Clear();
            e.Title="定律对照 · 四组同初态";e.Scenario="force-comparison";
            for(int j=1;j<=3;j++){
                var w=e.Worlds[j];var card=Laboratory.Cards.Where(c=>c.IsLaw).ElementAt(j-1);
                Laboratory.SetExample(w.Law,card,card.Values[0]);w.SampleEvery=6;w.RestartSegment();
            }
            e.Worlds[0].SampleEvery=6;e.Now=Timeline.From(e.Worlds,"牛顿 · 公式 · 手绘 · 阻力");
            e.Active=3;e.View.Frame=1;e.View.LatestOrbit=false;e.View.PlaneSpan=4.7;
            Advance(e,4096);ProjectFile.Save(Evidence+e.Title+".aether",e);
            var s=ProjectFile.Read(Evidence+e.Title+".aether");
            var audit=Path.Combine(Evidence,"laws-local");
            RequireAudit(Portability.VerifyLaws(Evidence+e.Title+".aether",audit));
            void RequireAudit(bool ok){Check(ok,File.ReadAllText(Path.Combine(audit,"laws.json")));}
            var bad=ProjectFile.Read(Evidence+e.Title+".aether");
            bad.Main.Orbit.Work!.Dissipated+=.001;
            const string invalid="artifacts/check-files/bad-budget.aether";
            ProjectFile.Save(invalid,bad);
            Check(!Portability.VerifyLaws(invalid,Path.Combine(audit,"negative")));
            IntervalExport.Write(Evidence+"law-interval",IntervalStudy.Run(s,0,4,8,true));
            var q=e.Worlds[2].Law;
            File.WriteAllText(Evidence+"force-review.json",JsonSerializer.Serialize(new{
                a.Steps,a.Time,dr,dv,angle,reference=a.Orbit.Peri[^1],custom=b.Orbit.Peri[^1],
                curve=Enumerable.Range(0,273).Select(i=>q.Probe(a.Bodies[1],a.Bodies[0],.0078125*(i+1),1,0)),
                end=e.Main.Balance()}));
            Advance(s,1000);Advance(e,1000);for(int j=0;j<4;j++)Same(e.Worlds[j],s.Worlds[j]);
        });
    }
}
