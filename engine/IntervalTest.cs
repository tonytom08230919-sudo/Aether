using Aether.Physics;
using Godot;
using System.Diagnostics;
using System.Text.Json;

namespace Aether;

public partial class Main
{
    private IEnumerable<int> CompatibilityTest()
    {
        Pause();
        var name=Arg("legacy");
        ReadSaved(name);
        while(_modal=="busy")yield return 2;
        yield return 3;
        AssertUi(_sim.Four&&CommonIndex()==100&&_paused,"open original v0.1.0 four-universe sample");
        var expected=_sim.Worlds.Select(w=>w.Copy()).ToArray();
        Click("split");yield return 4;Click("splitFrame");yield return 3;
        AssertUi(View.LocalFrames,"choose local split frames for a legacy project");
        Press(Key.S,true);yield return 3;Fill("旧版样本续算");yield return 3;
        while(_modal=="busy")yield return 3;
        yield return 3;
        string saved=Directory.GetFiles(Saves,"*.aether").Single();
        Load(Presets.Make("blank"));yield return 3;ReadSaved(saved);
        while(_modal=="busy")yield return 3;
        yield return 4;
        AssertUi(Split&&View.LocalFrames,"split preferences survive save and reopen");
        Same(expected,_sim.Worlds,"legacy state survives v0.6.0 round trip");
        for(int k=0;k<548;k++)Timeline.Advance(expected);
        CrossStep(548);yield return 3;
        Same(expected,_sim.Worlds,"v0.1.0 project continues on v0.6.0");
        Click("toOverlay");yield return 4;
        var old2=Arg("legacy2");
        if(old2!=""){
            Load(Presets.Make("blank"));yield return 3;ReadSaved(old2);
            while(_modal=="busy")yield return 2;
            yield return 4;
            AssertUi(_sim.Four&&_sim.Format==Experiment.CurrentFormat&&_paused,"open original v0.2.0 three-segment project");
            var segments=IntervalStudy.Run(_sim,_sim.Now.Frames[0].Time,W.Time,13);
            AssertUi(segments.Segments.Length==3,"v0.2.0 edits and step boundaries preserved");
            var previous=_sim.Worlds.Select(w=>w.Copy()).ToArray();
            for(int i=0;i<548;i++)Timeline.Advance(previous);
            CrossStep(548);yield return 3;Same(previous,_sim.Worlds,"v0.2.0 project continues on v0.6.0");
        }
        var old3=Arg("legacy3");
        if(old3!=""){
            Load(Presets.Make("blank"));yield return 3;ReadSaved(old3);
            while(_modal=="busy")yield return 2;
            yield return 4;
            AssertUi(_sim.Format==Experiment.CurrentFormat&&_paused&&W.Bodies.Count==2&&_sim.Branches.Count==1&&
                W.Steps==1280,"open original v0.3.0 dual-timeline project");
            Press(Key.L);yield return 4;Click("switch0");yield return 4;
            AssertUi(W.Bodies.Count==3&&W.Steps==1280&&_sim.Now.BeforeEdits.Count==1,"v0.3.0 archive restores flyby");
            var other=W.Copy();other.Step();CrossStep(1);
            Same([other],[W],"v0.3.0 alternate timeline continues on v0.6.0");
        }
        var old4=Arg("legacy4");
        if(old4!=""){
            Load(Presets.Make("blank"));yield return 3;ReadSaved(old4);
            while(_modal=="busy")yield return 2;
            yield return 4;
            AssertUi(_sim.Format==Experiment.CurrentFormat&&_paused&&_sim.Four&&
                _sim.Worlds.All(w=>w.Steps==4096&&w.Time==4)&&_sim.Worlds[1].Law.P==0,"open original v0.4.0 four-law project");
            var previous=_sim.Worlds.Select(w=>w.Copy()).ToArray();
            for(int i=0;i<548;i++)Timeline.Advance(previous);
            CrossStep(548);yield return 3;Same(previous,_sim.Worlds,"v0.4.0 laws continue on v0.6.0");
        }
        var old5=Arg("legacy5");
        if(old5!=""){
            Load(Presets.Make("blank"));yield return 3;ReadSaved(old5);
            foreach(int f in FilesSettled())yield return f;
            AssertUi(_sim.Format==Experiment.CurrentFormat&&_paused&&_sim.Challenge is {Won:true,EndStep:2217}&&
                _sim.Branches.Count==1&&_sim.Branches[0].Trial is {Won:false,Closed:true},"open original v0.5.0 two-attempt challenge");
            var solved=W.Copy();
            Press(Key.R);foreach(int f in Settled())yield return f;
            AssertUi(W.Steps==0&&_sim.Reviewing&&_sim.Branches.Count==1&&!_sim.Challenge!.Won,"v0.5.0 challenge returns to start without a new branch");
            Press(Key.End);yield return 3;Same([solved],[W],"v0.5.0 solved attempt restored");
            solved.Step();CrossStep(1);Same([solved],[W],"v0.5.0 solution continues on v0.6.0");
        }
        var examples=Examples();
        AssertUi(examples.Length>=10,"all bundled examples are discoverable");
        foreach(var file in examples){
            var e=ProjectFile.Read(file);
            long epoch=e.Main.Steps;
            e.Advance();
            if(Path.GetFileName(file) is Portability.StartPuzzle or Portability.WonPuzzle or Portability.ClusterSample or Portability.BloomSample or Portability.PairSample or Portability.CursorSample){
                AssertUi(e.Main.Steps==epoch+1&&!e.Four&&e.Format==Experiment.CurrentFormat,"load and advance "+Path.GetFileName(file));
                continue;
            }
            if(e.Scenario=="impact"){
                AssertUi(e.Branches.Count==1&&e.Main.Bodies.Count==2&&e.Branches[0].Worlds[0].Bodies.Count==3,"open the dual-timeline sample");
                continue;
            }
            AssertUi(e.Four&&e.Worlds.All(w=>w.Time==e.Main.Time),"load and advance "+Path.GetFileName(file));
            if(Path.GetFileName(file).Contains("三段")){
                Load(e);yield return 4;
                AssertUi(!SharedOrbitStart&&SelectedPeri()<0,"different observation epochs cannot share a periapsis number");
                Click("page2");yield return 3;foreach(var wait in SelectPlot(6))yield return wait;
                Click("exportCsv");yield return 3;Click("stride");yield return 3;Fill("13");yield return 3;
                Click("runReplay");yield return 3;while(_modal=="busy")yield return 2;
                yield return 4;
                AssertUi(_interval?.Segments.Length==3&&_interval.Segments.Sum(s=>s.Differences.Length)==12,
                    "replay the three-segment example after reopening");
            }
        }
    }
    private IEnumerable<int> AnalysisProfile()
    {
        Load(Presets.Make("precession"));
        var win=GetWindow();var resolution=new Vector2I(2560,1440);
        win.Borderless=true;win.Size=resolution;
        yield return 6;
        if(win.Size!=resolution){
            win.ContentScaleMode=Window.ContentScaleModeEnum.Viewport;
            win.ContentScaleAspect=Window.ContentScaleAspectEnum.Keep;win.ContentScaleSize=resolution;
            yield return 10;
        }
        var pixels=GetViewport().GetTexture().GetSize();
        AssertUi(pixels.X==2560&&pixels.Y==1440&&Size.X==2560&&Size.Y==1440,"full 1440p render target");
        var monitor=win.CurrentScreen;
        var screen=DisplayServer.ScreenGetSize(monitor);
        var scale=DisplayServer.ScreenGetScale(monitor);
        var client=win.Size;
        var profileSession=_sim;
        bool unchanged=true;
        CrossStep(185000);
        _mouse=new(-50,-50);_sim.Speed=1.5;View.Quality=1;
        double seconds=double.TryParse(Arg("duration"),out var duration)?Math.Clamp(duration,3,35):10;
        var reports=new List<object>();
        var traces=new Dictionary<string,List<double>>();
        foreach(var mode in new[]{"split","phase","separation"}){
            _page=mode=="split"?Page.Compare:Page.Analysis;
            View.Split=mode=="split";_graph=mode=="phase"?5:10;
            _dirty=true;TogglePlay();
            double warm=_now;
            do{yield return 1;}while(_now-warm<2);
            var clock=new FrameIntervals();
            double start=W.Time;long step=W.Steps;
            var frames=clock.Milliseconds;
            double elapsed=0;
            while(elapsed<seconds){
                elapsed=clock.Record();
                if(Size.X!=2560||Size.Y!=1440||!ReferenceEquals(profileSession,_sim))unchanged=false;
                if(elapsed>=seconds)break;
                View.Yaw=elapsed*.43;_chartAngle=.5+elapsed*.47;
                _chartTilt=.55+.35*Math.Sin(elapsed*.48);
                _dirty=true;yield return 1;
            }
            Pause();
            AssertUi(clock.Complete,mode+" recorded every frame interval");
            var times=frames.Order().ToArray();
            double Q(double p)=>times[(int)Math.Ceiling(p*times.Length)-1];
            var report=new{mode,pauses=clock.Pauses,elapsedTicks=clock.ElapsedTicks,frequency=Stopwatch.Frequency,frames=times.Length,elapsed,median=Q(.5),p95=Q(.95),p99=Q(.99),max=times[^1],
                requested=_sim.Speed,actual=(W.Time-start)/elapsed,h=W.Dt,steps=W.Steps-step,samples=W.Orbit.Series.Count,
                passesFrameTarget=Q(.95)<=16.7,withinOnePercent=Math.Abs((W.Time-start)/elapsed/_sim.Speed-1)<=.01};
            GD.Print(JsonSerializer.Serialize(report));reports.Add(report);traces[mode]=frames;
            unchanged&=win.Size==client&&win.CurrentScreen==monitor&&DisplayServer.ScreenGetSize(monitor)==screen&&
                DisplayServer.ScreenGetScale(monitor)==scale&&GetViewport().GetTexture().GetSize()==pixels;
            AssertUi(W.Steps>step&&_sim.Worlds.Length==4&&_sim.Speed==1.5&&
                _sim.Worlds.All(g=>g.Steps==W.Steps&&g.Time==W.Time&&g.Dt==1d/1024&&g.Bodies.Count==2),
                mode+" clocks and fixed step");
            yield return 4;Still("profile-"+mode);
        }
        Evidence("profile",new{unchanged,display=screen.ToString(),scale,texture=pixels.ToString(),client=win.Size.ToString(),renderer=RenderingServer.GetCurrentRenderingMethod(),
            gpu=RenderingServer.GetVideoAdapterName(),reports});
        Evidence("frame-times",traces);
        AssertUi(unchanged,"profile render target, window and display remained stable");
    }
    private IEnumerable<int> IntervalTest()
    {
        Load(Presets.Make("precession"));CrossStep(9280);yield return 4;
        Click("page2");yield return 3;Click("precisionAnalysis");yield return 3;
        Click("halfStep");yield return 3;Click("endPrecision");yield return 3;
        CrossStep(16883);yield return 3;
        var baseline=_sim.Worlds.Select(w=>w.Copy()).ToArray();
        Click("exportCsv");yield return 3;
        Click("from");yield return 3;Fill("0.333333");yield return 3;
        Click("until");yield return 3;Fill("16.2641");yield return 3;
        Click("stride");yield return 3;Fill("17");yield return 3;
        AssertUi(_from==.333333&&_until==16.2641&&_spacing==17,"explicit interval and sampling cadence");
        Still("01-settings");Click("runReplay");yield return 3;
        while(_modal=="busy")yield return 2;
        yield return 3;
        AssertUi(_interval?.Segments.Length==2&&_interval.Refined,"step change creates independent replay segments");
        var report=_interval!;
        AssertUi(report.FirstTime>=_from&&report.LastTime<=_until&&report.Segments[0].LastStep==9279&&
            report.Segments[1].FirstStep==9280&&report.Segments.All(s=>s.Differences.Length==4),"closed bounds and half-step checks");
        AssertUi(report.Segments.All(s=>s.Points.All(p=>p.Time>=_from&&p.Time<=_until)),"every observation is inside the requested interval");
        Click("next");yield return 3;Still("02-replayed");
        Click("saveReplay");yield return 3;
        while(_modal=="busy")yield return 2;
        yield return 3;
        var dir=Directory.GetDirectories(Exports).Single();
        AssertUi(File.Exists(Path.Combine(dir,"replay.json"))&&File.ReadLines(Path.Combine(dir,"observations.csv")).Count()==report.Rows+1&&
            File.ReadLines(Path.Combine(dir,"peri.csv")).Count()>4,"export contains initial states, synchronized observations and periapses");
        Evidence("interval",new{report.RequestedFrom,report.RequestedTo,report.FirstTime,report.LastTime,report.Rows,
            segments=report.Segments.Select(s=>new{s.FirstStep,s.LastStep,s.Stride,s.Differences})});
        Click("plotSegment");yield return 3;
        AssertUi(_replayed?.Length==4&&_replayed[0].Samples.First().Time==report.Segments[1].FirstTime,"plot uses the selected recomputed segment");
        foreach(var wait in SelectPlot(5))yield return wait;
        var angle=_chartAngle;var at=FindButton("phaseSpace").R.GetCenter();
        Pointer(at,true);Pointer(at+new Vector2(86,42));Pointer(at+new Vector2(86,42),false);
        yield return 4;
        AssertUi(_chartAngle!=angle,"rotate 3D phase portrait");Still("03-phase");
        Click("clearInterval");yield return 3;
        AssertUi(_replayed==null&&_from==null&&_until==null,"return to the live series");
        Same(baseline,_sim.Worlds,"interval, export and chart interaction preserve original trajectory");
        Click("page1");yield return 3;Click("units");yield return 3;Click("physical");yield return 3;
        Click("finishUnits");yield return 3;
        Click("page2");yield return 3;Click("exportCsv");yield return 3;
        Click("from");yield return 3;Fill((3*Units.TimeFactor).ToString("R"));yield return 3;
        Click("until");yield return 3;Fill((W.Time*Units.TimeFactor).ToString("R"));yield return 3;
        AssertUi(Math.Abs(_from!.Value-3)<1e-12&&_until==W.Time,"day input preserves exact final grid time");
        Click("stride");yield return 3;Fill("1.5");yield return 2;
        AssertUi(_modal=="edit"&&_spacing==0&&_error!="","reject a fractional sampling stride");
        Fill("1");yield return 3;
        Click("runReplay");Press(Key.Escape);
        while(_modal=="busy")yield return 2;
        yield return 3;
        AssertUi(_modal=="export"&&_interval==null&&_intervalMessage.Contains("取消"),"Escape cancels a study without publishing partial results");
        Same(baseline,_sim.Worlds,"cancelled replay and physical display preserve original state");

        Load(Presets.Make("ellipse"));yield return 4;
        Press(Key.C);yield return 3;Click("perturbVz");yield return 3;
        Click("delta");yield return 3;Fill("-0.0002");yield return 3;
        Still("04-perturb");Click("fourDelta");yield return 3;
        AssertUi(_sim.Four&&_sim.Worlds.All(w=>w.Law.P==2)&&_sim.Worlds[3].Bodies[1].U.Z==-3*.0002,"signed velocity perturbation in space");
        CrossStep(6420);yield return 4;
        Click("page2");yield return 3;foreach(var wait in SelectPlot(10))yield return wait;Still("05-divergence");
        foreach(var wait in SelectPlot(11))yield return wait;
        AssertUi(_graph==11&&Difference(_sim.Worlds[1],false)>0,"velocity separation at same time");
        Click("page1");yield return 3;
        var originals=_sim.Worlds.Select(w=>w.Copy()).ToArray();
        foreach(int kind in new[]{5,0,1,2,4,3}){
            Click("units");yield return 3;Click("frame"+kind);yield return 3;
            AssertUi(_q.Frame==kind,"reference selected "+kind);
            if(kind==3)Still("06-frame");
            Click("finishUnits");yield return 3;
            var a=W.Bodies[0];var b=W.Bodies[1];
            var frame=_q.Basis;
            V gap=frame.Point(b.R)-frame.Point(a.R);
            V speed=frame.Velocity(b.R,b.U)-frame.Velocity(a.R,a.U);
            AssertUi(Math.Abs(gap.Length-(b.R-a.R).Length)<1e-12&&
                Math.Abs(gap.Unit().Dot(speed)-(b.R-a.R).Unit().Dot(b.U-a.U))<1e-12,"distance and radial speed invariant "+kind);
        }
        Press(Key.I);yield return 3;Click("read4");yield return 3;Still("07-observatory");
        Click("readDone");yield return 3;Click("split");yield return 5;
        AssertUi(_panes.Count==4&&_panes.All(p=>p.Child._q.Source==W),"all panes use the main reference by default");
        Click("splitFrame");yield return 5;
        AssertUi(_panes.All(p=>p.Child._q.Source==p.Child.W),"synchronized panes can use local frames");
        Still("08-local");Click("toOverlay");yield return 4;
        Same(originals,_sim.Worlds,"frame, observatory and split selections leave all four states untouched");
        Load(Presets.Make("ellipse",true));yield return 3;Press(Key.C);yield return 3;
        AssertUi(!_hits.Any(z=>z.Name is "perturbZ" or "perturbVz"),"planar perturbation omits both vertical axes");
    }
}
