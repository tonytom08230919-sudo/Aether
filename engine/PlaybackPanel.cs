using Aether.Physics;
using Godot;

namespace Aether;

public partial class Main
{
    private Timeline History=>_sim.Recording;
    private World HistoryWorld=>History.Worlds[_sim.Active];

    // A drag always uses the ruler captured at mouse-down, even if playback
    // changes dt, group membership, or the set of visible events in between.
    private (double First,double Last)? _zoomRange;
    private (double First,double Last) _dragRange;
    private (double First,double Last) Ruler=>_drag=="seek"?_dragRange:
        _zoomRange??(History.Frames[0].Time,History.Time);

    private readonly record struct SeekTo(double Time,long Step=-1,SimEvent? Item=null,int Group=0,bool Before=false)
    {
        public HistoryView Read(Timeline source,CancellationToken stop)=>Item!=null
            ?source.AtEvent(Group,Item,Before,stop)
            :Step>=0?source.AtStep(Step,stop):source.AtTime(Time,stop);
    }
    private SeekTo? _pendingSeek,_workingSeek;
    private double _movedAt;
    private long _previewAt=-1;
    private (HistoryView View,int Selected,int Follow)? _gesture;
    private static bool IsLightSeek(Checkpoint frame,double gap)
    {
        // Keep inexpensive two-body seeks in this frame. Never integrate
        // large groups, custom formulas or long spans on the render thread.
        double steps=Math.Max(0,gap/frame.Worlds[0].Dt);
        if(steps>256)return false;
        long cost=0;
        foreach(var world in frame.Worlds){
            int n=world.Bodies.Count;
            if(n>12||world.Tree||world.Law.Formula.Length!=0)return false;
            cost+=Math.Max(1,n*n);
        }
        return cost*steps<=15000;
    }
    private Task<HistoryView>? _seekTask;
    private CancellationTokenSource? _seekStop;
    private bool Seeking=>_pendingSeek!=null||_seekTask!=null;
    private double? PendingClock=>(_pendingSeek??_workingSeek)?.Time;

    private void ResetPlayback()
    {
        CancelSeek();_zoomRange=null;_revise=null;_priorModal="";_alarm=null;
    }
    private void CancelSeek(bool restore=false)
    {
        _pendingSeek=null;_seekStop?.Cancel();
        if(_drag=="seek")_drag="";
        if(restore&&_gesture is {} start){
            _sim.Display(start.View);OnSeek();
        }
        _gesture=null;
    }
    private void ZoomHistory(int dir,Rect2 slider)
    {
        if(Seeking||_drag!="")return;
        double min=History.Frames[0].Time,max=History.Time;
        if(max<=min)return;
        var (first,last)=Ruler;
        double t=Math.Clamp((_mouse.X-slider.Position.X)/slider.Size.X,0,1);
        double span=Math.Clamp((last-first)*(dir>0?.5:2),Math.Min(max-min,Math.Max(W.Dt*8,1e-13*Math.Abs(max))),max-min);
        if(span>=max-min){_zoomRange=null;return;}
        double a=Math.Clamp(first+t*(last-first-span),min,Math.Max(min,max-span));
        _zoomRange=(a,Math.Min(max,a+span));
    }
    private void BeginSeek()
    {
        _previewAt=-1;_gesture=(_sim.CurrentView(),View.Selected,View.Follow);
        _dragRange=_zoomRange??(History.Frames[0].Time,History.Time);
        Pause();CancelTarget();_toast="";_keys.Clear();_wantZoom=0;
    }
    private void SeekFraction(float ratio)
    {
        var (first,last)=_dragRange;
        double time=ratio>=1?last:first+ratio*(last-first);
        RequestSeek(new(time));
    }
    private void RequestSeek(SeekTo request)
    {
        if(_creating!=null){CancelDrag();Notice("请先完成或取消放置。");return;}
        Pause();_resume=false;CancelTarget();_toast="";
        if(_modal!=""){
            _returnTo="";_modal="";Dismiss(false);
        }
        if(_pendingSeek==request||_pendingSeek==null&&_workingSeek==request&&!_seekStop!.IsCancellationRequested)return;
        _pendingSeek=request;
        _movedAt=_now;
        if(_seekTask!=null)_seekStop!.Cancel();
    }
    private void PumpSeek()
    {
        if(!Seeking)return;
        // At most one worker can read the paused history. Discard superseded
        // results, coalesce mouse moves, and publish only on the UI thread.
        try{
            if(_seekTask is {} task){
                if(!task.IsCompleted)return;
                bool cancelled=_seekStop!.IsCancellationRequested;
                _seekStop.Dispose();_seekStop=null;_seekTask=null;_workingSeek=null;
                if(!cancelled)InstallView(task.GetAwaiter().GetResult());
                else _=task.Exception;
            }
            if(_pendingSeek is not {} request)return;
            _pendingSeek=null;
            var source=History;
            if(request.Item==null&&(request.Step==source.Steps||request.Step<0&&request.Time>=source.Time)){
                _sim.GoLive();OnSeek();return;
            }
            if(_drag=="seek"&&W.Time<=request.Time&&W.Time+W.Dt>request.Time
                &&_sim.Position is {Edit:-1,Event:-1}&&W.Steps>=source.Frames[0].Worlds[0].Steps)return;
            if(request.Step<0&&request.Item==null){
                var anchor=source.Frames.LastOrDefault(frame=>frame.Time<=request.Time)??source.Frames[0];
                if(IsLightSeek(anchor,request.Time-anchor.Time)){
                    InstallView(source.AtTime(request.Time));return;
                }
                // During a fast gesture, large recordings show the preceding
                // stored frame. A stationary thumb or release requests exact
                // integration. No background job can overwrite a newer drag.
                if(_drag=="seek"&&_now-_movedAt<.060){
                    long step=anchor.Worlds[0].Steps;
                    if(step!=_previewAt&&anchor.Worlds.Sum(w=>w.Bodies.Count)<=6000){
                        InstallView(source.AtStep(step));_previewAt=step;
                    }
                    _pendingSeek=request;return;
                }
            }
            _previewAt=-1;_workingSeek=request;
            _seekStop=new();var token=_seekStop.Token;
            _seekTask=Task.Run(()=>request.Read(source,token),token);
        }catch(OperationCanceledException){}
        catch(Exception ex){CancelSeek(true);Notice(ex.Message,6);}
        finally{if(!Seeking&&_drag!="seek")_gesture=null;}
    }
    private void InstallView(HistoryView view)
    {
        _sim.Display(view);OnSeek();
    }
    private void OnSeek()
    {
        Pause();_resume=false;_dirty=true;_practiceEnd=0;
        if(_gesture is {} start){
            if(W.Bodies.Any(b=>b.Id==start.Selected))View.Selected=start.Selected;
            if(start.Follow<0||W.Bodies.Any(b=>b.Id==start.Follow))View.Follow=start.Follow;
        }
        _bodyScroll=Math.Clamp(_bodyScroll,0,Math.Max(0,W.Bodies.Count-Rows));
        _report=null;_periNumber=-1;ResetInterval();CancelTarget();_lastSim=W.Time;_rateClock=_now;
        _leadFor=null;
        if(_drag!="seek"&&_zoomRange is {} z&&(W.Time<z.First-W.Dt||W.Time>z.Last))_zoomRange=null;
    }
    private void GoLatest()
    {
        _zoomRange=null;
        if(_drag=="seek")CancelSeek();
        if(Seeking){RequestSeek(new(History.Time));return;}
        if(_sim.Reviewing){_sim.GoLive();OnSeek();}
        if(_modal!="")Dismiss(false);
    }
    private void SeekTime(double time)=>RequestSeek(new(time));
    private void SeekStep(long step)=>RequestSeek(new(W.Time,step));
    private void SeekEvent(SimEvent e,bool before)=>RequestSeek(new(e.Time,Item:e,Group:_sim.Active,Before:before));
    private void RestoreEdit(int index=-1)
    {
        _sim.UndoEdit(index);OnSeek();Dismiss(false);
        Notice("已定位到修改前。按 End 回到最新记录。");
    }
    private void BackStep()
    {
        Pause();
        if(W.Steps<=History.Frames[0].Worlds[0].Steps){Notice("已到最早保留步。");return;}
        SeekStep(W.Steps-1);
    }
    private void JumpStart(){_zoomRange=null;SeekTime(History.Frames[0].Time);}
    private void BranchHere()
    {
        _sim.BranchHere("分支 · "+Clock(W.Time,8));OnBranch();
        Notice($"已在第 {W.Steps} 步创建分支 #{_sim.Now.Line}，原时间线已保留。");
    }
    private bool FinishStep(bool replay)
    {
        if(ReachedTarget())return true;
        if(!replay||_sim.Reviewing)return false;
        Pause();CancelTarget();_zoomRange=null;
        Notice("已回到最新记录。再次播放将继续模拟。");
        return true;
    }

