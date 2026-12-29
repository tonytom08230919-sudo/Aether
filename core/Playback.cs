using System.Text.Json.Serialization;
namespace Aether.Physics;

// Addresses refer to the immutable end of the current line. A time alone is
// insufficient: several edits and a collision can share a single step.
public sealed record Playhead(long Step,double Time,int Edit=-1,int Event=-1,int Group=0,bool Before=false);

public sealed class HistoryView
{
    internal HistoryView(Timeline source,Timeline line,Playhead? mark)
        => (Source,Line,Mark,End,Head)=(source,line,mark,source.Steps,source.Worlds);
    internal long End {get;}
    internal World[] Head {get;}
    internal Timeline Source {get;}
    public Timeline Line {get;}
    public Playhead? Mark {get;}
}

public sealed partial class Timeline
{
    public HistoryView AtTime(double time,CancellationToken stop=default)
    {
        if(!double.IsFinite(time))throw new SimulationFault("请选择有效的回放时刻。");
        stop.ThrowIfCancellationRequested();
        if(time>=Time)return Latest();
        var anchor=Frames.LastOrDefault(f=>f.Time<=time)??Frames[0];
        return Window(Replay(anchor,time,long.MaxValue,stop,interactive:true));
    }
    public HistoryView AtStep(long step,CancellationToken stop=default)
    {
        if(step<Frames[0].Worlds[0].Steps||step>Steps)
            throw new SimulationFault("这一步不在当前时间线的保留范围内。");
        stop.ThrowIfCancellationRequested();
        if(step==Steps)return Latest();
        return Window(Replay(Frames.Last(f=>f.Worlds[0].Steps<=step),Time,step,stop,interactive:true));
    }
    public HistoryView BeforeEdit(int index)
    {
        if((uint)index>=(uint)BeforeEdits.Count)throw new SimulationFault("没有可以回看的编辑记录。");
        var entry=BeforeEdits[index];
        return Window(Restore(entry),new(entry.Worlds[0].Steps,entry.Time,Edit:index));
    }
    public HistoryView AtEvent(int group,SimEvent item,bool before,CancellationToken stop=default)
    {
        if((uint)group>=(uint)Worlds.Length)throw new SimulationFault("事件所在的分组已移除。");
        int index=Worlds[group].Events.IndexOf(item);
        if(index<0)throw new SimulationFault("事件不在当前时间线上。");
        var states=Visit(group,item,before,stop);
        return Window(states,new(states[0].Steps,states[0].Time,Event:index,Group:group,Before:before));
    }
    // In a very long run the periodic samples may have thinned beyond the
    // budget for opening files. Keep one additional ordinary checkpoint only in
    // the serialized copy, so a slow interactive seek always opens promptly.
    internal Timeline StorePosition(Timeline current,Playhead cursor)
    {
        if(cursor is {Edit:>=0} or {Event:>=0})return this;
        var prior=Frames.Last(f=>f.Worlds[0].Steps<=cursor.Step);
        if(cursor.Step-prior.Worlds[0].Steps<=ReplayLimit(prior))return this;
        var stored=(Timeline)MemberwiseClone();
        stored.Frames=[..Frames];
        if(stored.Frames.Count>=2048){
            int victim=stored.Frames.FindIndex(1,f=>!f.Edited);
            if(victim<0)throw new SimulationFault("保留的编辑快照已满，请回到最新记录后另存。");
            stored.Frames.RemoveAt(victim);
        }
        int at=stored.Frames.FindIndex(f=>f.Time>cursor.Time);
        stored.Frames.Insert(at<0?stored.Frames.Count:at,
            new(cursor.Time,Snapshot(current.Worlds),Score:current.Trial?.Minimum));
        return stored;
    }
    private HistoryView Latest()=>new(this,this,null);
    internal HistoryView Resolve(Playhead p)
    {
        if((uint)p.Group>=(uint)Worlds.Length||p.Edit< -1||p.Event< -1||p.Event>=Worlds[p.Group].Events.Count||
           p.Edit>=0&&p.Event>=0||p.Event<0&&(p.Group!=0||p.Before))
            throw new InvalidDataException("存档中的回放定位无效。");
        var result=p.Edit>=0?BeforeEdit(p.Edit):p.Event>=0?
            AtEvent(p.Group,Worlds[p.Group].Events[p.Event],p.Before):AtStep(p.Step);
        if(result.Mark!=p)throw new InvalidDataException("回放指针与时间线记录不一致。");
        return result;
    }
    internal static bool Included(Checkpoint entry,World[] at)
    {
        if(entry.Time!=at[0].Time)return entry.Time<at[0].Time;
        for(int i=0;i<at.Length;i++)if(entry.Worlds[i].EventNumber>at[i].EventNumber)return false;
        return true;
    }
    private HistoryView Window(World[] states,Playhead? mark=null)
    {
        var w=states[0];
        if(w.Steps==Steps&&states.Zip(Worlds,(at,end)=>at.EventNumber==end.EventNumber).All(x=>x))return Latest();
        var view=new Timeline{
            Title=Title,Worlds=states,Line=Line,ParentLine=ParentLine,
            SavedActive=SavedActive,Every=Every,MaxFrames=MaxFrames,
            Trial=Trial?.Fork(w),
            Frames=Frames.TakeWhile(f=>Included(f,states)).ToList(),
            BeforeEdits=BeforeEdits.Where(f=>Included(f,states)&&
                (f.Time<w.Time||f.Worlds.Where((g,i)=>g.EventNumber<states[i].EventNumber).Any())).ToList(),
            BeforeImpacts=BeforeImpacts.Where(f=>f.Time<w.Time).ToList()
        };
        // Pre-edit states and pinned collisions can precede the oldest periodic
        // checkpoint. The previous path must still have an exact starting state.
        if(view.Frames.Count==0||mark!=null&&view.Frames[^1].Time!=w.Time)
            view.Frames.Add(new(w.Time,Snapshot(states),true,Score:view.Trial?.Minimum));
        return new(this,view,mark??new(w.Steps,w.Time));
    }
}

