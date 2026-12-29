using Aether.Physics;
using Godot;
namespace Aether;

public partial class Main
{
    private IEnumerable<int> FilesSettled()
    {
        yield return 2;
        while(_fileWork!=null)yield return 1;
        yield return 3;
    }

    private IEnumerable<int> RestorePlayback()
    {
        Pause();_toast="";yield return 5;
        AssertUi(_sim.Reviewing&&W.Steps is >0 and <647&&W.Bodies.Count==3&&History.Steps==1280&&
            HistoryWorld.Bodies.Count==2&&_sim.Branches.Count==0&&!NeedsSave(),"new process opens the saved cursor with the full endpoint available");
        var head=HistoryWorld.Copy();long start=W.Steps;
        Still("01-cursor");Click("play");yield return 3;
        double limit=_now+15;while(!_paused&&_now<limit)yield return 1;
        AssertUi(_paused&&!_sim.Reviewing&&_sim.Branches.Count==0&&W.Steps==1280,"playing a reopened recording pauses at its endpoint");
        Same([head],[W],"reopened endpoint events, bodies and trails agree");
        Still("02-head");Click("timeline");yield return 3;Click("stepInput");yield return 3;Fill(start.ToString());
        foreach(int f in Settled())yield return f;
        AssertUi(_sim.Reviewing&&W.Steps==start&&_sim.Branches.Count==0,"return to saved step after playback");
        var pair=Examples().SingleOrDefault(x=>Path.GetFileName(x)==Portability.PairSample);
        if(pair!=null){
            Press(Key.O,true);yield return 4;Click("shelfTab5");yield return 3;
            AssertUi(_fileList.Length>=10&&_shelfItems.Values.Any(x=>x.Example&&x.Card is {Step:400,EndStep:1280}),
                "shelf distinguishes a saved cursor from the end of the recording");
            Still("03-examples");Press(Key.Escape);yield return 3;
            Press(Key.K,true);yield return 3;FindText("任意配对");yield return 3;
            AssertUi(_results[0].Detail=="示例工程","finder lists the named portable example");
            Press(Key.Enter);foreach(int f in FilesSettled())yield return f;
            AssertUi(_sim.Title=="天体观测 · 任意配对"&&W.Watch==new OrbitPair(3,4)&&W.Steps==2300&&View.Selected==4,
                "second packaged project restores selected pair");
            Click("pairCard");yield return 3;Still("04-pair");
            AssertUi(_modal=="observe"&&_station==3&&_observed==4,"pair card opens with stored observer and target");
        }
    }

