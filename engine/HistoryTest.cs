using Aether.Physics;
using Godot;
using System.Text.Json;
namespace Aether;

public partial class Main
{
    private IEnumerable<int> HistoryTest()
    {
        Pause();yield return 2;Click("new");yield return 3;Click("lib3");yield return 2;Click("preset_impact");yield return 5;
        AssertUi(_lesson==Lesson.Impact&&W.Contact==Contact.Merge&&W.Bodies.Count==3&&_paused,"opened 3D impact practice");
        CheckLayout("encounter");Still("01-meeting");
        Click("speed");yield return 3;Fill("1");yield return 3;Click("guideNext");yield return 3;
        double start=_now;
        while(W.Time<.425&&!_paused&&_now-start<12)yield return 1;
        Still("02-approach");
        while(!_paused&&_now-start<12)yield return 1;
        AssertUi(W.Steps==1280&&_paused&&W.Bodies.Count==2&&_sim.Now.BeforeImpacts.Count==1,"automatic stop after merge");
        var original=W.Copy();
        var impact=original.Events.Single(e=>e.Kind=="合并");
        AssertUi(impact.Step==647&&impact.Impact is {MassChange:0,Products.Length:1}&&impact.B==3&&_sim.Selected?.Id!=3,
            "stable IDs and pre-impact snapshot");
        yield return 5;Still("03-after");
        AssertUi(_sim.Now.BeforeImpacts.Single().Paths?.Length==2&&_hits.Any(h=>h.Name=="impactMarker"),
            "both approach paths and the impact marker are available");
        Click("impactMarker");yield return 4;Click("close");yield return 4;
        Click("guideNext");yield return 4;
        AssertUi(_modal=="timeline"&&_historyTab==1&&_focused?.Step==647,"inspected the merge from the guide");
        Click("eventType1");yield return 3;
        AssertUi(_historyEvents.Length==2&&_historyEvents.All(e=>e.Kind is "合并" or "近遇"),"filtered close and impact events");
        Still("04-event");CheckLayout("impact record");
        Click("changeCourse");yield return 5;Still("05-fork");
        var before=W.Copy();
        AssertUi(W.Steps==287&&W.Bodies.Count==3&&_sim.Branches.Count==1&&View.Selected==3&&_paused,
            "forked before irreversible contact and selected the second participant");
        Click("guideNext");yield return 4;
        AssertUi(_modal=="body"&&_property==1&&_draft.Id==3,"editor opened on position and velocity");
        Click("applyBody");yield return 4;
        AssertUi(_lesson==Lesson.Impact&&_sim.Now.BeforeEdits.Count==0,"unchanged draft stays at the same lesson step");
        Click("units");yield return 3;Click("physical");yield return 3;Click("close");yield return 4;
        AssertUi(Units.Real&&PracticeVelocity.Contains("km/s")&&PracticeVelocity.Contains(Vel(-.95)),
            "guide uses current display speed units");
        Click("guideNext");yield return 4;Still("05-physical");
        Click("suggestVx");yield return 3;
        AssertUi(_draft.U.X==-.95&&W.Bodies[2].U==before.Bodies[2].U,"suggestion changes the draft only");
        Click("cancelBody");yield return 3;
        Click("units");yield return 3;Click("natural");yield return 3;Click("close");yield return 3;
        Click("guideNext");yield return 4;
        Still("06-single");Click("vel0");yield return 3;
        Fill("-0,95");yield return 3;
        AssertUi(_modal=="edit"&&_error!=""&&_draft.U==before.Bodies[2].U,"ambiguous separators are rejected without changing the draft");
        Fill("−０．９５");yield return 3;
        AssertUi(_modal=="body"&&_draft.U.X==-.95&&W.Bodies[2].U==before.Bodies[2].U,
            "manual entry accepts printed minus sign and full-width decimal input");
        Click("applyBody");yield return 4;
        AssertUi(W.Bodies[2].U==(before.Bodies[2].U with{X=-.95})&&_sim.Now.BeforeEdits.Count==1&&
            W.Bodies.Take(2).Zip(before.Bodies,(a,b)=>a.R==b.R&&a.U==b.U).All(z=>z)&&W.Bodies[2].R==before.Bodies[2].R,
            "one change to vx only");
        Click("guideNext");yield return 4;
        start=_now;while(!_paused&&_now-start<12)yield return 1;
        AssertUi(W.Time==original.Time&&W.Steps==original.Steps&&W.Bodies.Count==3&&!W.Events.Any(e=>e.ContactEvent),
            "alternate fly-by at the same step");
        yield return 5;Still("07-alternate");
        Click("guideNext");yield return 3;Click("renameBranch");yield return 3;Fill("只改一次横向速度");yield return 4;
        Still("08-both");CheckLayout("branch list");
        Click("history2");yield return 4;Still("09-before-edit");
        AssertUi(_sim.Now.BeforeEdits.Count==1&&FindButton("restore0").Click!=null,"pre-edit archive listed");
        Click("history0");yield return 3;Click("switch0");yield return 4;
        Same([original],[W],"original merged trajectory survived alternative");
        Click("guideAlt");yield return 3;Fill("双时间线验收");yield return 3;
        while(_fileWork!=null)yield return 1;
        yield return 3;
        var file=Directory.GetFiles(Saves,"*.aether").Single();
        File.Copy(file,Path.Combine(_outputDir,"accepted.aether"),true);
        AssertUi(File.Exists(file)&&ProjectFile.Read(file).Branches.Single().Worlds[0].Bodies.Count==3,"both branches persisted via in-app save");
        Click("leaveGuide");yield return 4;
        Click("lastEvent");yield return 3;Click("eventBefore");yield return 4;while(Seeking)yield return 1;
        AssertUi(_paused&&W.Steps==646&&W.Bodies.Count==3&&W.Events.All(s=>s.Kind!="合并"),"went to pre-impact step");
        Still("10-before");Click("step");yield return 4;
        AssertUi(W.Steps==647&&W.Bodies.Count==2&&W.Events.Single(e=>e.Kind=="合并").Time==impact.Time,
            "single step reproduces same merge time");
        Still("11-replay");
        Press(Key.L);yield return 4;Click("switch"+_sim.Branches.FindIndex(t=>t.Title=="只改一次横向速度"));yield return 4;
        Press(Key.L);yield return 4;Click("history1");yield return 3;Click("eventType3");yield return 4;
        AssertUi(_focused?.Kind=="编辑","show a single edit in the operation filter");
        Click("editBefore");yield return 4;while(Seeking)yield return 1;
        Same([before],[W],"edit event restores the exact pre-edit branch");
        AssertUi(_sim.Reviewing&&_sim.Branches.Count==1,"event navigation retained both originals without forking");
        Click("goLive");yield return 4;
        Press(Key.L);yield return 4;Click("history1");yield return 3;Click("eventType3");yield return 3;
        Click("editAfter");yield return 4;while(Seeking)yield return 1;
        AssertUi(W.Time==before.Time&&W.Steps==287&&W.Bodies[2].U.X==-.95,"edit event restores the exact post-edit branch");
    }