public sealed partial class Experiment
{
    private ProjectCard? _storedCard;
    private Timeline? _recording;
    private LabSession? _recordedLab;
    private Playhead? _special;
    private int _nextAnchor;
    private bool? _revision;
    [JsonIgnore] public Timeline Recording=>_recording??Now;
    [JsonIgnore] public bool Reviewing=>_recording!=null;
    public HistoryView CurrentView()=>new(Recording,Now,Position);
    [JsonIgnore] public Playhead? Position=>Reviewing?_special??new(Now.Steps,Now.Time):null;
    // The file carries the full original line and a compact playhead. Reviewing
    // a large experiment never duplicates its checkpoints or counts as a fork.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Playhead? Cursor {get;set;}
    internal Experiment ForStorage(string? title=null)
    {
        if(!Reviewing&&title==null)return this;
        var full=(Experiment)MemberwiseClone();
        full.Title=title??Title;
        if(!Reviewing)return full;
        // Shelf metadata must describe what reopens, including pre-impact
        // bodies and the current score, not the stored end of the recording.
        full._storedCard=Card with{Title=full.Title};full.Cursor=Position;
        full.Now=Recording.StorePosition(Now,full.Cursor!);full.Lab=_recordedLab;
        full._recording=null;full._special=null;full._recordedLab=null;
        return full;
    }
    internal void RestoreCursor()
    {
        if(Cursor is not {} p)return;
        Cursor=null;
        try{Display(Recording.Resolve(p));}
        catch(SimulationFault ex){throw new InvalidDataException("无法定位存档中的回放时刻。",ex);}
    }
    public void Display(HistoryView view)
    {
        if(!ReferenceEquals(Recording,view.Source)||Recording.Steps!=view.End||Recording.Worlds!=view.Head)throw new SimulationFault("时间线已切换，请重新定位。");
        if(view.Mark==null){GoLive();return;}
        if(!Reviewing){_recording=Now;_recordedLab=Lab;}
        Now=view.Line;_special=view.Mark is {Edit:>=0} or {Event:>=0}?view.Mark:null;
        _nextAnchor=Recording.Frames.FindIndex(f=>f.Time>Now.Time);
        // Do not expose a solved lesson or its future samples in a past frame.
        Lab=null;
        RepairSelection();
    }
    public void GoLive()
    {
        if(_recording==null)return;
        Now=_recording;Lab=_recordedLab;
        ClearCursor();RepairSelection();
    }
    private void ClearCursor()
    {
        _recording=null;_recordedLab=null;_special=null;_nextAnchor=-1;
    }
    // Run from the past along the same recorded edits. Reaching the end
    // reinstates the untouched original, including all sampled observations.
    public bool ApplyRecordedEdit()
    {
        if(!Reviewing||_special==null)return false;
        if(Now.Steps<Recording.Frames[0].Worlds[0].Steps){
            if(Now.Steps+1!=Recording.Frames[0].Worlds[0].Steps)
                throw new SimulationFault("此快照与最早保留步之间有空缺。请拖动到保留区间，或从此快照创建分支。");
            return false;
        }
        var frame=Recording.Frames.LastOrDefault(f=>f.Time==Now.Time);
        if(frame!=null&&!Timeline.Included(frame,Worlds)||Now.Steps==Recording.Steps){
            Display(Recording.AtStep(Now.Steps));return true;
        }
        return false;
    }
    private void AfterPlaybackStep()
    {
        _special=null;
        if(Now.Steps>=Recording.Steps){GoLive();return;}
        if(_nextAnchor<0||_nextAnchor>=Recording.Frames.Count)return;
        var next=Recording.Frames[_nextAnchor];
        if(next.Worlds[0].Steps>Now.Steps)return;
        if(next.Edited||next.Time!=Now.Time){Display(Recording.AtStep(Now.Steps));return;}
        Now.Frames.Add(next);_nextAnchor++;
    }
    public void UndoEdit(int index=-1)
    {
        if(index<0&&Now.BeforeEdits.Count>0)index=Recording.BeforeEdits.IndexOf(Now.BeforeEdits[^1]);
        Display(Recording.BeforeEdit(index));
    }
    public void BranchHere(string title)
    {
        var group=Worlds.Select(w=>w.Copy()).ToArray();
        Archive(ForkAttempt(group,title));
    }
    // Called only after the user has chosen how to handle the retained future.
    // A failed validation must leave both the playhead and the future intact.
    public void Revise(bool branch,Action commit)
    {
        if(!Reviewing||_revision!=null)throw new SimulationFault("回放位置已改变，请重试。");
        _revision=branch;
        try{commit();}finally{_revision=null;}
    }
    private void AcceptRevision()
    {
        if(!Reviewing)return;
        if(!_revision.HasValue)throw new SimulationFault("正在回放。请选择从这里改写，或主动创建分支。",kind:"改写确认");
        if(_revision.Value)Archive(Timeline.From(Worlds,$"回放分支 · 第 {Main.Steps} 步",Challenge));
        else ClearCursor();
    }
}