    private IEnumerable<int> WorkspaceTest()
    {
        Pause();Load(Presets.Make("haven"));yield return 4;
        AssertUi(!NeedsSave()&&!NeedsSave(true),"freshly opened project is clean");
        Click("ortho");yield return 3;
        AssertUi(NeedsSave()&&NeedsSave(true)&&W.Steps==0,"camera alone needs saving");
        Click("perspective");yield return 3;
        AssertUi(!NeedsSave(),"reverting the view returns to clean");
        Click("units");yield return 3;Click("physical");yield return 3;Click("close");yield return 3;
        AssertUi(Units.Real&&NeedsSave()&&NeedsSave(true),"display unit only change can be recovered");
        Modal("quit");yield return 4;Still("01-save-on-close");Click("cancelQuit");yield return 3;
        AssertUi(_modal==""&&NeedsSave()&&Units.Real,"cancel close preserves pending settings");
        Click("new");yield return 3;Click("lib2");yield return 3;Click("preset_blank");
        foreach(int f in FilesSettled())yield return f;
        var saved=Directory.GetFiles(Saves,"*.aether").Single();
        AssertUi(ProjectFile.Read(saved).Units.Real&&W.Bodies.Count==0,"changing projects protects a settings-only experiment");
        ReadSaved(saved);foreach(int f in FilesSettled())yield return f;
        AssertUi(_sim.Scenario=="haven"&&Units.Real&&!NeedsSave(),"reopen saved display units");
        CrossStep(323);yield return 3;
        AssertUi(NeedsSave(true),"loaded homescreen system protects newly integrated steps");
        Press(Key.S,true);yield return 3;Fill("继续观测");foreach(int f in FilesSettled())yield return f;
        AssertUi(!NeedsSave()&&_sim.Title=="继续观测","successful save sets the baseline");
        Pointer(RulerPoint(.38f),true);Pointer(RulerPoint(.38f),false);
        foreach(int f in Settled())yield return f;
        AssertUi(NeedsSave()&&_sim.Reviewing,"a new playhead is a savable change");
        Press(Key.End);yield return 3;
        AssertUi(!NeedsSave()&&!_sim.Reviewing,"visiting history and returning to the same state is clean");
        Press(Key.R);foreach(int f in Settled())yield return f;
        Press(Key.S,true);yield return 3;Fill("保留开头");foreach(int f in FilesSettled())yield return f;
        string cursor=Directory.GetFiles(Saves,"保留开头*.aether").Single();
        AssertUi(!NeedsSave()&&_sim.Reviewing&&ProjectFile.Peek(cursor)==_sim.Card,"saving from the past updates title and card together");
        Press(Key.End);yield return 3;
        AssertUi(NeedsSave(),"moving from a saved cursor to the unchanged head still changes the reopen point");
        ReadSaved(cursor);foreach(int f in FilesSettled())yield return f;
        AssertUi(W.Steps==0&&History.Steps==323&&!NeedsSave()&&Directory.GetFiles(Saves,"*.aether").Length==4,
            "saving the newest point on replacement never overwrites the earlier cursor");
        var group=Presets.Make("precession");Load(group);yield return 3;
        ChooseWorld(1);AssertUi(NeedsSave(),"active comparison group alone needs saving");
        ChooseWorld(0);AssertUi(!NeedsSave(),"restoring group clears the change");
        _sim.Speed*=2;AssertUi(NeedsSave(),"speed alone needs saving");

        // Each release supersedes an unfinished background seek. Neither a
        // cancelled result nor a preview may replace the final full state.
        Load(Presets.Cluster(256,42));CrossStep(278);yield return 4;
        var original=W.Copy();var line=History;
        Pointer(RulerPoint(.64f),true);yield return 2;
        Pointer(RulerPoint(.08f));yield return 1;Pointer(RulerPoint(.84f),false);yield return 1;
        for(int i=0;i<10;i++){
            var point=RulerPoint((i*7%11+.5f)/11);
            Pointer(point,true);Pointer(point,false);yield return 1;
        }
        Pointer(RulerPoint(.45f),true);Pointer(RulerPoint(.45f),false);
        foreach(int f in Settled())yield return f;
        AssertUi(_paused&&W.Steps==125&&_sim.Reviewing&&_sim.Branches.Count==0,"newest drag wins under background tree recomputation");
        Same(line.SeekStep(125),[W],"settled tree seek matches exact dynamics and samples");
        Still("02-cluster");Click("step");yield return 2;
        double end=_now+5;while(W.Steps==125&&_now<end)yield return 1;
        Same(line.SeekStep(126),[W],"single-step via physics worker from a prior frame");
        Pointer(RulerPoint(.42f),true);Pointer(RulerPoint(.42f),false);yield return 1;
        Press(Key.Escape);foreach(int f in Settled())yield return f;
        AssertUi(W.Steps==126&&_drag==""&&!Seeking,"Escape prevents stale work from being published");
        Pointer(RulerPoint(.19f),true);foreach(int f in Settled())yield return f;
        AssertUi(W.Steps==52&&_drag=="seek","held pointer previews the exact step");
        Press(Key.Escape);Pointer(RulerPoint(.02f),false);foreach(int f in Settled())yield return f;
        AssertUi(W.Steps==126&&_paused,"Escape during a drag restores the step at mouse-down");
        Press(Key.End);foreach(int f in Settled())yield return f;
        Same([original],[W],"tree playback never altered the original");

        Load(Presets.Make("impact",true));CrossStep(1280);yield return 4;
        SeekStep(420);foreach(int f in Settled())yield return f;
        View.Follow=View.Selected=3;
        Pointer(RulerPoint(.79f),true);foreach(int f in Settled())yield return f;
        AssertUi(_drag=="seek"&&View.Follow<0&&W.Bodies.Count==2,"drag across a merge safely suspends following");
        Pointer(RulerPoint(.3f),false);foreach(int f in Settled())yield return f;
        AssertUi(View.Selected==3&&View.Follow==3&&W.Bodies.Count==3,"returning within the gesture restores the original camera target");

        var systems=Presets.Make("impact",true);systems.Compare([2,2,2,2]);
        systems.Active=0;systems.Edit(g=>g.Contact=Contact.Ignore,"A 组忽略碰撞");
        systems.Speed=16;Load(systems);yield return 4;
        Press(Key.L);yield return 3;Click("history3");yield return 3;
        Click("stopKind2");yield return 3;Click("stopGroup0");yield return 3;
        CheckLayout("any group");Still("03-stop");Click("armStop");yield return 2;
        end=_now+8;while(!_paused&&_now<end)yield return 1;
        AssertUi(_paused&&W.Steps==647&&W.Bodies.Count==3&&_sim.Worlds[1].Bodies.Count==2&&_toast.Contains("B 组"),
            "any-group alarm catches contact in a non-active universe");
        Press(Key.R);foreach(int f in Settled())yield return f;
        Press(Key.L);yield return 3;Click("history3");yield return 3;
        Click("stopKind2");yield return 3;Click("stopGroup1");yield return 3;Click("armStop");yield return 2;
        end=_now+8;while(!_paused&&_now<end)yield return 1;
        AssertUi(_paused&&!_sim.Reviewing&&W.Steps==647&&_toast.Contains("最新记录"),
            "restricted alarm ignores foreign contacts and reaches the head");
    }
}
