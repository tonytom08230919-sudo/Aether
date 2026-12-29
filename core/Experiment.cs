using System.Text.Json.Serialization;

namespace Aether.Physics;

public sealed record Checkpoint(double Time,World[] Worlds,bool Edited=false,string Description="",
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] Approach[]? Paths=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] TrialMinimum? Score=null);
public sealed record Approach(string Group,int Id,string Color,Point[] Samples);
public sealed partial class Timeline
{
    public string Title {get;set;}="初始实验";
    public World[] Worlds {get;set;}=[];
    public List<Checkpoint> Frames {get;set;}=[];
    public List<Checkpoint> BeforeEdits {get;set;}=[];
    public List<Checkpoint> BeforeImpacts {get;set;}=[];
    public int Line {get;set;}=1;
    public int ParentLine {get;set;}
    public ViewSettings? SavedView {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Challenge? Trial {get;set;}
    public int SavedActive {get;set;}
    public double Every {get;set;}=0.125;
    public int MaxFrames {get;set;}=1024;
    [JsonIgnore] public double Time=>Worlds[0].Time;
    [JsonIgnore] public long Steps=>Worlds[0].Steps;

    public static World[] Snapshot(World[] worlds)
    {
        return worlds.Select(w=>{
            var s=w.Copy(false);
            s.Orbit.Peri=w.Orbit.Peri.TakeLast(2).ToList();
            s.Events=w.Events.TakeLast(2).ToList();
            s.Samples=w.Samples;
            return s;
        }).ToArray();
    }
    public static Timeline From(World[] worlds,string title,Challenge? trial=null)
    {
        var t=new Timeline{Worlds=worlds,Title=title,Trial=trial};
        t.Mark();return t;
    }
    // Edits and impacts may discard the live observation segment. Retain a
    // bounded tail at those boundaries only, never at periodic checkpoints.
    private World[] BoundarySnapshot()
    {
        var result=Snapshot(Worlds);
        int points=Math.Max(1,2048/Math.Max(1,Worlds.Sum(w=>w.Tracks.Count)));
        for(int i=0;i<result.Length;i++){
            var old=Worlds[i];var saved=result[i];
            saved.Orbit.Series=old.Orbit.Series.TakeLast(256/result.Length).ToList();
            saved.Orbit.Peri=old.Orbit.Peri.TakeLast(64).ToList();
            saved.Tracks=old.Tracks.Select(t=>new Track{BodyId=t.BodyId,Stride=t.Stride,
                Points=t.Points.TakeLast(points).ToList()}).ToList();
        }
        return result;
    }
    public void Remember(string description)
    {
        int budget=Math.Clamp(20000/Math.Max(1,Worlds.Sum(x=>x.Bodies.Count)),1,48);
        if(BeforeEdits.Count>=budget)BeforeEdits.RemoveRange(0,BeforeEdits.Count-budget+1);
        BeforeEdits.Add(new(Time,BoundarySnapshot(),true,description,Score:Trial?.Minimum));
    }
    internal void KeepImpact()
    {
        int budget=Math.Clamp(20000/Math.Max(1,Worlds.Sum(w=>w.Bodies.Count)),1,32);
        if(BeforeImpacts.Count>=budget)BeforeImpacts.RemoveRange(0,BeforeImpacts.Count-budget+1);
        var paths=new List<Approach>();
        foreach(var w in Worlds){
            if(w.PreparedImpacts.LastOrDefault() is not {} e)continue;
            foreach(int id in new[]{e.A,e.B}){
                var body=w.Bodies.Find(b=>b.Id==id);
                if(body==null)continue;
                var samples=w.Tracks.Find(t=>t.BodyId==id)?.Points.TakeLast(511).ToList()??[];
                if(samples.Count==0||samples[^1].Time<Time)samples.Add(new(Time,body.R,body.U.Length,0,0,0));
                paths.Add(new(w.Name,id,body.Color,samples.ToArray()));
            }
        }
        BeforeImpacts.Add(new(Time,BoundarySnapshot(),Paths:paths.ToArray(),Score:Trial?.Minimum));
    }
    public void Mark(bool force=false)
    {
        if(!force&&Frames.Count>0&&Time-Frames[^1].Time<Every)return;
        if(Frames.Count>0&&Frames[^1].Time==Time)Frames.RemoveAt(Frames.Count-1);
        int n=Math.Max(1,Worlds.Sum(x=>x.Bodies.Count));
        int max=Math.Max(3,Math.Min(MaxFrames,45000/n));
        if(Frames.Count>=max){
            // Discard only periodic checkpoints. An edit changes the law used to replay a gap.
            int j=1,periodic=0;
            for(int i=1;i<Frames.Count;i++)
                if(Frames[i].Edited||++periodic%2==0)Frames[j++]=Frames[i];
            Frames.RemoveRange(j,Frames.Count-j);Every=Math.Min(Every*2,1e8);
            if(Frames.Count>=max){
                if(!force)return;
                Frames.RemoveAt(0);
            }
        }
        Frames.Add(new(Time,Snapshot(Worlds),force,Score:Trial?.Minimum));
    }
    public void Validate()
    {
        if(Worlds.Length is <1 or >4||Title.Length>160||Frames.Count is <1 or >2048||Every<=0||MaxFrames is <3 or >2048||
           Line<1||ParentLine<0||ParentLine>=Line||SavedActive<0||SavedActive>=Worlds.Length)
            throw new ArgumentException("实验分支损坏。");
        SavedView?.Validate();
        void ValidateWorlds(World[] group,double clock)
        {
            if(group.Length!=Worlds.Length)throw new ArgumentException("并行组数量不一致。");
            if(group.Select(g=>g.Name).Distinct().Count()!=group.Length)throw new ArgumentException("分组标识重复。");
            foreach(var w in group){
                if(w.Time!=clock||w.Dt!=group[0].Dt||w.Steps!=group[0].Steps)throw new ArgumentException("同一快照的模拟时钟或步号不一致。");
                w.Validate();
            }
        }
        ValidateWorlds(Worlds,Time);
        Trial?.Validate(this);
        foreach(var entry in Frames.Concat(BeforeEdits).Concat(BeforeImpacts)){
            if(entry.Score is not {} m)continue;
            if(Trial is not {Legacy:false,Origin:{} o} q||m.Step<=o.Steps||m.Step>entry.Worlds[0].Steps||
               !double.IsFinite(m.Time+m.Error)||m.Error<q.Best||m.Time<=o.Time||m.Time>entry.Time||
               m.Time-o.Time<q.Until||q.Deadline>0&&m.Time-o.Time>q.Deadline||
               (entry.Worlds[0].Steps>=q.BestStep?m!=q.Minimum:m.Error<=q.Tolerance))
                throw new ArgumentException("历史快照的挑战记录与当时的计算步不符。");
        }
        if(BeforeEdits.Count>48||BeforeImpacts.Count>32)throw new ArgumentException("历史记录过多。");
        foreach(var edit in BeforeEdits.Concat(BeforeImpacts)){
            if(edit.Time>Time||edit.Worlds[0].Steps>Steps)throw new ArgumentException("历史记录超过当前时刻。");
            if(edit.Paths is {} paths&&(paths.Length>8||paths.Any(p=>p.Samples.Length>512||
                p.Color.Length!=6||!p.Color.All(Uri.IsHexDigit)||p.Samples.Any(s=>s.Time>edit.Time||!s.Position.Finite))))
                throw new ArgumentException("接触前轨迹不完整。");
            ValidateWorlds(edit.Worlds,edit.Time);
        }
        double last=double.NegativeInfinity;
        long lastStep=-1;
        foreach(var f in Frames){
            if(f.Time<=last||f.Time>Time||f.Worlds[0].Steps<=lastStep||f.Worlds[0].Steps>Steps)
                throw new ArgumentException("回放时间顺序无效。");
            ValidateWorlds(f.Worlds,f.Time);last=f.Time;lastStep=f.Worlds[0].Steps;
        }
    }
    public static void Advance(World[] worlds,bool sample=true)
    {
        PrepareGroup(worlds,worlds[0].Dt,sample);
        foreach(var w in worlds)w.Commit(sample);
    }
    public static void PrepareGroup(World[] worlds,double h,bool sample=true)
    {
        for(int i=0;i<worlds.Length;i++){
            try{worlds[i].Prepare(h);}
            catch(SimulationFault ex){throw new SimulationFault($"{worlds[i].Name} 组 · {ex.Message}",worlds[i].Name,ex.Kind,ex.A,ex.B);}
        }
    }
    // Use the same accumulated doubles as the solver. Dividing by the latest
    // dt and rounding is unreliable after a step edit or a long decimal run.
    public World[] Seek(double time,CancellationToken stop=default)
    {
        if(!double.IsFinite(time))throw new SimulationFault("请使用有效的回溯时刻。");
        time=Math.Clamp(time,Frames[0].Time,Time);
        if(time==Time)return Worlds.Select(w=>w.Copy()).ToArray();
        var frame=Frames.Last(f=>f.Time<=time);
        return Replay(frame,time,long.MaxValue,stop);
    }
    public World[] SeekStep(long step)
    {
        if(step<Frames[0].Worlds[0].Steps||step>Steps)throw new SimulationFault("此步不在保留的历史范围内。");
        if(step==Steps)return Worlds.Select(w=>w.Copy()).ToArray();
        var frame=Frames.Last(f=>f.Worlds[0].Steps<=step);
        return Replay(frame,Time,step);
    }
    public double ClockAtOrBefore(double time)
    {
        if(!double.IsFinite(time))throw new SimulationFault("请使用有效的回溯时刻。");
        if(time>=Time)return Time;
        var anchor=Frames.LastOrDefault(f=>f.Time<=time)??Frames[0];
        double t=anchor.Time,h=anchor.Worlds[0].Dt;
        for(int n=0;t+h<=time;n++){
            if(n>=2_000_000||t+h<=t)throw new SimulationFault("回放跨度超出范围，请选择更近的记录。");
            t+=h;
        }
        return t;
    }
    private const long MaxReplaySteps=2_000_000;
    private static long ReplayLimit(Checkpoint frame)
    {
        long cost=frame.Worlds.Sum(g=>Math.Max(1,g.Bodies.Count)*(long)Math.Max(1,g.Tree&&g.Opening>=.25?
            Math.Min(g.SourceCount,(int)(220/g.Opening)):g.SourceCount));
        return Math.Min(MaxReplaySteps,350_000_000/Math.Max(1,cost));
    }
    private World[] Replay(Checkpoint frame,double until,long step,CancellationToken stop=default,bool interactive=false)
    {
        var result=Restore(frame);
        var w=result[0];
        var trial=Trial?.Fork(w);
        // Opening an untrusted file is always bounded. Only the cancellable
        // background worker used by deliberate timeline gestures gets more time.
        long limit=interactive&&stop.CanBeCanceled?MaxReplaySteps:ReplayLimit(frame);
        while(w.Steps<step&&w.Time+w.Dt<=until){
            stop.ThrowIfCancellationRequested();
            if(w.Steps-frame.Worlds[0].Steps>=limit)
                throw new SimulationFault("回放跨度过大，请选择更近的记录点。");
            Advance(result);
            trial?.Observe(w);
        }
        w.RecoveredMinimum=trial?.Minimum;
        return result;
    }
    internal World[] Restore(Checkpoint frame)
    {
        var result=Snapshot(frame.Worlds);
        result[0].RecoveredMinimum=frame.Score;
        for(int i=0;i<result.Length;i++){
            var w=result[i];var src=Worlds[i];
            var events=src.Events.Where(e=>e.Time<=w.Time&&(e.Serial==0||e.Serial<=w.EventNumber)).ToList();
            if(events.Count>0)w.Events=events;
            bool SameSegment(World other)=>other.Orbit.StartTime==w.Orbit.StartTime&&other.Orbit.Source==w.Orbit.Source&&
                other.Orbit.Target==w.Orbit.Target&&other.Orbit.Energy0==w.Orbit.Energy0&&
                other.Orbit.Momentum0==w.Orbit.Momentum0&&other.Orbit.Angular0==w.Orbit.Angular0;
            var history=frame.Worlds[i].Tracks.Count>0?frame.Worlds[i]:SameSegment(src)?src:
                BeforeEdits.Concat(BeforeImpacts).Where(f=>f.Time>=w.Time).OrderBy(f=>f.Time)
                    .Select(f=>f.Worlds[i]).FirstOrDefault(SameSegment);
            if(history!=null){
                var peri=history.Orbit.Peri.Where(p=>p.Time<=w.Time).ToList();
                if(peri.Count>=w.Orbit.Peri.Count)w.Orbit.Peri=peri;
                w.Orbit.Series=history.Orbit.Series.Where(p=>p.Time<=w.Time).ToList();
            }
            foreach(var b in w.TracedBodies()){
                var track=history?.Tracks.Find(t=>t.BodyId==b.Id);
                var points=track?.Points.Where(p=>p.Time<=w.Time).ToList()??[];
                if(points.Count==0)points.Add(new(w.Time,b.R,b.U.Length,0,0,0));
                w.Tracks.Add(new(){BodyId=b.Id,Points=points,Stride=track?.Stride??1});
            }
            w.Invalidate();
        }
        return result;
    }
    // Several edits can have exactly the same step and clock. Only the
    // serial number of the modified group distinguishes their two sides.
    private int EditAnchor(int index,SimEvent item)
        =>BeforeEdits.FindLastIndex(f=>f.Time==item.Time&&f.Worlds[index].Steps==item.Step&&
            f.Worlds[index].EventNumber==item.Serial-1);
    public bool CanVisit(int index,SimEvent item)
    {
        if(index<0||index>=Worlds.Length)return false;
        if(item.EditEvent)return EditAnchor(index,item)>=0;
        return (item.Before??item.Time)>=Frames[0].Time&&item.Time<=Time||Pinned(item)!=null;
    }
    private Checkpoint? Pinned(SimEvent item)
        =>item.Impact==null?null:BeforeImpacts.LastOrDefault(f=>f.Time==item.Before&&f.Worlds[0].Steps+1==item.Step);
    public World[] Visit(int index,SimEvent item,bool before,CancellationToken stop=default)
    {
        if(!CanVisit(index,item)||!Worlds[index].Events.Contains(item))
            throw new SimulationFault("此事件早于分支起点或已不在保留的历史中。");
        if(item.EditEvent){
            int pos=EditAnchor(index,item);
            if(before)return Restore(BeforeEdits[pos]);
            if(pos+1<BeforeEdits.Count&&BeforeEdits[pos+1].Time==item.Time)
                return Restore(BeforeEdits[pos+1]);
            if(item.Time<Frames[0].Time)throw new SimulationFault("该次编辑之后的记录已超出保留范围。");
            return Seek(item.Time,stop);
        }
        if(Pinned(item) is {} anchor){
            var group=Restore(anchor);
            if(!before){
                var trial=Trial?.Fork(group[0]);
                Advance(group);trial?.Observe(group[0]);
                group[0].RecoveredMinimum=trial?.Minimum;
            }
            return group;
        }
        if(item.Before is {} start&&item.After is {} end){
            long expected=item.Step-(before&&end>start?1:0);
            // An event on step N precedes changes made while paused on N.
            var cutoff=(!before||start==end)?BeforeEdits.FirstOrDefault(f=>f.Time==end&&
                f.Worlds[index].Steps==item.Step&&f.Worlds[index].EventNumber>=item.Serial):null;
            var result=cutoff!=null?Restore(cutoff):Seek(before?start:end,stop);
            if(result[0].Steps!=expected)throw new SimulationFault("历史步号与事件不匹配。");
            return result;
        }
        // Old saves contain only the observation time. For an event strictly
        // inside a step, Seek already gives the preceding step.
        var at=Seek(item.Time,stop);
        if(before&&at[0].Time==item.Time&&at[0].Steps>Frames[0].Worlds[0].Steps)
            return SeekStep(at[0].Steps-1);
        if(!before&&at[0].Time<item.Time)return SeekStep(at[0].Steps+1);
        return at;
    }
}

public sealed class ViewSettings
{
    public bool Split {get;set;}
    public bool LocalFrames {get;set;}
    public int ReferenceId {get;set;}=-1;
    public bool ShowGeometry {get;set;}
    public bool Ortho {get;set;}
    public bool MathMode {get;set;}
    public bool TrueSize {get;set;}
    public bool ShowGrid {get;set;}
    public bool ShowVectors {get;set;}
    public bool ShowLabels {get;set;}=true;
    public bool ShowTracks {get;set;}=true;
    public bool ShowPrediction {get;set;}=true;
    public bool AutoOrbit {get;set;}
    public bool ShowPeri {get;set;}=true;
    public bool ShowImpacts {get;set;}=true;
    public bool LatestOrbit {get;set;}=true;
    public double Yaw {get;set;}=-0.26;
    public double Elevation {get;set;}=0.63;
    public double Span {get;set;}=3.7;
    public double PlaneSpan {get;set;}=3.7;
    public V Center {get;set;}
    public V PlaneCenter {get;set;}
    public int Follow {get;set;}=-1;
    public int Selected {get;set;}=2;
    public int Frame {get;set;}
    public double Glow {get;set;}=1;
    public double Brightness {get;set;}=1;
    public double TrackWidth {get;set;}=1.45;
    public double TrackAlpha {get;set;}=0.95;
    public double TrailTime {get;set;}=50;
    public double BodyScale {get;set;}=1;
    public int ColorBy {get;set;}
    public int Quality {get;set;}=1;
    public bool[] Visible {get;set;}=[true,true,true,true];
    public ArtStyle Art {get;set;}=new();
    public ViewSettings Copy(){var v=(ViewSettings)MemberwiseClone();v.Visible=[..Visible];v.Art=Art.Copy();return v;}
    public void Validate()
    {
        Art.Validate();
        if(Visible.Length!=4||!Center.Finite||!PlaneCenter.Finite||!double.IsFinite(Yaw+Elevation+Span+PlaneSpan+Glow+BodyScale+Brightness+TrackWidth+TrackAlpha+TrailTime)||
           Span is <1e-12 or >1e20||PlaneSpan is <1e-12 or >1e20||
           Glow is <0 or >10||BodyScale is <=0 or >1000||Brightness is <0 or >20||TrackWidth is <0 or >20||
           TrackAlpha is <0 or >1||TrailTime<0||Frame is <0 or >5||Quality is <0 or >2||ColorBy is <0 or >6)
            throw new ArgumentException("相机或轨迹设置无效。");
    }
}

public enum PerturbAxis { X,Y,Z,Vx,Vy,Vz }

public sealed partial class Experiment
{
    public const int CurrentFormat=5;
    public const string CurrentModel="power-vv2";
    public int Format {get;set;}=CurrentFormat;
    public int NextLine {get;set;}=2;
    public string Title {get;set;}="新宇宙";
    public string Model {get;set;}=CurrentModel;
    public Units Units {get;set;}=new();
    public ViewSettings View {get;set;}=new();
    public Timeline Now {get;set;}=new();
    public List<Timeline> Branches {get;set;}=[];
    public int Active {get;set;}
    public double Speed {get;set;}=0.18;
    public string Scenario {get;set;}="custom";
    [JsonPropertyOrder(-100)]
    public ProjectCard Card=>_storedCard??new(Title,Scenario,Challenge!=null?"challenge":View.Art.Enabled?"art":Lab!=null?"lesson":"experiment",
        Main.Bodies.Count,Cursor?.Time??Main.Time,Branches.Count+1,Main.Planar,Challenge?.Won==true,
        Reviewing?Main.Steps:null,Reviewing?Recording.Steps:null);
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public LabSession? Lab {get;set;}
    [JsonPropertyName("Challenge"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public Challenge? OldChallenge {get;set;}
    [JsonIgnore] public Challenge? Challenge=>Now.Trial;
    [JsonIgnore] public World[] Worlds=>Now.Worlds;
    [JsonIgnore] public World Main=>Now.Worlds[Active];
    [JsonIgnore] public Body? Selected=>Main.Bodies.Find(x=>x.Id==View.Selected);
    [JsonIgnore] public bool Four=>Worlds.Length==4;
    [JsonIgnore] public string Message {get;set;}="";
    public static Experiment Create(World w,string title,string id="custom",double span=3.7)
    {
        w.RestartSegment();
        return new(){Title=title,Scenario=id,Now=Timeline.From([w],"初始实验"),
          View=new ViewSettings{Ortho=w.Planar,Span=span,PlaneSpan=span,Selected=w.Bodies.ElementAtOrDefault(1)?.Id??w.First?.Id??-1}};
    }
    public void Validate()
    {
        if(Format!=CurrentFormat||Model!=CurrentModel)throw new ArgumentException("此工程的文件或计算模型版本不受支持。");
        if(Title.Length>200||Branches.Count>16||Active<0||Active>=Now.Worlds.Length||Speed is <=0 or >100000)throw new ArgumentException("工程内容无效。");
        if(OldChallenge!=null||!double.IsFinite(Speed))throw new ArgumentException("挑战记录或速度无效。");
        if(NextLine<=Now.Line||NextLine>=int.MaxValue||Branches.Any(t=>t.Line>=NextLine)||
           Branches.Select(t=>t.Line).Append(Now.Line).Distinct().Count()!=Branches.Count+1)
            throw new ArgumentException("历史分支编号冲突。");
        Units.Validate();View.Validate();Now.Validate();
        Lab?.Validate(this);
        foreach(var t in Branches)t.Validate();
    }
    public void Advance()
    {
        if(ApplyRecordedEdit())return;
        try{Timeline.PrepareGroup(Worlds,Main.Dt);}
        catch(SimulationFault ex){RecordFailure(ex);throw;}
        PublishStep();
    }
    public void RecordFailure(SimulationFault ex)
    {
        var w=Worlds.FirstOrDefault(w=>w.Name==ex.Group)??Main;
        var last=w.Events.LastOrDefault();
        if(last?.Time==w.Time&&last.Kind==ex.Kind&&last.Note==ex.Message)return;
        w.Event(ex.Kind,ex.A,ex.B,ex.Message,w.Time,w.Time,w.Time);
    }
    public void PublishStep()
    {
        bool impact=false;
        foreach(var w in Worlds)impact|=w.PreparedImpact;
        if(impact){
            Now.KeepImpact();
            foreach(var hit in Main.PreparedImpacts){
                var outcome=hit.Impact!;
                if(View.Selected==hit.A||View.Selected==hit.B)
                    View.Selected=outcome.Products.Contains(View.Selected)?View.Selected:outcome.Products[0];
                if(View.Follow==hit.A||View.Follow==hit.B)
                    View.Follow=outcome.Products.Contains(View.Follow)?View.Follow:outcome.Products[0];
            }
        }
        foreach(var w in Worlds)w.Commit();
        if(impact)RepairSelection();
        Challenge?.Observe(Main);
        if(Reviewing){AfterPlaybackStep();return;}
        Now.Mark();
        if(Lab!=null){
            if(impact||Main.Steps>Lab.Target||!Lab.Ready)Lab=null;
            else Lab.Record(this);
        }
    }
    public void RequireBranchSlot()
    {
        if(Branches.Count>=16)throw new SimulationFault("已有 16 条保留分支，请另存工程后清理分支。");
    }
    public void Archive(Timeline newer)
    {
        RequireBranchSlot();
        var selected=View.Selected;var follow=View.Follow;
        GoLive();
        Lab=null;
        SaveCamera();
        newer.Line=NextLine++;newer.ParentLine=Now.Line;
        Branches.Add(Now); Now=newer; Active=Math.Clamp(Active,0,Worlds.Length-1);
        View.Selected=selected;View.Follow=follow;
        for(int i=0;i<4;i++)View.Visible[i]=true;
        RepairSelection();
    }
    private void SaveCamera(){Now.SavedView=View.Copy();Now.SavedActive=Active;}
    private void RepairSelection()
    {
        if(Selected==null)View.Selected=Main.First?.Id??-1;
        if(View.Follow>=0&&!Main.Bodies.Any(b=>b.Id==View.Follow))View.Follow=-1;
    }
    public void SwitchTimeline(int index)
    {
        if(index<0||index>=Branches.Count)return;
        GoLive();
        Lab=null;
        SaveCamera();
        (Branches[index],Now)=(Now,Branches[index]);
        Active=Now.SavedActive;
        if(Now.SavedView!=null)View=Now.SavedView.Copy();
        else View.Visible=[true,true,true,true];
        RepairSelection();
    }
    public void BranchAt(double time,string name)
    {
        var group=Now.Seek(time);
        Archive(ForkAttempt(group,name));
    }
    public void BranchOn(int index,SimEvent item,bool before)
    {
        var group=Now.Visit(index,item,before);
        Archive(ForkAttempt(group,$"{item.Kind}{(before?"前":"后")} · {group[index].Name} 组"));
        Active=index;
        if(Main.Bodies.Any(b=>b.Id==item.B))View.Selected=item.B;
        RepairSelection();
    }
    // Leave room for a finite velocity change to alter the encounter. The
    // exact step just before contact remains available separately via BranchOn.
    public double LeadTime(SimEvent item)
    {
        double start=Recording.Frames[0].Time;
        return Recording.ClockAtOrBefore(Math.Max(start,(item.Before??item.Time)-Math.Min(.35,(item.Time-start)*.6)));
    }
    public void BranchEarlier(int index,SimEvent item)
    {
        if(index<0||index>=Worlds.Length||!Worlds[index].Events.Contains(item)||item.Before<Now.Frames[0].Time)
            throw new SimulationFault("事件不在这条时间线的回溯范围内。");
        BranchAt(LeadTime(item),"相遇前 · 调整初速度");
        Active=index;
        if(Main.Bodies.Any(b=>b.Id==item.B))View.Selected=item.B;
        RepairSelection();
    }
    public void Reset()
    {
        GoLive();
        if(Challenge!=null){RetryChallenge();return;}
        Lab=null;
        var start=Now.Frames[0];
        var group=Timeline.Snapshot(start.Worlds);
        foreach(var w in group){
            w.Tracks=w.TracedBodies().Select(b=>new Track{BodyId=b.Id}).ToList();w.Samples=0;w.Sample();
        }
        int line=Now.Line,parent=Now.ParentLine;
        Now=Timeline.From(group,Now.Title);Now.Line=line;Now.ParentLine=parent;
        RepairSelection();
    }
    public void Compare(double[]? powers=null,double perturbation=0,PerturbAxis axis=PerturbAxis.X,int? targetId=null)
    {
        powers??=[2,2.001,2.01,2.1];
        if(Main.Tree&&powers.Any(p=>p!=2))throw new SimulationFault("跨指数实验需要逐对计算，请先从算力选项切换算法。");
        if(powers.Length is <1 or >4)throw new ArgumentException("可比较一至四个宇宙。");
        if(!Enum.IsDefined(axis)||!double.IsFinite(perturbation))throw new SimulationFault("请检查微扰方向和数值。");
        int index=targetId.HasValue?Main.Bodies.FindIndex(b=>b.Id==targetId):Main.TargetIndex;
        if(perturbation!=0){
            if(index<0)throw new SimulationFault("所选微扰对象已不存在。");
            if(Main.Bodies.Count<2)throw new SimulationFault("微扰需要至少两颗天体。");
            if(Main.Planar&&axis is PerturbAxis.Z or PerturbAxis.Vz)throw new SimulationFault("二维物理不能沿垂直方向施加微扰。");
            if(powers.Any(p=>p!=Main.Law.P))throw new SimulationFault("初态微扰实验需要保持原定律。");
        }
        var group=new World[powers.Length];
        for(int i=0;i<group.Length;i++){
            var w=Main.Copy(false);
            w.Name="ABCD"[i].ToString(); w.Law.P=powers[i];
            if(i>0&&perturbation!=0){
                V direction=axis switch{PerturbAxis.X or PerturbAxis.Vx=>V.I,PerturbAxis.Y or PerturbAxis.Vy=>V.J,_=>V.K};
                var b=w.Bodies[index];
                if(axis>=PerturbAxis.Vx)b.U+=direction*(perturbation*i);else b.R+=direction*(perturbation*i);
                var previous=group[i-1].Bodies[index];
                if(b.R==previous.R&&b.U==previous.U)throw new SimulationFault("微扰低于当前坐标的双精度分辨率，请增大 δ。");
                b.Validate();
            }
            w.RestartSegment();group[i]=w;
        }
        Archive(Timeline.From(group,perturbation!=0?$"微扰对照 · #{Main.Bodies[index].Id} · {axis}  δ = {perturbation:G9}":"引力对照")); Active=0;
    }
    public void Isolate()
    {
        var w=Main.Copy();w.Name="A";Archive(Timeline.From([w],"独立副本"));Active=0;
    }
    public void Exclude(int index)
    {
        if(Worlds.Length<=1||index<0||index>=Worlds.Length)return;
        Archive(Timeline.From(Worlds.Where((_,i)=>i!=index).Select(w=>w.Copy()).ToArray(),"保留有效组"));
        Active=0;
    }
    public void ConvertDimension(bool planar,V normal)
    {
        V z=normal.Unit(V.K),x=(V.I-z*z.X).Unit(V.J),y=z.Cross(x).Unit();
        var group=Worlds.Select(w=>w.Copy(false)).ToArray();
        foreach(var w in group){
            if(w.Planar!=planar){
                foreach(var b in w.Bodies){
                    if(planar){b.R=b.R.InBasis(x,y,z).Flat();b.U=b.U.InBasis(x,y,z).Flat();}
                }
                if(planar){
                    w.Law.Field=w.Law.Field.InBasis(x,y,z).Flat();
                    foreach(var d in w.Law.Extras)w.Law.SetExtra(d.Id,d.Acceleration.InBasis(x,y,z).Flat());
                }
                w.Planar=planar;
            }
            w.RestartSegment();
        }
        Archive(Timeline.From(group,planar?"二维投影副本":"三维副本"));
        View.Ortho=planar;View.Follow=-1;View.Center=default;View.PlaneCenter=default;
        Message=group.Any(w=>w.Overlap())?"副本中天体重叠，已暂停。请先调整位置。":"已保留原时间线";
    }
    public void Edit(Action<World> change,string reason,bool all=false)
    {
        var n=Worlds.Length;
        var copies=new World[n];
        for(int i=0;i<n;i++){
            if(!all&&i!=Active){copies[i]=Worlds[i];continue;}
            var w=Worlds[i].Copy(false);
            w.Events=[..Worlds[i].Events];
            change(w);w.Invalidate();
            bool lost=w.ForgetMissingPair();w.Orbit=new();w.Validate();w.RestartSegment();
            w.Event("编辑",-1,-1,lost?reason+" · 观测对象已移除，恢复默认":reason);copies[i]=w;
        }
        var move=Challenge?.Inspect(Main,copies[Active],reason);
        AcceptRevision();
        Now.Remember(reason);
        if(move!=null)Challenge!.Record(move);
        Lab=null;
        Now.Worlds=copies;Now.Mark(true);
        RepairSelection();
    }
    // Optical and spin edits keep an undo point without discarding the
    // current orbital fit. The solver still reads updated spin on impact.
    public void UpdateBody(Body proposed,string description)
    {
        proposed.Validate();
        int index=Main.Bodies.FindIndex(b=>b.Id==proposed.Id);
        if(index<0)throw new SimulationFault("找不到要编辑的天体。");
        var b=Main.Bodies[index];
        if(Challenge!=null||b.R!=proposed.R||b.U!=proposed.U||b.Radius!=proposed.Radius||b.Mass!=proposed.Mass||
           b.Mode!=proposed.Mode||b.Charge!=proposed.Charge){
            Edit(g=>g.Bodies[index]=proposed.Copy(),description);return;
        }
        var replacement=Main.Copy();
        replacement.Bodies[index]=proposed.Copy();
        replacement.Event("外观",b.Id,-1,description);replacement.Validate();
        AcceptRevision();
        Now.Remember(description);
        var group=(World[])Worlds.Clone();group[Active]=replacement;Now.Worlds=group;Now.Mark(true);
    }
    public void ChangeStep(double dt)
    {
        if(Challenge!=null)throw new SimulationFault("挑战固定积分步长。请先在挑战面板中结束本次挑战。");
        if(!(dt>0&&dt<1e8))throw new ArgumentException("步长应为正数。");
        AcceptRevision();
        Now.Remember("变更步长");
        Lab=null;
        foreach(var w in Worlds){ w.Dt=dt;w.Event("步长",-1,-1,$"h = {dt:G6}"); }
        Now.Mark(true);
    }
    public void BranchBeforeEdit(int index=-1)
    {
        if(index<0)index=Now.BeforeEdits.Count-1;
        if(index<0||index>=Now.BeforeEdits.Count)throw new SimulationFault("没有可恢复的编辑前状态。");
        var edit=Now.BeforeEdits[index];var group=Now.Restore(edit);
        foreach(var g in group)if(g.Orbit.Series.Count==0)g.Sample();
        var branch=ForkAttempt(group,"恢复 · "+edit.Description);
        branch.BeforeEdits=Now.BeforeEdits.Take(index).ToList();
        Archive(branch);
        if(Selected==null)View.Selected=Main.First?.Id??-1;
    }
    public World[] Preview(double time)=>Recording.Seek(time);
}