    private IEnumerable<int> RestoreTest()
    {
        Pause();yield return 6;
        var original=W.Copy();
        AssertUi(_sim.Scenario=="impact"&&W.Steps==1280&&W.Bodies.Count==2&&_sim.Branches.Count==1,
            "fresh process loaded dual-timeline file at original endpoint");
        var initial=_sim.Now.Line;
        var hit=W.Events.Single(x=>x.Kind=="合并");
        Press(Key.L);yield return 4;Click("switch0");yield return 5;
        AssertUi(W.Bodies.Count==3&&W.Steps==original.Steps&&_sim.Now.ParentLine==initial&&
            _sim.Now.Frames[0].Worlds[0].Bodies[2].U.X==-.95&&_sim.Now.BeforeEdits.Count==1&&
            W.Events.All(e=>e.Kind!="合并"),"restored independent fly-by and single edit");
        Still("01-other");
        var alt=W.Copy();Click("step");yield return 3;alt.Step();
        AssertUi(W.Bodies.Select(b=>b.R).SequenceEqual(alt.Bodies.Select(b=>b.R)),"continue alternative after reopening");
        Click("timeline");yield return 3;Click("switch0");yield return 4;
        AssertUi(W.Steps==1280&&W.Bodies.Count==2,"other branch did not advance");
        Still("02-original");
        Click("timeline");yield return 3;Click("history1");yield return 3;Click("eventType1");yield return 3;
        Click("event0");yield return 3;Still("03-record");Click("eventBefore");yield return 4;while(Seeking)yield return 1;
        AssertUi(W.Steps==646&&W.Time==hit.Before&&W.Bodies.Count==3,"fresh-process rewind to exact pre-impact state");
        Click("step");yield return 3;
        AssertUi(W.Steps==647&&W.Time==hit.After&&W.Bodies.Count==2,"one step to the recorded post-impact state");
        CrossStep(633);yield return 4;Still("04-repeated");
        AssertUi(W.Steps==original.Steps&&W.Time==original.Time&&JsonSerializer.Serialize(W.Bodies)==JsonSerializer.Serialize(original.Bodies)&&
            JsonSerializer.Serialize(W.Events)==JsonSerializer.Serialize(original.Events)&&W.Seed==original.Seed,
            "bitwise-identical full body state, seed and event log after replay in fresh process");
        Evidence("replay",new{hashInput=Arg("label","project"),hit,original.Steps,W.Time,original.Bodies,
            alternate=alt.Bodies,reproduced=W.Bodies,branchCount=1+_sim.Branches.Count});
    }
}
