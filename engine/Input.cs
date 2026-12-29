using Godot;
using Aether.Physics;
using System.Globalization;
namespace Aether;
public partial class Main
{
    private string _drag="";
    private Zone _slider;
    private Vector2 _oldSize;
    private readonly HashSet<Key> _keys=[];
    private bool _resume;
    private double _wantZoom;
    private Vector2 _zoomAt;
    private double Span {get=>View.Ortho?View.PlaneSpan:View.Span;set{if(View.Ortho)View.PlaneSpan=value;else View.Span=value;}}
    private V Pan {get=>View.Ortho?View.PlaneCenter:View.Center;set{if(View.Ortho)View.PlaneCenter=value;else View.Center=value;}}
    private bool _changed,_startupDemo;
    private long _savedHead;
    private string _savedSettings="";
    // Compare only on close or replacement. A round trip along an unchanged
    // line is clean again when the user returns to the saved cursor and view.
    private string SettingsStamp()=>System.Text.Json.JsonSerializer.Serialize(new{
        View,Units,_sim.Active,_sim.Speed,_sim.Position,LessonHidden=_sim.Lab?.Hidden
    });
    private void RememberSaved()
    {
        _startupDemo=false;_changed=false;
        _savedHead=History.Steps;_savedSettings=SettingsStamp();
    }
    private bool NeedsSave(bool replacing=false)=>_changed||_savedSettings!=SettingsStamp()||
        (History.Steps!=_savedHead&&(!replacing||!_startupDemo));
    partial void InitTools()
    {
        Fonts();InitEditor();ResetTools();_startupDemo=_sim.Scenario=="haven";
        // Hidden verification windows receive focus notifications unrelated to
        // their scripted pointer. Real window focus loss still cancels a drag.
        GetWindow().FocusExited+=()=>{_keys.Clear();lock(_gate)if(_demo==""&&_drag!="")CancelDrag();};
        GetTree().AutoAcceptQuit=false;
        GetWindow().CloseRequested+=()=>{
            lock(_gate){
                if(_modal=="busy")return;
                CancelSeek();
                if(_demo!=""||!NeedsSave()){GetTree().Quit();return;}
                if(_modal!="quit")Modal("quit");
            }
        };
    }
    partial void EndTools(){ReleaseGlobes();ReleaseStudio();}
    partial void ResetTools()
    {
        _bodyScroll=0;_foldLeft=_foldRight=false;_modal="";_entry.Hide();_entry.PlaceholderText="";_results.Clear();_pickBody=null;_creating=null;_pDrag=null;
        _page=Multi?Page.Compare:View.Art.Enabled&&_sim.Challenge==null?Page.Studio:Page.Universe;_panel=Multi?Inspector.Law:Inspector.Body;_drag="";_wantZoom=0;_keys.Clear();
        _artBefore=View.Copy();_studioPage=0;_exposure=0;_resume=false;
        _lesson=Lesson.None;_welcome=false;_lawMore=false;_placementMore=false;_viewMore=false;_practiceEnd=0;
        _actualRate=0;_rateClock=_now;_filePage=_branchPage=0;
        ResetPlayback();ResetInterval();_preview=null;_report=null;_periNumber=-1;_stopAt=0;_endedAtTarget=false;
        RestoreClass();RememberSaved();
    }
    partial void UpdateTools(double delta)
    {
        _idle+=delta;PumpSeek();
        if(_oldSize!=Size){_dirty=true;_oldSize=Size;}
        if(_modal is "edit" or "find")PlaceEntry();
        if(_modal==""&&_page!=Page.Analysis){
            if(Math.Abs(_wantZoom)>1e-6){
                var d=_wantZoom*(1-Math.Exp(-delta*23));_wantZoom-=d;
                var old=Span;Span=Math.Clamp(Span*Math.Exp(d),1e-10,1e16);
                if(View.Follow<0&&_page!=Page.Studio&&!Split){
                    var offset=_zoomAt-new Vector2(CX,CY);
                    Pan+=(_q.Right*offset.X-_q.Up*offset.Y)*((old-Span)/_height);
                }
                _dirty=true;
            }
            if(_keys.Count!=0){
                double k=delta*Span*(_keys.Contains(Key.Shift)?1.85:.46);
                V shift=default;
                if(_keys.Contains(Key.W))shift+=View.Ortho?_q.Up:-_q.Back;
                if(_keys.Contains(Key.S))shift-=View.Ortho?_q.Up:-_q.Back;
                if(_keys.Contains(Key.A))shift-=_q.Right;
                if(_keys.Contains(Key.D))shift+=_q.Right;
                if(_keys.Contains(Key.E))shift+=_q.Up;
                if(_keys.Contains(Key.Q))shift-=_q.Up;
                if(shift!=V.Zero){Pan+=shift.Unit()*k;_dirty=true;}
            }
        }
        UpdateStudio(delta);
        UpdateDiagnostics();
    }
    private void Pause(){_epoch++;_queuedStep=false;_paused=true;_pending=0;_actualRate=0;}
    private void TogglePlay()
    {
        if(_creating!=null){Notice("先完成或取消放置。");return;}
        if(_paused){
            if(W.Bodies.Count==0&&!_sim.Reviewing){Modal("add");return;}
            _zoomRange=null;
            if(RequireSetup())return;
            if(_lesson==Lesson.Impact&&W.Time<1.25)_practiceEnd=1.25;
            if(_lesson==Lesson.Orbit&&W.Bodies.Count==2&&W.Time==W.Orbit.StartTime){
                var orbit=Elements.Kepler(W.Bodies[0],W.Bodies[1],W.Law);
                // The first completed revolution ends the lesson run. Limit
                // the wait for manually edited or unbound trajectories.
                _practiceEnd=W.Time+Math.Min(18,(orbit?.Period??6.4)*1.05+W.Dt);
            }
            _paused=false;_pending=0;_rateClock=_now;_lastSim=W.Time;
        }else Pause();
    }
    private void FullScreen()
    {
        var win=GetWindow();
        win.Mode=win.Mode==Window.ModeEnum.Fullscreen?Window.ModeEnum.Windowed:Window.ModeEnum.Fullscreen;
    }
    private void Immersive()
    {
        if(!_hide){_page=_page==Page.Analysis?Page.Universe:_page;CancelPlacement();}
        _hide=!_hide;_hits.Clear();
    }
    private void Speed(int dir)
    {
        _sim.Speed=dir>0?Speeds.FirstOrDefault(x=>x>_sim.Speed,Math.Max(512,_sim.Speed)):Speeds.LastOrDefault(x=>x<_sim.Speed,.001);
        _pending=0;
    }
    private void Fit(){_q.Fit(_sim);_wantZoom=0;View.AutoOrbit=false;}
    private void CameraMode(bool ortho)
    {
        _wantZoom=0;
        if(View.Ortho==ortho)return;
        View.Ortho=ortho;
        if(ortho&&View.AutoOrbit)View.AutoOrbit=false;
        if(_creating!=null)_preview=null;
    }
    private void SelectBody(int id,bool panel)
    {
        View.Selected=id;
        int ix=W.Bodies.FindIndex(a=>a.Id==id);
        if(ix>=_bodyScroll+Rows||ix<_bodyScroll)_bodyScroll=Math.Max(0,ix-Rows/2);
        if(panel){_welcome=false;_panel=Inspector.Body;_foldRight=false;}
    }
    private void ToggleFollow()
    {
        if(_sim.Selected is not { } b){View.Follow=-1;return;}
        if(View.Follow==b.Id){
            View.Follow=-1;
            Pan=_q.Focus;
        }else{
            View.Follow=b.Id;View.Center=View.PlaneCenter=default;_wantZoom=0;
        }
    }
    private void Near(Body b)
    {
        SelectBody(b.Id,true);View.Follow=b.Id;View.Center=View.PlaneCenter=default;
        var radius=b.Radius*(View.TrueSize?1:b.Size*View.BodyScale);
        if(!View.Ortho&&b.Look is Kind.Ocean or Kind.Ice&&W.Bodies.Find(a=>a.Look==Kind.Star) is { } source){
            var d=_q.Turn(source.R-b.R);
            View.Yaw=Math.Atan2(d.X,-d.Y)+1.02;
            View.Elevation=.36;
        }
        Span=Math.Clamp(radius*(b.Rings?6.2:3.5),1e-10,1e16);_wantZoom=0;
    }
    private void ChooseWorld(int i)
    {
        _sim.Active=Math.Clamp(i,0,_sim.Worlds.Length-1);
        if(_sim.Selected==null)View.Selected=W.Bodies.ElementAtOrDefault(1)?.Id??W.First?.Id??-1;
        if(!W.Bodies.Any(b=>b.Id==View.Follow))View.Follow=-1;
        _bodyScroll=0;
    }
    private void Change(Action<World> fn,string label,bool all=false)
    {
        _sim.Edit(fn,label,all);
        if(_lesson==Lesson.Impact||_lesson==Lesson.Orbit&&(W.Bodies.Count>2||W.First is {Kind:not Kind.Star}))LeaveLesson();
        AfterChange(label);
    }
    private void AfterChange(string label)
    {
        _dirty=_changed=true;_pending=0;_report=null;_periNumber=-1;CancelTarget();ResetInterval();
        Notice((Multi?W.Name+" 组  ·  ":"")+label+"    t = "+Clock(W.Time),2.3);
    }
    private void OnBranch(bool continuePractice=false)
    {
        ResetPlayback();
        if(!continuePractice&&_lesson!=Lesson.None)LeaveLesson();
        Dismiss(false);Pause();CancelTarget();_changed=true;_dirty=true;_bodyScroll=0;ResetInterval();_report=null;_periNumber=-1;
        _page=Multi?Page.Compare:Page.Universe;_practiceEnd=0;
        ChooseWorld(_sim.Active);_wantZoom=0;_lastSim=W.Time;
    }
    private void CancelDrag()
    {
        if(_drag=="seek")CancelSeek(true);
        _curveLast=-1;_drag="";_pDrag=null;_preview=null;
    }
    private void DragSlide()
    {
        float pad=_slider.Name=="seek"?7:0;
        float value=Math.Clamp((_mouse.X-_slider.R.Position.X-pad)/Math.Max(1,_slider.R.Size.X-2*pad),0,1);
        _slider.Slide?.Invoke(value);
    }
    private Zone? UnderMouse()
    {
        for(int i=_hits.Count-1;i>=0;i--)if(_hits[i].R.HasPoint(_mouse))return _hits[i];
        return null;
    }
    private void Wheel(int dir)
    {
        if(_modal==""&&UnderMouse() is {Name:"seek"} slider){ZoomHistory(dir,slider.R);return;}
        if(_modal=="find"){MoveResult(-dir*3);return;}
        if(_modal=="open"){_filePage=Math.Clamp(_filePage-dir,0,Math.Max(0,(_fileList.Length-1)/ShelfRows));return;}
        if(_modal=="timeline"){ScrollHistory(dir);return;}
        if(_modal!=""||_page==Page.Analysis)return;
        if(!_foldLeft&&!_hide&&!Split&&_page!=Page.Studio&&R(22,82,LeftWidth,Math.Min(Rows,W.Bodies.Count)*50+106).HasPoint(_mouse)){
            _bodyScroll=Math.Clamp(_bodyScroll-dir,0,Math.Max(0,W.Bodies.Count-Rows));return;
        }
        if(UnderMouse()!=null&&_creating==null&&!Split)return;
        if(_creating!=null&&_drag=="place"&&!W.Planar){
            _creating.U=_creating.U with{Z=_creating.U.Z+dir*.025};Predict();return;
        }
        _zoomAt=_mouse;_wantZoom=Math.Clamp(_wantZoom-dir*.175,-3.3,3.3);
    }
    private void Pick(bool twice)
    {
        Body? closest=null;double best=double.MaxValue;
        foreach(var p in _cosmos.Projected){
            float dist=(p.Point-_mouse).Length();
            float r=View.MathMode?12:Math.Max(11,p.Radius+4);
            if(dist<=r&&p.Depth<best){best=p.Depth;closest=p.Body;}
        }
        if(closest!=null){if(twice)Near(closest);else SelectBody(closest.Id,true);}
        else _drag=View.Ortho?"pan":"rotate";
    }
    partial void HandleTools(InputEvent input)
    {
        if(input is InputEventKey key){
            if(Seeking||_drag=="seek"){
                if(key.Pressed&&key.Keycode==Key.Escape)CancelSeek(true);
                else if(key.Pressed&&key.Keycode==Key.End)GoLatest();
                return;
            }
            Keys(key);return;
        }
        if(input is not InputEventMouse m)return;
        var old=_mouse;_mouse=m.Position/_ui;
        if((_mouse-_lastPointer).LengthSquared()>2){_lastPointer=_mouse;_idle=0;}
        if(_modal is "edit" or "find"&&_entry.GetGlobalRect().HasPoint(m.Position))return;
        if(m is InputEventMouseMotion){
            var d=_mouse-old;
            switch(_drag){
                case "rotate":
                    View.AutoOrbit=false; View.Yaw-=d.X*.006;
                    View.Elevation=Math.Clamp(View.Elevation+d.Y*.006,-1.56,1.56);
                    break;
                case "pan":Pan+=(-_q.Right*d.X+_q.Up*d.Y)/_q.Pixels;break;
                case "place":MovePlacement();break;
                case "chart":_chartAngle+=d.X*.007;_chartTilt=Math.Clamp(_chartTilt+d.Y*.008,-1.5,1.5);break;
                case "":if(_creating!=null&&_modal=="")MovePlacement();break;
                default:DragSlide();break;
            }
            return;
        }
        if(m is not InputEventMouseButton mb)return;
        if(_drag=="seek"&&mb.Pressed)return;
        if(Seeking&&mb.Pressed&&(mb.ButtonIndex!=MouseButton.Left||UnderMouse()?.Name!="seek"))return;
        if(mb.Pressed&&mb.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown){
            Wheel(mb.ButtonIndex==MouseButton.WheelUp?1:-1);return;
        }
        if(!mb.Pressed){
            if(mb.ButtonIndex!=MouseButton.Left&&_drag is not ("pan" or "rotate"))return;
            var which=_drag;_drag="";
            if(which=="drawCurve")_curveLast=-1;
            if(which=="place")RunCommand(CommitPlacement);
            if(which=="seek")DragSlide();
            if(which=="pSlide"&&_pDrag is { } p){
                _pDrag=null;if(Math.Abs(p-W.Law.P)>1e-12)RunCommand(()=>SetPower(p));
            }
            return;
        }
        if(mb.ButtonIndex==MouseButton.Left){
            if(UnderMouse() is { } target){
                if(target.Slide!=null){
                    _drag=target.Name;_slider=target;
                    if(_drag=="drawCurve")_curveLast=-1;
                    if(_drag=="seek"){
                        if(mb.DoubleClick&&_zoomRange!=null){_drag="";_zoomRange=null;return;}
                        BeginSeek();
                    }
                    DragSlide();
                }else if(target.Click!=null)RunCommand(target.Click);
                return;
            }
            if(_modal!=""||_page==Page.Analysis)return;
            if(_creating!=null){BeginPlacement();return;}
            if(mb.ShiftPressed)_drag="pan";
            else Pick(mb.DoubleClick);
        }
        if(_modal!=""||_page==Page.Analysis)return;
        if(mb.ButtonIndex is MouseButton.Right or MouseButton.Middle){
            if(_creating!=null&&mb.ButtonIndex==MouseButton.Right){CancelPlacement();return;}
            _drag=mb.ButtonIndex==MouseButton.Middle||View.Ortho||mb.ShiftPressed?"pan":"rotate";
        }
    }
    private void Keys(InputEventKey ev)
    {
        var k=ev.Keycode;
        if(!ev.Pressed){_keys.Remove(k);return;}
        if(_modal=="find"){
            if(k is Key.Up or Key.Down or Key.Pageup or Key.Pagedown or Key.Enter or Key.KpEnter or Key.Escape){
                if(_demo=="")GetViewport().SetInputAsHandled();
                if(k==Key.Escape)CloseFinder();
                else if(k is Key.Enter or Key.KpEnter)PickResult(_selectedResult);
                else MoveResult(k switch{Key.Up=>-1,Key.Down=>1,Key.Pageup=>-VisibleResults,_=>VisibleResults});
            }
            return;
        }
        if(ev.Echo)return;
        if(k==Key.F1&&_modal=="compute"){_reviewPage=2;return;}
        if(k==Key.F1&&_modal is "class" or "results"){ExplainReadings();return;}
        if(k==Key.F1&&_modal=="readingHelp"){Dismiss();return;}
        if(_modal=="rules"){
            if(k==Key.F1){RuleHelp();return;}
            if(_ruleTab==3&&(ev.CtrlPressed||ev.MetaPressed)&&k is Key.Z or Key.Y){
                UndoCurve(k==Key.Y||ev.ShiftPressed);return;
            }
        }
        if(_modal=="edit"&&k==Key.F1&&_editTerm!=null){ToggleExample();return;}
        if(k==Key.Escape){
            if(_cameraView!=null){_cancelExport=true;return;}
            if(_modal!="")Dismiss();
            else if(_creating!=null)CancelPlacement();
            else if(_hide)Immersive();
            else if(Split)View.Split=false;
            else if(_page!=Page.Universe)_page=Page.Universe;
            else if(GetWindow().Mode==Window.ModeEnum.Fullscreen)FullScreen();
            else if(View.Follow!=-1){View.Follow=-1;Fit();}
            return;
        }
        if(_modal!="")return;
        if(ev.CtrlPressed||ev.MetaPressed){
            if(k==Key.K){if(_demo=="")GetViewport().SetInputAsHandled();QuickFind();return;}
            if(k==Key.S)SaveDialog();
            if(k==Key.O)Modal("open");
            if(k==Key.Z&&!ev.ShiftPressed)RestoreEdit();
            if(k==Key.Y||k==Key.Z&&ev.ShiftPressed)GoLatest();
            if(k==Key.N)Modal("library");
            return;
        }
        if(k==Key.F11){FullScreen();return;}
        if(k==Key.H){Immersive();return;}
        if(_creating!=null){if(k==Key.Enter)RunCommand(CommitPlacement);return;}
        switch(k){
            case Key.Space: TogglePlay();break;
            case Key.Right:case Key.Period:Step();break;
            case Key.Left:case Key.Comma:BackStep();break;
            case Key.Key2:CameraMode(true);break;
            case Key.Key3:CameraMode(false);break;
            case Key.Tab:CameraMode(!View.Ortho);break;
            case Key.Home:Fit();break;
            case Key.F:ToggleFollow();break;
            case Key.Z:if(_sim.Selected is { } selected)Near(selected);break;
            case Key.Bracketleft:Speed(-1);break;
            case Key.Bracketright:Speed(1);break;
            case Key.R:JumpStart();break;
            case Key.End:GoLatest();break;
            case Key.T:View.ShowTracks=!View.ShowTracks;break;
            case Key.G:View.ShowGrid=!View.ShowGrid;break;
            case Key.V:View.ShowVectors=!View.ShowVectors;break;
            case Key.M:View.MathMode=!View.MathMode;break;
            case Key.I:if(_page==Page.Analysis||Split)Navigate(Page.Universe);Readings();break;
            case Key.J:View.ShowGeometry=!View.ShowGeometry;break;
            case Key.K:Processing();break;
            case Key.N:Modal("library");break;
            case Key.B:Modal("add");break;
            case Key.C:Modal("compare");break;
            case Key.F1:Modal("help");break;
            case Key.F2:OpenClass();break;
            case Key.F3:OpenPlates();break;
            case Key.F4:Modal("challenge");break;
            case Key.L:Modal("timeline");break;
            case Key.F12:Photo();break;
            default:_keys.Add(k);break;
        }
    }
}
