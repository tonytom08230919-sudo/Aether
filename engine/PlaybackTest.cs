using Aether.Physics;
using Godot;
using System.Diagnostics;
using System.Text.Json;
namespace Aether;

public partial class Main
{
    private IEnumerable<int> Settled()
    {
        double limit=_now+15;yield return 1;
        while(Seeking&&_now<limit)yield return 1;
        if(Seeking)throw new TimeoutException("history did not settle");
        yield return 2;
    }
    private Vector2 RulerPoint(float fraction)
    {
        var r=FindButton("seek").R;
        return new(r.Position.X+7+(r.Size.X-14)*fraction,r.GetCenter().Y);
    }
    private IEnumerable<int> PlaybackTest()
    {
        Pause();Load(Presets.Make("impact",true));_sim.Speed=4;CrossStep(1280);yield return 4;
        var end=W.Copy();var line=History;
        var record=JsonSerializer.Serialize(line);
        AssertUi(_paused&&end.Bodies.Count==2&&line.BeforeImpacts.Count==1&&W.Steps==1280,"recorded impact and endpoint");
        CheckLayout("ruler");Still("01-latest");
        var gold=RulerPoint(.92f);
        Pointer(gold,true);yield return 1;
        Pointer(RulerPoint(.2f));foreach(int f in Settled())yield return f;
        AssertUi(_drag=="seek"&&_modal==""&&_paused&&_sim.Reviewing&&W.Steps is >=255 and <=256&&W.Bodies.Count==3&&
            HistoryWorld.Bodies.Count==2&&_sim.Branches.Count==0,"dragging updates the actual scene before mouse-up");
        CheckLayout("drag");Still("02-held");
        Pointer(RulerPoint(.8f));foreach(int f in Settled())yield return f;
        AssertUi(W.Bodies.Count==2&&W.Steps is >=1023 and <=1024&&_drag=="seek","dragging right crosses the impact without losing the end");
        Pointer(RulerPoint(.33f),false);foreach(int f in Settled())yield return f;
        AssertUi(_drag==""&&_modal==""&&_paused&&W.Bodies.Count==3&&W.Steps is >=421 and <=423,"final release location is authoritative");
        Pointer(new(52,380));yield return 4;Still("03-paused");
        long at=W.Steps;
        Press(Key.Left);foreach(int f in Settled())yield return f;
        AssertUi(W.Steps==at-1&&_sim.Branches.Count==0,"left arrow is one step back");
        Press(Key.Right);yield return 3;AssertUi(W.Steps==at,"right arrow is one step forward");
        Click("save");yield return 3;Fill("时间轴回放");yield return 3;while(_modal=="busy")yield return 1;
        var path=Directory.GetFiles(Saves,"*.aether").Single();
        var saved=ProjectFile.Read(path);
        AssertUi(saved.Reviewing&&saved.Main.Steps==at&&saved.Recording.Steps==1280&&saved.Branches.Count==0,
            "save from the past restored the cursor and the entire future");
        var disk=saved.Recording.Worlds[0];
        var savedHit=disk.Events.Single(e=>e.Impact!=null);
        var rawHit=end.Events.Single(e=>e.Impact!=null);
        Evidence("compare",new{
            events=end.Events.SequenceEqual(disk.Events),
            shared=ReferenceEquals(rawHit.Impact!.Products,savedHit.Impact!.Products),
            sameProducts=rawHit.Impact.Products.SequenceEqual(savedHit.Impact.Products),
            sameEventData=JsonSerializer.Serialize(end.Events)==JsonSerializer.Serialize(disk.Events),
            sameBodyData=JsonSerializer.Serialize(end.Bodies)==JsonSerializer.Serialize(disk.Bodies),
            sameTrackData=JsonSerializer.Serialize(end.Tracks)==JsonSerializer.Serialize(disk.Tracks),
            sameOrbit=JsonSerializer.Serialize(end.Orbit)==JsonSerializer.Serialize(disk.Orbit)
        });
        AssertUi(JsonSerializer.Serialize(end)==JsonSerializer.Serialize(disk),"all persisted fields exact after reopening");
        File.Copy(path,Path.Combine(_outputDir,"cursor.aether"));
        Load(saved);yield return 4;Click("play");yield return 4;
        double deadline=_now+8;while(!_paused&&_now<deadline)yield return 1;
        AssertUi(_paused&&!_sim.Reviewing&&W.Steps==1280&&_sim.Branches.Count==0,"play stops on the last recorded step");
        AssertUi(JsonSerializer.Serialize(end)==JsonSerializer.Serialize(W),"complete serialized world exact after returning to the latest step");
        Same([end],[W],"automatic playback ended with untouched samples and collision");
        Press(Key.R);foreach(int f in Settled())yield return f;
        AssertUi(W.Steps==0&&W.Bodies.Count==3&&_sim.Branches.Count==0,"reset is a reversible jump");
        Press(Key.End);yield return 3;
        Pointer(RulerPoint(.65f),true,MouseButton.WheelUp);yield return 2;
        AssertUi(_zoomRange is {} z&&Math.Abs(z.Last-z.First-end.Time*.5)<1e-10,"wheel zooms about the pointer");
        Pointer(RulerPoint(.5f),true,MouseButton.Left,true);Pointer(RulerPoint(.5f),false);yield return 3;
        AssertUi(_zoomRange==null&&W.Steps==1280,"double-click resets the ruler");
        Click("timeline");yield return 3;Click("stepInput");yield return 3;Fill("646");
        foreach(int f in Settled())yield return f;
        AssertUi(W.Steps==646&&W.Bodies.Count==3&&_modal==""&&_sim.Branches.Count==0,"integer step before contact");
        Press(Key.L);yield return 3;Click("history3");yield return 3;Click("stopKind2");yield return 3;
        CheckLayout("automatic stop");Still("04-on-contact");
        Click("armStop");yield return 4;deadline=_now+6;while(!_paused&&_now<deadline)yield return 1;
        AssertUi(_paused&&_alarm==null&&W.Steps==647&&W.Bodies.Count==2&&_sim.Reviewing,"contact alarm stops a replay within a batch");
        Click("goLive");yield return 3;
        _sim.Speed=64;Press(Key.L);yield return 3;Click("history3");yield return 3;Click("stopStep");yield return 3;Fill("1351");yield return 3;
        Click("armStop");yield return 4;deadline=_now+6;while(!_paused&&_now<deadline)yield return 1;
        AssertUi(_paused&&_alarm==null&&W.Steps==1351,"exact step stop in a high-speed batch");
        Click("play");yield return 3;
        Pointer(RulerPoint(.5f),true);Pointer(RulerPoint(.5f),false);foreach(int f in Settled())yield return f;
        AssertUi(_paused&&_sim.Reviewing&&Math.Abs(W.Steps*2-History.Steps)<=2,"dragging while running pauses at a stable endpoint");
        Press(Key.End);yield return 3;

        Load(Presets.Make("ellipse",true));CrossStep(512);
        _sim.ChangeStep(W.Dt/2);_sim.Edit(g=>g.Law.P=2.04,"换定律");CrossStep(512);
        var endLaw=W.Copy();yield return 4;
        Click("timeline");yield return 3;Click("stepInput");yield return 3;Fill("511");
        foreach(int f in Settled())yield return f;
        Click("step");yield return 3;
        AssertUi(_sim.Reviewing&&W.Steps==512&&W.Dt==endLaw.Dt&&W.Law.P==2.04,"step replays multiple edits at the same time");
        Press(Key.Z,true);yield return 4;
        AssertUi(W.Law.P==2&&W.Dt==endLaw.Dt&&_sim.Branches.Count==0,"undo shows the correct pre-edit snapshot");
        Click("inspector0");yield return 3;Click("power");yield return 3;Fill("2.1");yield return 3;
        AssertUi(_modal=="revision"&&W.Law.P==2&&_sim.Reviewing&&HistoryWorld.Law.P==2.04,"editing the past prompts before any mutation");
        Still("05-decision");CheckLayout("decision");
        Press(Key.Escape);yield return 3;
        AssertUi(_modal=="edit"&&_entry.Text=="2.1"&&_sim.Reviewing,"cancel returns to the populated form");
        Click("apply");yield return 3;Click("rewrite");yield return 4;
        AssertUi(_modal==""&&!_sim.Reviewing&&W.Law.P==2.1&&History.Steps==512&&_sim.Branches.Count==0,"rewrite keeps the line number and replaces the future");
        Press(Key.R);foreach(int f in Settled())yield return f;
        AssertUi(W.Steps==0&&W.Law.P==2&&W.Dt==endLaw.Dt*2,"record before a rewritten edit remains seekable");
        Click("power");yield return 3;Fill("1.97");yield return 3;Click("forkRevision");yield return 4;
        AssertUi(! _sim.Reviewing&&W.Steps==0&&W.Law.P==1.97&&_sim.Branches.Count==1&&
            _sim.Branches[0].Worlds[0].Law.P==2.1&&_sim.Branches[0].Steps==512,"explicit fork on edit preserves the unmodified line");
        _sim.Validate();
        var full=Presets.Make("ellipse",true);
        for(int i=0;i<16;i++)full.BranchHere("对照 "+i);
        Load(full);CrossStep(3200);yield return 4;
        var before=JsonSerializer.Serialize(History);
        var times=new List<double>();
        for(int i=0;i<36;i++){
            float f=(i*19%37+.4f)/37;
            var point=RulerPoint(f);var clock=Stopwatch.StartNew();
            Pointer(point,true);
            if(i%3==0){
                Pointer(RulerPoint(1-f));Pointer(RulerPoint(.03f));Pointer(point);
            }
            Pointer(point,false);yield return 1;while(Seeking)yield return 1;
            times.Add(clock.Elapsed.TotalMilliseconds);
            if(!_paused||_modal!=""||_sim.Branches.Count!=16||Math.Abs(W.Steps-3200*f)>1.01)
                throw new Exception("scrub lost position with a full shelf "+i+" / "+W.Steps);
        }
        Press(Key.End);yield return 4;
        AssertUi(JsonSerializer.Serialize(History)==before&&_sim.Branches.Count==16&&W.Steps==3200,
            "full 16-branch shelf supports repeated scrubbing and exact return without evictions");
        AssertUi(JsonSerializer.Serialize(line)==record,"first recorded line was never modified by scrubbing or saving");
        Evidence("ruler",new{steps=3200,branches=16,samples=times.Count,ms=times,median=times.Order().ElementAt(times.Count/2),
            p95=times.Order().ElementAt((int)(times.Count*.95)),max=times.Max()});
        Load(Presets.Make("ellipse",true));CrossStep(1200);yield return 3;
        Pointer(RulerPoint(.25f),true);Pointer(RulerPoint(.25f),false);foreach(int f in Settled())yield return f;
        long forkStep=W.Steps;Click("doBranch");yield return 4;
        AssertUi(W.Steps==forkStep&&_sim.Branches.Count==1&&_sim.Branches[0].Steps==1200&&!_sim.Reviewing,"explicit branch button forks exactly once");
        Click("timeline");yield return 3;Still("06-branches");CheckLayout("explicit branch");
    }
}
