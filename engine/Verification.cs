using Aether.Physics;
using Godot;
using System.Diagnostics;
using System.Text.Json;
namespace Aether;

// Driven only by explicit --verify=... arguments. Uses the same hit targets and input path as interactive use.
public partial class Main
{
    private IEnumerator<int>? _test;
    private long _nextTest;
    private readonly List<string> _checks=[];
    private static readonly JsonSerializerOptions Indented=new(){WriteIndented=true};
    private void Evidence(string name,object data)=>File.WriteAllText(Path.Combine(_outputDir,name+".json"),JsonSerializer.Serialize(data,Indented));
    private void AssertUi(bool passed,string name)
    {
        if(!passed)throw new InvalidOperationException(name+" (modal="+_modal+", notice="+_toast+", error="+_error+")");
        _checks.Add(name);GD.Print("PASS "+name);
    }
    private void WriteResult(string error="")
    {
        var win=GetWindow();
        Evidence("result",new {run=_demo,passed=error=="",error,checks=_checks,frames=_frames,viewport=Size.ToString(),native=win.Size.ToString(),canvas=Arg("canvas"),
            inputIsolated=!IsProcessingInput()&&win.GuiDisableInput,unfocusable=win.Unfocusable,position=win.Position.ToString(),
            gpu=RenderingServer.GetVideoAdapterName(),renderer=RenderingServer.GetCurrentRenderingMethod()});
    }
    partial void RunVerification()
    {
        if(_frames<9||_frames<_nextTest)return;
        lock(_gate){
            try{
                _test??=(_demo switch{
                    "flow"=>UiTest(),"physics"=>ScienceTest(),"screens"=>VisualTest(),"compare"=>SplitTest(),"lab"=>LabTest(),
                    "particles"=>ParticleTest(),
                    "playback"=>PlaybackTest(),"observer"=>ObserverTest(),"workspace"=>WorkspaceTest(),"restore6"=>RestorePlayback(),
                    "guide"=>GuideTest(),
                    "classroom"=>ClassroomTest(),"laws"=>LawTest(),
                    "lawlesson"=>LawLessonTest(),"restore4"=>RestoreLawTest(),
                    "builder"=>BuilderTest(),
                    "history"=>HistoryTest(),"restore3"=>RestoreTest(),
                    "encounterclip"=>EncounterClip(),"lawclip"=>LawClip(),
                    "stress" or "artperf"=>StressTest(),
                    "plates"=>GalleryProof(),
                    "orbitloop"=>Turntable(),
                    "artclip"=>ArtClip(),
                    "art"=>ArtTest(),
                    "scale"=>ComputeTest(),
                    "sharing"=>SharingTest(),"restore5"=>RestoreChallenge(),
                    "interval"=>IntervalTest(),
                    "compatibility"=>CompatibilityTest(),"profile"=>AnalysisProfile(),
                    "export"=>OutputTest(),"perf"=>PerformanceTest(),"clip"=>CameraClip(),"labclip"=>LaboratoryClip(),
                    _=>throw new ArgumentException("Unknown test "+_demo)
                }).GetEnumerator();
                if(!_test.MoveNext()){
                    WriteResult();GD.Print("AETHER PASS "+_demo);GetTree().Quit();_nextTest=long.MaxValue;
                }else _nextTest=_frames+Math.Max(1,_test.Current);
            }catch(Exception e){
                WriteResult(e.ToString());GD.PrintErr("AETHER CHECK FAILED "+e);GetTree().Quit(2);_nextTest=long.MaxValue;
            }
        }
    }
    private void Pointer(Vector2 xy,bool? pressed=null,MouseButton button=MouseButton.Left,bool twice=false)
    {
        if(pressed==null){
            using var m=new InputEventMouseMotion{Position=xy*_ui,Relative=(xy-_mouse)*_ui};_Input(m);
        }else{
            using var m=new InputEventMouseButton{Position=xy*_ui,ButtonIndex=button,Pressed=pressed.Value,DoubleClick=twice};_Input(m);
        }
    }
    private void Press(Key key,bool control=false)
    {
        using var ev=new InputEventKey{Pressed=true,Keycode=key,CtrlPressed=control};_Input(ev);ev.Pressed=false;_Input(ev);
    }
    private Zone FindButton(string id)
    {
        var item=_hits.LastOrDefault(z=>z.Name==id);
        if(item.Name!=id)throw new Exception("No button "+id+" on "+_modal+"/"+_page+" in "+string.Join(" ",_hits.Select(z=>z.Name))+" / "+_toast);
        return item;
    }
    private void Click(string id)
    {
        var rect=FindButton(id).R;
        var xy=rect.GetCenter();
        Pointer(xy);
        if(UnderMouse()?.Name!=id)throw new Exception(id+" is obscured by "+UnderMouse()?.Name);
        Pointer(xy,true);Pointer(xy,false);
    }
    private void Fill(string value){_entry.Text=value;Click("apply");}
    private IEnumerable<int> SelectPlot(int id)
    {
        if(GraphSet(_graph)!=GraphSet(id)){Click("plotSet"+GraphSet(id));yield return 3;}
        Click("graph"+id);yield return 3;
        if(_graph!=id)throw new InvalidOperationException("Failed to select graph "+id);
    }
    private void Still(string name){
        _toast="";Capture(name+".png");
    }
    private void CrossStep(int n){
        for(int i=0;i<n;i++)_sim.Advance();
        _dirty=true;
    }
    private void Same(World[] a,World[] b,string title)
    {
        bool ok=a.Length==b.Length;
        for(int j=0;j<a.Length&&ok;j++){
            var u=a[j];var v=b[j];
            ok=u.Time==v.Time&&u.Steps==v.Steps&&u.Dt==v.Dt&&u.Bodies.Count==v.Bodies.Count&&u.Law.P==v.Law.P&&
                u.Events.SequenceEqual(v.Events)&&u.Orbit.Peri.SequenceEqual(v.Orbit.Peri)&&u.Tracks.Count==v.Tracks.Count&&
                u.Tracks.Zip(v.Tracks,(t,h)=>t.Points.SequenceEqual(h.Points)).All(x=>x)&&
                u.Bodies.Zip(v.Bodies,(p,q)=>p.Id==q.Id&&p.Mass==q.Mass&&p.R==q.R&&p.U==q.U).All(x=>x);
        }
        AssertUi(ok,title);
    }
    private IEnumerable<int> UiTest()
    {
        Pause();
        var baseline=_sim.Worlds.Select(w=>w.Copy()).ToArray();
        Click("ortho");yield return 4;
        AssertUi(View.Ortho&&!W.Planar,"3D motion survives top-down camera");
        Click("perspective");yield return 3;
        Press(Key.H);yield return 3;Press(Key.H);yield return 3;
        Same(baseline,_sim.Worlds,"camera and immersive toggles preserve state");
        Click("new");yield return 3;
        Click("lib2");yield return 3;
        Click("preset_blank");yield return 4;
        AssertUi(W.Planar&&View.Ortho&&W.Bodies.Count==0,"blank planar template");
        Click("add");yield return 3;Click("add0");yield return 3;
        var center=_q.Middle;Pointer(center);Pointer(center,true);Pointer(center,false);yield return 3;
        AssertUi(W.Bodies.Count==1&&W.First!.R.Length<1e-5&&W.First.Kind==Kind.Star,"click creates star at origin");
        Click("add");yield return 3;Click("add1");yield return 3;
        var xy=center+new Vector2((float)_q.Pixels,0);var release=xy-new Vector2(0,(float)(_q.Pixels*_dragScale*Math.Sqrt(1.05)));
        Pointer(xy);Pointer(xy,true);Pointer(release);yield return 3;
        AssertUi(_preview!=null&&_preview.Count>10&&W.Time==0&&W.Bodies.Count==1,"drag preview does not commit");
        var predicted=_preview![1];Still("01-preview");
        Press(Key.Escape);yield return 3;
        AssertUi(_creating==null&&W.Bodies.Count==1&&W.Steps==0,"cancel discards preview");
        Press(Key.B);yield return 2;Click("add1");yield return 3;
        Pointer(xy);Pointer(xy,true);Pointer(release);Pointer(release,false);yield return 4;
        AssertUi(W.Bodies.Count==2&&W.Bodies[1].U.Y>1&&W.Bodies[1].U.Z==0,"drag sets velocity");
        Click("step");yield return 3;
        var first=W.Bodies[1];
        AssertUi((predicted-(first.R-W.Measure(false).Drift*W.Dt)).Length<1e-10,"preview matches committed first integration step");
        Press(Key.Space);yield return 17;Press(Key.Space);yield return 3;
        AssertUi(_paused&&W.Steps>1,"play and pause advance physics");
        Click("perspective");yield return 3;
        AssertUi(!View.Ortho&&W.Planar,"flat physics in free camera");
        Click("inspector0");yield return 3;
        Click("power");yield return 3;Fill("2.001");yield return 3;
        AssertUi(W.Law.P==2.001,"exact exponent entry");
        Press(Key.Z,true);yield return 4;
        AssertUi(W.Law.P==2&&_sim.Reviewing&&_sim.Branches.Count==0&&HistoryWorld.Law.P==2.001,"restore retained edit");
        Click("compare");yield return 2;Click("fourDifferent");yield return 3;
        AssertUi(_sim.Four&&_sim.Worlds[1].Law.P==2.001,"create four universes");
        Click("world1");yield return 3;Click("power");yield return 3;Fill("2.003");yield return 3;
        AssertUi(W.Name=="B"&&W.Law.P==2.003&&_sim.Worlds[0].Law.P==2&&_sim.Worlds[3].Law.P==2.1,"editor touches B only");
        Click("vis1");yield return 3;CrossStep(4520);yield return 4;
        AssertUi(!View.Visible[1]&&_sim.Worlds.All(z=>z.Time==W.Time&&z.Tracks.Last().Points.Count>50),"hidden universe continues sampling");
        Click("vis1");yield return 3;
        Click("save");yield return 3;Fill("工作流验证");yield return 3;
        while(_modal=="busy")yield return 2;
        // The async completion can clear the busy dialog during _Process.
        // Let the main controls register their hit targets on the next draw.
        yield return 2;
        AssertUi(Directory.GetFiles(Saves,"*.aether").Length>0,"save via UI");
        var control=_sim.Worlds.Select(w=>w.Copy()).ToArray();
        Click("open");yield return 3;Click("save0");yield return 3;
        while(_modal=="busy")yield return 2;
        yield return 2;
        AssertUi(_paused&&_sim.Active==1&&_sim.Four,"load active universe while paused");
        Same(control,_sim.Worlds,"restore worlds, history, events, velocities");
        for(int i=0;i<200;i++)Timeline.Advance(control);
        CrossStep(200);yield return 3;
        Same(control,_sim.Worlds,"uninterrupted and resumed runs agree");
        Click("dimension");yield return 3;Click("project");yield return 3;
        AssertUi(!W.Planar&&_sim.Branches[^1].Worlds[0].Planar,"3D copy preserves source timeline");
        Click("body2");yield return 3;Click("editSelected");yield return 3;
        Click("property1");yield return 3;Click("vel2");yield return 3;Fill("0.35");yield return 3;Click("applyBody");yield return 3;
        CrossStep(400);yield return 3;
        double z=W.Bodies[1].R.Z;
        AssertUi(z>0,"edit vertical velocity");
        Click("ortho");yield return 3;Click("perspective");yield return 3;
        AssertUi(W.Bodies[1].R.Z==z,"switching projection preserves height");
        Click("dimension");yield return 3;Click("project");yield return 3;
        AssertUi(W.Planar&&W.Bodies[1].R.Z==0&&_sim.Branches[^1].Worlds[1].Bodies[1].R.Z==z,"flatten in separate copy");
        Click("timeline");yield return 3;Click("switch"+(_sim.Branches.Count-1));yield return 3;
        AssertUi(!W.Planar,"switch back to retained 3D frame");
        Click("inspector0");yield return 3;Click("fullLaw");yield return 3;
        Click("ruleTab2");yield return 3;Click("expression");yield return 3;Fill("1 + 0.1*sin(t)");yield return 3;
        Click("ruleTab3");yield return 3;
        var curve=FindButton("drawCurve").R;
        var node=curve.Position+curve.Size*new Vector2(.25f,.25f);
        Pointer(node,true);Pointer(curve.GetCenter());Pointer(curve.GetCenter(),false);yield return 3;
        Click("lawApply");yield return 3;
        AssertUi(W.Law.Curve.Length==129&&Math.Abs(W.Law.Curve[64])<.0001&&W.Law.Formula.Contains("sin"),"drawn law and expression applied");
        CrossStep(230);yield return 3;
        Click("page2");yield return 3;Click("exportCsv");yield return 3;Click("writeCsv");yield return 3;
        while(_modal=="busy")yield return 3;
        AssertUi(Directory.GetFiles(Exports,"*.csv").Length>=2,"export data and apsidal event tables");
        Still("02-reopened");
    }
    private IEnumerable<int> LabTest()
    {
        Load(Presets.Make("ellipse"));CrossStep(2120);yield return 3;
        var original=_sim.Worlds.Select(w=>w.Copy()).ToArray();
        Press(Key.I);yield return 4;
        AssertUi(_modal=="observe"&&_observed==2&&_station==1,"observatory tracks selected pair");
        Still("01-state");Click("read1");yield return 4;Still("02-forces");
        Click("read2");yield return 4;Still("03-elements");
        Click("read3");yield return 4;Still("04-total");
        Click("geom");yield return 4;
        AssertUi(View.ShowGeometry&&_modal=="","show geometry");Still("05-geometry");
        Click("page2");yield return 4;
        for(int k=0;k<Graphs.Length;k++){foreach(var wait in SelectPlot(k))yield return wait;}
        Click("showPair");yield return 3;Click("reference");yield return 3;
        AssertUi(_q.Frame==4&&_q.Origin==W.First!.R,"custom reference center");
        Same(original,_sim.Worlds,"reference and graphs preserve inertial state");
        Load(Presets.Make("haven"));yield return 3;Click("body3");yield return 3;Click("readings");yield return 3;
        Click("参照天体Right");yield return 3;Click("read1");yield return 3;
        AssertUi(_station==2&&_observed==3,"non-primary comparison");Still("06-multi");
        Click("reference");yield return 4;
        AssertUi(_q.RefIndex==1&&_q.Origin==W.Bodies[1].R,"arbitrary reference");
    }
    private IEnumerable<int> SplitTest()
    {
        Load(Presets.Make("precession"));CrossStep(21821);yield return 4;
        var group=_sim.Worlds.Select(g=>g.Copy()).ToArray();
        Click("split");yield return 9;
        AssertUi(_panes.Count==4&&Split,"four independent cameras created");Still("01-four");
        Click("pane2");yield return 3;Click("split2");yield return 6;
        AssertUi(_sim.Active==2&&_panes.All(p=>p.Child.View.Ortho),"synchronized projection and world selection");
        Click("paneVisible1");yield return 4;
        AssertUi(!View.Visible[1]&&!_panes[1].Child.View.Visible[0],"split visual controls");
        Same(group,_sim.Worlds,"split did not modify physics");
        Click("paneVisible1");yield return 3;Still("02-flat");
        Click("step");yield return 3;Timeline.Advance(group);
        Same(group,_sim.Worlds,"a simultaneous step reaches all split panes");
        Click("toOverlay");yield return 6;
        AssertUi(_panes.Count==0&&!Split,"release secondary render targets");
        for(int i=0;i<4;i++){
            Click("split");yield return 4;Click("toOverlay");yield return 4;
        }
        Same(group,_sim.Worlds,"repeated layout changes are presentation-only");
        Load(Presets.Make("haven"));Press(Key.Z);yield return 6;Still("03-surface");
    }
    private IEnumerable<int> ScienceTest()
    {
        Load(Presets.Make("precession",true));yield return 4;
        Click("page2");yield return 3;
        Click("hundred");yield return 3;
        while(!_paused&&_frames<4000)yield return 5;
        AssertUi(_paused&&CommonIndex()==100&&_sim.Worlds.All(g=>g.Time==W.Time),"stop all worlds at first common N=100");
        var actual=_sim.Worlds.Select(g=>PeriAt(g,100)!.Angle*Precision.Degrees).ToArray();
        var reference=_sim.Worlds.Select(g=>Precision.Reference(g.Law.P)!.Value).ToArray();
        AssertUi(actual.Zip(reference,(x,y)=>Math.Abs(x-y)<Precision.Threshold).All(x=>x),"hundred periods compared against independent DOP853");
        _toast="";foreach(var wait in SelectPlot(6))yield return wait;Still("01-angles");
        Click("precisionAnalysis");yield return 3;Click("refine");yield return 3;
        while(_modal=="busy")yield return 4;
        AssertUi(_report!=null&&_report.Standard&&_report.Rows.All(x=>x.Pass),"independent in-app step study");
        Evidence("precision",new{actual,reference,study=_report,steps=W.Steps,h=W.Dt});
        yield return 3;Still("02-precision");Click("endPrecision");yield return 3;
        Click("page1");yield return 3;Still("03-hundred");
        Click("world1");yield return 3;Still("04-mainB");
        Click("perspective");yield return 4;Still("05-perspective");
    }
    private IEnumerable<int> VisualTest()
    {
        Load(Presets.Make("haven"));yield return 9;Still("01-full");
        Click("ortho");yield return 5;Still("02-top");
        Click("perspective");yield return 4;
        var before=Timeline.Snapshot(_sim.Worlds);
        Press(Key.Z);yield return 6;Still("03-ocean");
        Click("body3");yield return 3;Click("viewClose");yield return 5;Still("04-ring");
        Click("body1");yield return 3;Click("viewClose");yield return 5;Still("05-sun");
        Click("fit");yield return 4;
        Click("editSelected");yield return 3;Still("06-body");Click("cancelBody");yield return 3;
        Click("new");yield return 3;Still("07-library");Click("close");yield return 3;
        Click("inspector0");yield return 3;Click("fullLaw");yield return 3;Still("08-force");
        Click("ruleTab1");yield return 3;Still("09-contact");
        Click("ruleTab3");yield return 3;Still("10-hand");Click("close");yield return 3;
        Click("help");yield return 3;Still("11-help");Click("close");yield return 3;
        Click("dimension");yield return 3;Still("12-copy");Click("close");yield return 3;
        Click("inspector2");yield return 3;Click("viewMore");yield return 3;Click("grid");yield return 3;Click("math");yield return 3;Still("13-math");
        Same(before,Timeline.Snapshot(_sim.Worlds),"navigation preserves physical state");
        Load(Presets.Make("precession",true));CrossStep(16405);yield return 4;Still("14-planar");
        Click("page2");yield return 4;Still("15-lab");
        foreach(var wait in SelectPlot(4))yield return wait;Still("16-phase");
        foreach(var wait in SelectPlot(5))yield return wait;Still("17-phase3");
        Click("page3");yield return 4;Click("expose");yield return 4;Still("18-art");
        Load(Presets.Make("eight",true));CrossStep(12950);View.ColorBy=1;View.Glow=2;View.TrackWidth=2.25;yield return 4;Still("19-eight");
        Load(Presets.Make("belt",false,42,2048));CrossStep(52);yield return 4;Still("20-belt");
        Load(Presets.Make("blank"));yield return 4;Still("21-blank");
        Click("add");yield return 4;Still("22-add");
        Click("add0");yield return 4;
        var at=_q.Middle;Pointer(at,true);Pointer(at,false);yield return 3;
        Click("add");yield return 3;Click("add1");yield return 3;
        _q.Project(new V(1,0,.2),out var start,out _);
        _q.Project(new V(1,.35,.2),out var end,out _);
        Click("placementMore");yield return 3;Click("height");yield return 3;Fill(".2");yield return 3;
        Pointer(start);Pointer(start,true);Pointer(end);yield return 4;Still("23-create3");
        GD.Print("Placement before release: ",_drag," ",_creating?.R.Format("R")," / ",_creating?.U.Format("R")," preview ",_preview?.Count);
        Pointer(end,false);yield return 3;
        GD.Print("Placement after release: ",W.Bodies.Count," ",W.Bodies.Last().R.Format("R")," / ",W.Bodies.Last().U.Format("R")," t=",W.Time);
        AssertUi(W.Bodies.Count==2&&Math.Abs(W.Bodies[1].R.Z-.2)<1e-8&&W.Bodies[1].U.Y>0,"3D working plane placement");
    }
    private IEnumerable<int> OutputTest()
    {
        Load(Presets.Make("haven"));CrossStep(583);
        var before=_sim.Worlds.Select(w=>w.Copy()).ToArray();
        Click("page3");yield return 4;Click("studioPage2");yield return 3;Click("still");yield return 4;
        while(_modal=="busy")yield return 2;
        AssertUi(File.Exists(_exportName),"studio PNG created");
        using(var img=Image.LoadFromFile(_exportName)){
            AssertUi(img.GetWidth()==3840&&img.GetHeight()==2160&&img.GetPixel(1920,1080).R>.38,"4K PNG dimensions and visible sun");
        }
        File.Copy(_exportName,Path.Combine(_outputDir,"photo.png"),true);
        _photoSize=3;_seconds=2;View.AutoOrbit=true;_sim.Speed=.6;
        yield return 3;Click("film");yield return 4;
        while(_modal=="busy")yield return 2;
        View.AutoOrbit=false;
        AssertUi(File.Exists(_exportName)&&new FileInfo(_exportName).Length>500000,"portrait AVI file emitted");
        File.Copy(_exportName,Path.Combine(_outputDir,"film.avi"),true);
        Same(before,_sim.Worlds,"PNG and video leave source state unchanged");
    }
    private IEnumerable<int> PerformanceTest()
    {
        Load(Presets.Make("precession"),false);
        var win=GetWindow();
        var required=new Vector2I(2560,1440);
        GD.Print($"Initial client {win.Size} on display {win.CurrentScreen}, display pixels {DisplayServer.ScreenGetSize(win.CurrentScreen)} scale {DisplayServer.ScreenGetScale(win.CurrentScreen)} dpi {DisplayServer.ScreenGetDpi(win.CurrentScreen)}");
        win.Borderless=true;
        win.Size=required;
        yield return 6;
        if(win.Size!=required){
            win.ContentScaleMode=Window.ContentScaleModeEnum.Viewport;
            win.ContentScaleAspect=Window.ContentScaleAspectEnum.Keep;
            win.ContentScaleSize=required;
            yield return 10;
        }
        var pixels=GetViewport().GetTexture().GetSize();
        GD.Print($"Render texture {pixels}, client {win.Size}, canvas {Size}");
        _sim.Speed=1.5;View.Quality=1;_dirty=true;
        double duration=double.TryParse(Arg("duration","60"),out var t)?Math.Clamp(t,2,120):60;
        double startup=_now;
        while(_now-startup<3||_frames<40)yield return 1;
        AssertUi(Size.X==2560&&Size.Y==1440&&pixels.X==2560&&pixels.Y==1440,"true 2560 by 1440 viewport");
        var clock=new FrameIntervals();
        var frames=clock.Milliseconds;
        using var proc=Process.GetCurrentProcess();
        long step=W.Steps;double time=W.Time;
        var monitor=win.CurrentScreen;
        var desktop=DisplayServer.ScreenGetSize(monitor);
        var scaling=DisplayServer.ScreenGetScale(monitor);
        var client=win.Size;
        var session=_sim;
        bool unchanged=true;
        double elapsed=0;
        int prior=-1;
        while(elapsed<duration){
            elapsed=clock.Record();
            if(Size.X!=2560||Size.Y!=1440||!ReferenceEquals(session,_sim))unchanged=false;
            if(elapsed>=duration)break;
            int band=(int)(elapsed/4);
            if(prior!=band){
                if(win.Size!=client||win.CurrentScreen!=monitor||DisplayServer.ScreenGetSize(monitor)!=desktop||
                   DisplayServer.ScreenGetScale(monitor)!=scaling)unchanged=false;
                prior=band;ChooseWorld(band%4);CameraMode(band%5==1);
                View.Visible[2]=band%4!=2;
                if(band%4==0){View.Follow=2;View.Center=View.PlaneCenter=default;}else View.Follow=-1;
                View.ShowVectors=band%6==2;
            }
            View.Yaw=elapsed*.31;View.Elevation=.54+.31*Math.Sin(elapsed*.72);
            double f=elapsed%4/4;
            Span=band%4==0?.245+2.84*Math.Pow(Math.Cos(f*Math.PI),2):3+.38*Math.Sin(elapsed*.6);
            _dirty=true;
            yield return 1;
        }
        AssertUi(clock.Complete,"all frame intervals account for the elapsed clock ticks");
        var ordered=frames.OrderBy(z=>z).ToArray();
        double Quant(double p)=>ordered[(int)Math.Ceiling(ordered.Length*p)-1];
        proc.Refresh();
        Evidence("frame-times",frames);
        var finalPixels=GetViewport().GetTexture().GetSize();
        unchanged&=win.Size==client&&win.CurrentScreen==monitor&&DisplayServer.ScreenGetSize(monitor)==desktop&&
            DisplayServer.ScreenGetScale(monitor)==scaling&&finalPixels==pixels;
        var result=new{unchanged,initialDisplay=desktop.ToString(),initialClient=client.ToString(),initialTexture=pixels.ToString(),
            resolution=Size.ToString(),texture=finalPixels.ToString(),client=win.Size.ToString(),display=DisplayServer.ScreenGetSize(win.CurrentScreen).ToString(),
            scale=DisplayServer.ScreenGetScale(win.CurrentScreen),dpi=DisplayServer.ScreenGetDpi(win.CurrentScreen),duration=elapsed,
            pauses=clock.Pauses,elapsedTicks=clock.ElapsedTicks,frequency=Stopwatch.Frequency,frames=frames.Count,mean=frames.Average(),median=Quant(.5),p95=Quant(.95),p99=Quant(.99),
            max=ordered[^1],requested=_sim.Speed,actual=(W.Time-time)/elapsed,steps=W.Steps-step,h=W.Dt,worlds=_sim.Worlds.Length,bodies=W.Bodies.Count,
            peakMiB=proc.PeakWorkingSet64/1048576.0,workingSetMiB=proc.WorkingSet64/1048576.0,gpu=RenderingServer.GetVideoAdapterName(),
            quality=View.Quality,renderer=RenderingServer.GetCurrentRenderingMethod(),processTimer=_timing.Honored,
            meetsTarget=Quant(.95)<=16.7,withinOnePercent=Math.Abs((W.Time-time)/elapsed/_sim.Speed-1)<=.01};
        Evidence("performance",result);
        GD.Print(JsonSerializer.Serialize(result));
        AssertUi(ReferenceEquals(session,_sim)&&_sim.Worlds.Length==4&&_sim.Speed==1.5&&W.Steps>step&&
            _sim.Worlds.All(w=>w.Dt==1d/1024&&w.Steps==W.Steps&&w.Time==W.Time&&w.Bodies.Count==2),
            "four synchronized worlds, positive step count, fixed h and target rate");
        AssertUi(unchanged,"render target, window and display remained stable during the measurement");
    }
    private IEnumerable<int> CameraClip()
    {
        Load(Presets.Make("haven"));
        _mouse=new(-100,-100);_frames=Math.Max(120,_frames);
        yield return 6;
        const int fps=30;
        using var movie=new Film(Path.Combine(_outputDir,"camera-"+Stamp+".avi"),(int)Size.X,(int)Size.Y,fps);
        for(int i=0;i<fps*14;i++){
            double t=(double)i/fps;
            if(i==0)CameraMode(false);
            if(i==fps*3)CameraMode(true);
            if(i==fps*6){CameraMode(false);SelectBody(2,true);View.Follow=2;}
            if(i==fps*11){Fit();_panel=Inspector.Law;}
            if(t<3)View.Yaw=-.26+.16*t;
            if(t>=6&&t<11){
                var amt=Math.Clamp((t-6)/1.6,0,1)*Math.Clamp((11-t)/1.3,0,1);
                View.Span=4.35*Math.Pow(.114,amt*amt*(3-2*amt));
                View.Yaw=.24-(t-6)*.35;View.Elevation=.62-.067*(t-6);
            }
            while(W.Time+W.Dt<=(i+1)*.235/fps)_sim.Advance();
            _dirty=true;yield return 2;
            using var image=GetViewport().GetTexture().GetImage();image.Convert(Image.Format.Rgb8);
            movie.Frame(image.SaveJpgToBuffer(.935f));
        }
        AssertUi(movie.Count==fps*14,"14 second camera review");
    }
}