    // Validation runs first. Only a valid mutation at a retained past state
    // raises this request. Replaying the original command keeps form values,
    // focus, validation and the normal completion path in one place.
    private Action? _revise;
    private string _priorModal="";
    private void RunCommand(Action command)
    {
        try{command();}
        catch(SimulationFault ex)when(ex.Kind=="改写确认"){AskRevision(command);}
    }
    private void AskRevision(Action command)
    {
        _revise=command;_priorModal=_modal;Modal("revision");_resume=false;
    }
    private void ReturnRevision()
    {
        _modal=_priorModal;_priorModal="";_revise=null;_hits.Clear();_dirty=true;
        if(_modal=="edit"){_entry.Show();PlaceEntry();_entry.GrabFocus();}
    }
    private void ResolveRevision(bool branch)
    {
        var commit=_revise!;ReturnRevision();
        _sim.Revise(branch,commit);
        if(!_sim.Reviewing){
            _zoomRange=null;OnSeek();
            Notice(branch?"已在新分支应用修改。原时间线仍可切换。":"修改已应用。从当前步开始重新模拟。");
        }
    }
    private void RevisionDialog()
    {
        var (x,y,w)=Dialog("修改回放中的实验",614,322,"当前停在第 "+W.Steps+" 步，原记录已到第 "+History.Steps+" 步。");
        Box(R(x,y+100,w,108),Cream,12);
        Icon("history",new(x+26,y+131),20,Gold);
        Txt("改写后续会移除这个位置之后的记录。",x+51,y+130,16,Gold,w-62,HorizontalAlignment.Left,_bold);
        TextBlock("想保留原来的变化，可以创建分支再修改。取消会保留当前回放位置和全部记录。",x+51,y+161,w-72,14,Soft,22,2);
        Button(R(x,y+245,96,44),"cancelRevision","取消",ReturnRevision);
        Button(R(x+w-334,y+245,136,44),"rewrite","改写后续",()=>ResolveRevision(false));
        Button(R(x+w-186,y+245,186,44),"forkRevision","创建分支再修改",()=>ResolveRevision(true),icon:"branch",primary:true);
    }
}
