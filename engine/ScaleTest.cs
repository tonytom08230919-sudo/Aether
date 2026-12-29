using Godot;
using Aether.Physics;

namespace Aether;

public partial class Main
{
    private IEnumerable<int> ComputeTest()
    {
        Load(Presets.Cluster(2048,42));yield return 6;
        var source=W.Copy();
        Press(Key.K);yield return 4;Press(Key.F1);yield return 3;
        AssertUi(_reviewPage==2&&_modal=="compute","in-context scale guide");
        CheckLayout("scale guide");Still("01-choose");
        Click("reviewPage0");yield return 3;Click("angle1");yield return 3;
        Click("quadCorrection");yield return 3;Click("audit");yield return 2;
        while(_modal=="busy")yield return 1;
        AssertUi(_audit is {Quadrupole:false,Targets:2048}&&W.Quadrupole,"measure a candidate without applying");
        var baseRms=_audit!.RelativeRms;yield return 3;Still("02-monopole");
        Click("quadCorrection");yield return 3;
        AssertUi(_audit==null&&_study==null,"pending results invalidated with the candidate");
        Click("audit");yield return 2;
        while(_modal=="busy")yield return 1;
        AssertUi(_audit is {Quadrupole:true,Targets:2048}&&_audit.RelativeRms<baseRms*.25,"fourfold improvement on the seeded example");
        AssertUi(_audit is {Refined:0}&&_audit.InitialPeakRelative==_audit.PeakRelative,"no extra walk needed at the balanced opening for this snapshot");
        yield return 3;CheckLayout("force");Still("03-force");
        Click("reviewPage1");yield return 3;Click("shortStudy");yield return 1;
        Press(Key.Escape);yield return 2;
        while(_modal=="busy")yield return 1;
        AssertUi(_modal=="compute"&&_study==null,"cancelled replay does not post stale values");
        yield return 3;Click("shortStudy");yield return 2;
        while(_modal=="busy")yield return 1;
        AssertUi(_study is {Targets:2048,Steps:8}&&_study.StepGap.PositionRms>0&&_study.OpeningGap.PositionRms>0,"separate tree and step errors");
        yield return 4;CheckLayout("three-way replay");Still("04-short");
        Click("reviewPage4");yield return 3;CheckLayout("timing introduction");
        Click("timeSolvers");yield return 2;while(_modal=="busy")yield return 1;
        yield return 3;
        AssertUi(_timedStudy is {Targets:2048,Steps:24,Theta:.55,Quadrupole:true} rate&&
            rate.Direct.RehearsalMs>0&&rate.Tree.RehearsalMs>0&&rate.Direct.Milliseconds.Length==3&&rate.Tree.Milliseconds.Length==3&&
            rate.Direct.SimulatedPerSecond>0&&rate.Tree.SimulatedPerSecond>0&&rate.Gap.PositionRms>0,
            "paired warmed step benchmark and a co-timed orbit difference");
        CheckLayout("warmed solver timing");Still("04c-speed");
        Click("reviewPage3");yield return 3;Click("scanForce");yield return 1;
        while(_modal=="busy")yield return 1;
        yield return 4;CheckLayout("scan");Still("04b-scan");
        AssertUi(_scan!.Any(a=>a.Refined>0&&a.Refined<a.Targets),"coarser openings selectively refine weak resultants");
        AssertUi(_scan is {Length:6}&&_scan.Select(r=>r.DirectMs).Distinct().Count()==1&&
            _scan.Single(r=>r.Opening==.55).RelativeRms==_audit!.RelativeRms&&_study!=null,"one shared direct sum across six candidate trees");
        Click("saveReview");yield return 2;while(_modal=="busy")yield return 1;
        var file=Directory.GetFiles(Exports,"计算复核*.json").Single();
        using(var review=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(file))){
            var rateData=review.RootElement.GetProperty("benchmark");
            AssertUi(rateData.GetProperty("Direct").GetProperty("Median").GetDouble()==_timedStudy!.Direct.Median&&
                rateData.GetProperty("Gap").GetProperty("PositionRms").GetDouble()==_timedStudy.Gap.PositionRms,
                "export includes the measured solver timings and aligned error");
        }
        File.Copy(file,Path.Combine(_outputDir,"review.json"),true);
        Same([source],[W],"all three integrations and audits leave the real world unchanged");
        yield return 3;Click("rmsBudget");yield return 3;Fill("0");yield return 3;
        AssertUi(!_hits.Any(h=>h.Name=="useSuggested"),"no recommendation when no opening meets the ceiling");
        Click("rmsBudget");yield return 3;Fill("0.02");yield return 3;
        var suggested=OpeningScan.Suggest(_scan!,.0002,.01);
        Click("useSuggested");yield return 3;
        AssertUi(_angle==suggested!.Opening&&W.Opening==.55&&_reviewPage==0&&_audit==suggested,"recommendation remains a preview");
        Click("angle0");yield return 3;
        AssertUi(_timedStudy==null,"editing the opening invalidates timing results");
        Click("treeSolve");yield return 5;
        AssertUi(W.Opening==.30&&W.Quadrupole&&W.Steps==source.Steps,"commit selected angle only on apply");
        Press(Key.Period);yield return 2;while(_queuedStep)yield return 1;
        AssertUi(W.Steps==source.Steps+1&&_paused,"one queued step at fixed resolution");
        Press(Key.K);yield return 3;Click("particles");yield return 3;Fill("60000");yield return 3;
        Click("makeBelt");yield return 1;while(_modal=="busy")yield return 1;
        while(W.Steps<16)yield return 1;
        Pause();yield return 6;
        AssertUi(W.Bodies.Count==60002&&W.SourceCount==2&&_cosmos.Batched>=60000,"60,000 test particles and two sources");
        Still("05-belt");var time=W.Time;
        Press(Key.K);yield return 3;Click("audit");yield return 1;
        while(_modal=="busy")yield return 1;
        AssertUi(_audit is {Targets:60002,Sources:2,RelativeRms:<1e-12}&&time==W.Time,"all passive accelerations audited without time drift");
        yield return 3;Click("close");yield return 3;
        var before=W.Copy();
        Click("save");yield return 3;Fill("星尘环 六万");yield return 2;
        while(_modal=="busy")yield return 1;
        var path=Directory.GetFiles(Saves,"星尘环 六万*.aether").Single();
        Load(Presets.Make("haven"));ReadSaved(path);yield return 2;
        while(_modal=="busy")yield return 1;
        Same([before],[W],"60,002-body round trip through real save and open");
        before.Step();Press(Key.Period);yield return 3;while(_queuedStep)yield return 1;
        Same([before],[W],"the first post-load step matches an untouched control");
        _toast="";yield return 3;
        var last=W.Bodies[^1];
        Press(Key.K,true);yield return 3;
        AssertUi(_results.Count>=W.Bodies.Count,"finder includes all sixty thousand particles");
        FindText("#"+last.Id);yield return 3;
        Press(Key.Enter);yield return 4;
        AssertUi(_sim.Selected==last&&_bodyScroll+Rows>=W.Bodies.Count,"lookup the last particle and reveal it in the object list");
        Evidence("large",new{count=W.Bodies.Count,steps=W.Steps,bytes=new FileInfo(path).Length,baseRms});
    }
}
