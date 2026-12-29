using System.Diagnostics;
using System.Globalization;
using Aether.Physics;
using Godot;
using System.Text.Json;
using Environment=System.Environment;

namespace Aether;

public partial class Main : Control
{
    private Experiment _sim=null!;
    private World W=>_sim.Main;
    private ViewSettings View=>_sim.View;
    private readonly ProjectionRig _q=new();
    private Cosmos _cosmos=null!;
    private object _gate=new();
    private readonly AutoResetEvent _wake=new(false);
    private Thread? _worker;
    private volatile bool _exit;
    private bool _paused,_queuedStep;
    private long _epoch;
    private long _lastTick;
    private readonly FrameTiming _timing=new();
    private bool _dirty=true,_splitRendering;
    private double _pending;
    private string _toast="";
    private double _noticeUntil;
    private double _now;
    private string _fault="";
    private long _frames;
    private float _ui=1,_width,_height;
    private string _demo="",_outputDir="";
    private bool _hide;
    private string _root="";
    private double _rateClock,_lastSim,_actualRate;
    private string[] Args=OS.GetCmdlineUserArgs();
    private string Arg(string name,string fallback="")=>Args.FirstOrDefault(x=>x.StartsWith("--"+name+"="))?.Split('=',2)[1]??fallback;
    private static string Num(double value,int n=5)
    {
        if(!double.IsFinite(value))return "—";
        if(value==0)return "0";
        return Math.Abs(value) is >=10000 or <.0001?value.ToString("0.###E+0",CultureInfo.InvariantCulture):value.ToString("G"+n,CultureInfo.InvariantCulture);
    }
    public override void _Ready()
    {
        if(_slave){OffscreenReady();return;}
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        CultureInfo.DefaultThreadCurrentCulture=CultureInfo.InvariantCulture;
        if(Arg("verify")=="portability"){
            SetProcess(false);SetProcessInput(false);
            try{
                var ok=Portability.Verify(Arg("fixture"),Arg("out"));
                if(Arg("encounter") is {Length:>0} path)
                    ok&=Portability.VerifyEncounter(path,Arg("out"));
                if(Arg("laws") is {Length:>0} laws)
                    ok&=Portability.VerifyLaws(laws,Arg("out"));
                if(Arg("examples5") is {Length:>0} examples)
                    ok&=Portability.VerifyStageFive(examples,Arg("out"));
                if(Arg("examples6") is {Length:>0} playbackExamples)
                    ok&=Portability.VerifyStageSix(playbackExamples,Arg("out"));
                GD.Print(ok?"PASS portability":"CHECK FAILED portability");
                GetTree().Quit(ok?0:1);
            }catch(Exception ex){GD.PrintErr("CHECK FAILED portability: ",ex.Message);GetTree().Quit(1);}
            return;
        }
        GetWindow().MinSize=new Vector2I(1000,660);
        GetWindow().Title="Aether    ·    宇宙实验室";
        _demo=Arg("verify");
        if(_demo!=""){
            // Automated actions call _Input directly. Suppress OS input in
            // this process only, including keys routed to a focused LineEdit.
            var window=GetWindow();
            window.Title="Aether    ·    自动验证    ·    "+_demo;
            window.GuiDisableInput=true;
            // Reproducible render size in a verification window on small or
            // remote desktops. Actual native and render sizes are both logged.
            if(Arg("canvas").Split('x') is [var sx,var sy]&&int.TryParse(sx,out int width)&&int.TryParse(sy,out int height)&&
                width is >=1000 and <=4096&&height is >=660 and <=2400){
                window.ContentScaleSize=new(width,height);
                window.ContentScaleAspect=Window.ContentScaleAspectEnum.Keep;
                window.ContentScaleMode=Window.ContentScaleModeEnum.Viewport;
            }
            if(OperatingSystem.IsWindows()){
                window.Unfocusable=true;
                window.Position=new(-24000,-24000);
            }
        }
        _outputDir=Arg("out",ProjectSettings.GlobalizePath("user://evidence"));
        _root=Arg("data",ProjectSettings.GlobalizePath("user://"));
        Directory.CreateDirectory(_root);
        if(_demo!="")Directory.CreateDirectory(_outputDir);
        _cosmos=new Cosmos(this);
        _sim=Presets.Make(Arg("scene","haven"),Args.Contains("--planar"));
        _paused=Args.Contains("--pause");
        _hide=Args.Contains("--clean");
        if(double.TryParse(Arg("span"),out var span))View.Span=span;
        if(double.TryParse(Arg("rate"),out var speed))_sim.Speed=speed;
        InitTools();
        _welcome=_sim.Scenario=="haven"&&!File.Exists(WelcomeFile)&&!_hide;
        GD.Print("AETHER GPU ",RenderingServer.GetVideoAdapterName(),"  ",RenderingServer.GetCurrentRenderingMethod());
        _worker=new Thread(Work){Name="Aether physics",IsBackground=true,Priority=ThreadPriority.BelowNormal};
        _worker.Start();
        _now=Time.GetTicksMsec()/1000.0;
        _rateClock=_now;
        _lastSim=W.Time;
        if(_demo==""){
            GetWindow().FilesDropped+=paths=>{lock(_gate)if(!Seeking&&_drag==""&&_modal==""&&paths.Length>0&&paths[0].EndsWith(".aether",StringComparison.OrdinalIgnoreCase))ReadSaved(paths[0]);};
            GetWindow().FocusExited+=()=>_timing.SetActive(false);
            GetWindow().FocusEntered+=()=>_timing.SetActive(true);
            _timing.SetActive(GetWindow().HasFocus());
        }else if(_demo is "perf" or "profile" or "stress" or "artperf")_timing.SetActive(true);
        var file=Args.FirstOrDefault(x=>x.EndsWith(".aether",StringComparison.OrdinalIgnoreCase)&&File.Exists(x));
        if(file!=null)OpenProject(file);
        SetProcess(true);SetProcessInput(_demo=="");
    }
    private void OpenProject(string path)
    {
        lock(_gate){
            try{var e=ProjectFile.Read(path);Load(e);Notice("已打开  "+e.Title);}
            catch(Exception ex){Notice(ex.Message,6);}
        }
    }
    private void Load(Experiment exp,bool pause=true)
    {
        _epoch++;_queuedStep=false;
        _sim=exp;_pending=0;_paused=pause;_dirty=true;_fault="";_lastSim=W.Time;
        ResetTools();
    }
    private void Notice(string text,double seconds=3.3)
    {
        _toast=text;_noticeUntil=_now+seconds;_dirty=true;
    }
    private bool LargeGroup()
    {
        foreach(var w in _sim.Worlds)if(w.Bodies.Count>80||w.Bodies.Count>20&&w.Law.Formula.Length!=0)return true;
        return false;
    }
    private void Work()
    {
        while(!_exit){
            _wake.WaitOne();
            if(_exit)break;
            while(!_exit){
                World[]? group=null;
                double h=0;long epoch=0;
                lock(_gate){
                    if(!_queuedStep&&(_paused||_pending<W.Dt))break;
                    if(_sim.Reviewing&&_sim.Position is {Edit:>=0} or {Event:>=0}){
                        try{
                            if(_sim.ApplyRecordedEdit()){
                                _queuedStep=false;_dirty=true;
                                if(FinishStep(true))break;
                                continue;
                            }
                        }catch(Exception ex){_fault=ex.Message;Pause();break;}
                    }
                    if(LargeGroup()||_queuedStep){
                        group=_sim.Worlds;h=W.Dt;epoch=_epoch;
                    }else{
                        long begin=Stopwatch.GetTimestamp();
                        try{
                            for(int i=0;i<512&&_pending>=W.Dt;i++){
                                double step=W.Dt;bool replay=_sim.Reviewing;
                                _sim.Advance();_pending=Math.Max(0,_pending-step);
                                if(FinishStep(replay))break;
                                if((i&7)==7&&Stopwatch.GetElapsedTime(begin).TotalMilliseconds>1.6)break;
                            }
                        }catch(Exception ex){_fault=ex.Message;Pause();}
                        _dirty=true;
                    }
                }
                if(group!=null){
                    // The sole writer stages only private arrays. Edits replace worlds,
                    // leaving the last committed public state readable during a solve.
                    Exception? failed=null;
                    try{Timeline.PrepareGroup(group,h);}catch(Exception ex){failed=ex;}
                    lock(_gate){
                        if(_exit)return;
                        if(epoch!=_epoch||group!=_sim.Worlds||h!=W.Dt||(!_queuedStep&&(_paused||_pending<h)))continue;
                        try{
                            if(failed is SimulationFault fault)_sim.RecordFailure(fault);
                            if(failed!=null)throw failed;
                            bool replay=_sim.Reviewing;_sim.PublishStep();_queuedStep=false;
                            _pending=Math.Max(0,_pending-h);FinishStep(replay);
                        }catch(Exception ex){_fault=ex.Message;Pause();}
                        _dirty=true;
                    }
                }
                Thread.Yield();
            }
        }
    }
    private void Step(){
        Pause();
        if(RequireSetup())return;
        if(LargeGroup()){_queuedStep=true;_wake.Set();return;}
        try{bool replay=_sim.Reviewing;_sim.Advance();FinishStep(replay);_dirty=true;}catch(Exception ex){Notice(ex.Message,6);}
    }
    public override void _ExitTree()
    {
        _ribbons?.Dispose();_cosmos?.Dispose();
        if(_slave){_wake.Dispose();return;}
        _exit=true;CancelSeek();_intervalCancel?.Cancel();_studyStop?.Cancel();_wake.Set();_worker?.Join(1200);
        StopDiagram();
        _timing.Restore();
        EndTools();
    }
    public override void _Process(double delta)
    {
        if(_slave)return;
        if(!IsNodeReady()||Size.X<5)return;
        // Simulation speed is specified in T per real second, independent of
        // the renderer's delta smoothing. Keep the bounded backlog after a stall.
        long tick=Stopwatch.GetTimestamp();
        double seconds=_lastTick==0?0:Stopwatch.GetElapsedTime(_lastTick,tick).TotalSeconds;
        _lastTick=tick;
        _now=Time.GetTicksMsec()/1000.0;
        _frames++;
        lock(_gate){
            if(_fault!=""){Notice(_fault,7);_fault="";}
            if(_toast!=""&&_now>_noticeUntil){_toast="";_dirty=true;}
            _ui=Math.Clamp(Math.Min(Size.X/1270f,Size.Y/838f),.78f,2.25f);
            _width=Size.X/_ui;_height=Size.Y/_ui;
            if(_now-_rateClock>.5){
                _actualRate=Math.Max(0,(W.Time-_lastSim)/(_now-_rateClock));
                _rateClock=_now;_lastSim=W.Time;
            }
            if(!_paused){
                _pending=Math.Min(Math.Max(W.Dt*2,_sim.Speed*.32),_pending+Math.Min(seconds,.12)*_sim.Speed);
                if(_pending>=W.Dt)_wake.Set();
            }
            if(View.AutoOrbit&&!View.Ortho&&_modal==""){View.Yaw+=delta*View.Art.OrbitRate;_dirty=true;}
            FinishFile();
            UpdateTools(delta);
            SyncCamera();
            // Split panes cover the entire main viewport. Avoid shading a
            // fifth (full-screen) sky and orbit behind the opaque panel.
            if(Split!=_splitRendering){
                _splitRendering=Split;GetViewport().Disable3D=Split;_dirty=true;
            }
            UpdatePanes();
            if(_dirty||_frames<3){
                // A large upload belongs to just one committed generation.
                // Defer it to Draw to avoid staging both sides of a publish.
                if(!Split&&!UseRibbons)UpdateCosmos();
                _dirty=!Split&&UseRibbons;
            }
        }
        QueueRedraw();
        if(_demo=="still"){
            if(_frames>=25){
                Capture("view.png");
                GetTree().Quit();
            }
        }else if(_demo!="")RunVerification();
    }
    private void SyncCamera()
    {
        // Leave the toolbar and timeline outside a centred artwork. Export
        // and immersion always use the exact span stored in the project.
        double margin=!_hide&&_page==Page.Studio?Math.Max(1.0,_height/Math.Max(1,_height-156)):1;
        _q.Sync(_sim,new(_width,_height),margin:margin);
    }
    private void Capture(string filename)
    {
        using var img=GetViewport().GetTexture().GetImage();
        var result=img.SavePng(Path.Combine(_outputDir,filename));
        GD.Print("Screenshot ",filename," ",img.GetSize()," ",result);
    }
    public override void _Draw()
    {
        if(_sim==null||_width<=0||!(_q.Pixels>0))return;
        DrawSetTransform(Vector2.Zero,0,new Vector2(_ui,_ui));
        lock(_gate){
            if(_dirty&&!_slave){
                // The physics worker or an input callback may publish a newer generation
                // after _Process. Rebind both the 3D nodes and screen overlays together.
                SyncCamera();
                if(!Split)UpdateCosmos();
                _dirty=false;
            }
            DrawTools();
        }
    }
    public override void _Input(InputEvent ev)
    {
        if(_sim==null||_slave)return;
        lock(_gate){
            if(_modal=="busy"){
                if(_intervalCancel!=null&&ev is InputEventKey {Pressed:true,Keycode:Key.Escape})_intervalCancel.Cancel();
                if(_studyStop!=null&&ev is InputEventKey {Pressed:true,Keycode:Key.Escape})_studyStop.Cancel();
                if(ev is InputEventKey {Pressed:true,Keycode:Key.Escape}){
                    if(_cameraView!=null)_cancelExport=true;
                    _plateStop?.Cancel();
                    _solutionStop?.Cancel();
                }
                return;
            }
            try{HandleTools(ev);}
            catch(Exception ex)when(ex is ArgumentException or SimulationFault){Pause();Notice(ex.Message,7);}
            catch(Exception ex){_paused=true;Notice(ex.Message,7);GD.PushWarning(ex.Message);}
            _dirty=true;
        }
    }
    partial void InitTools();
    partial void EndTools();
    partial void ResetTools();
    partial void UpdateTools(double delta);
    partial void DrawTools();
    partial void HandleTools(InputEvent input);
    partial void RunVerification();
}
