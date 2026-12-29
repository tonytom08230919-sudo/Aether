using Aether.Physics;
using Godot;
using System.Text.Json;

namespace Aether;

public partial class Main
{
    // Verification drives visible controls and waits for the real worker.
    private void CheckLayout(string name)
    {
        var bad=_hits.Where(h=>h.Name!="shade"&&(h.R.Position.X<-.1f||h.R.Position.Y<-.1f||
            h.R.End.X>_width+.1f||h.R.End.Y>_height+.1f)).Select(h=>h.Name).ToList();
        AssertUi(bad.Count==0,name+" visible controls inside viewport "+string.Join(",",bad));
    }
    private IEnumerable<int> GuideTest()
    {
        Pause();yield return 4;
        AssertUi(_welcome&&!File.Exists(WelcomeFile),"first-use card on a clean profile");
        Still("01-start");CheckLayout("welcome");
        Click("skipWelcome");yield return 4;
        AssertUi(!_welcome&&File.Exists(WelcomeFile)&&_modal=="","optional welcome dismissed and preference persisted");
        Press(Key.F1);yield return 4;Still("02-guide");
        Click("guideTab3");yield return 3;
        for(int n=0;n<4;n++){
            Click("route"+n);yield return 3;
            CheckLayout("practice "+n);Still("02-workshop"+n);Click("routeTerms");yield return 3;
            AssertUi(_guideTab==1&&_guideTopic==new[]{11,10,9,12}[n]&&_filtered.Length>0,"practice opens its related parameters "+n);
            Click("guideTab3");yield return 3;
        }
        Click("route1");yield return 3;Click("startRoute");yield return 3;
        AssertUi(_modal=="compute"&&_reviewPage==2,"scale route goes to solver explanations");
        Press(Key.Escape);yield return 3;Press(Key.F1);yield return 3;
        Click("lesson2");yield return 4;
        AssertUi(_guideTab==1&&Terms.Length==106&&Topics.Length==13&&_filtered.Length>0,"106 parameters and 13 guide categories");
        for(int topic=0;topic<Topics.Length;topic++){
            Click("topic"+topic);yield return 2;
            if(topic>=9){CheckLayout("guide "+topic);Still("topic-"+topic);}
            AssertUi(_filtered.Length>0&&_filtered.All(t=>t.Group==topic&&t.Meaning!=""&&t.Try!=""&&t.Unit!=""),
                "reference group "+Topics[topic]);
            if(_filtered.Length>8){
                Click("next");yield return 2;
                Click("term8");yield return 2;
                AssertUi(_termIndex==8,"reference pagination");
            }
        }
        Click("searchTerm");yield return 3;Fill("vX");yield return 4;
        AssertUi(_filtered.Length>0&&_filtered[0].Name.Contains("vX"),"lookup by velocity symbol");
        Still("03-search");CheckLayout("reference");
        Click("searchTerm");yield return 3;Fill("密度");yield return 4;
        AssertUi(_filtered[0].Name.Contains("密度"),"lookup by Chinese parameter");
        foreach(var (key,term) in new[]{("p","引力指数"),("P","调制幅度"),("r0","参考距离"),("G","引力常数"),
            ("θ","开角"),("四极矩","四极矩"),("增益","增益"),("向前曝光","向前曝光"),("空白题目","分享工程")}){
            Click("searchTerm");yield return 3;Fill(key);yield return 3;
            AssertUi(_filtered[0].Name.Contains(term),"search ranks notation "+key+" first");
        }
        Click("searchTerm");yield return 3;Fill("absentterm");yield return 3;
        AssertUi(_filtered.Length==0,"no fabricated match");
        Click("clearSearch");yield return 2;Click("guideTab2");yield return 4;Still("04-keys");
        Click("guideTab0");yield return 3;Click("lesson0");yield return 4;
        AssertUi(_lesson==Lesson.Orbit&&W.Planar&&W.Bodies.Count==0&&_paused,"guided blank planar canvas");
        Click("guideNext");yield return 5;Still("05-star");
        var center=_q.Middle;
        Pointer(center);Pointer(center,true);Pointer(center,false);yield return 4;
        AssertUi(W.Bodies.Count==1&&W.First!.Kind==Kind.Star&&W.First.R.Length<1e-8,"placed star by clicking the suggested marker");
        if(Size.X<=1000){Click("step");yield return 4;}
        Click("guideNext");yield return 4;
        var point=center+new Vector2((float)_q.Pixels,0);
        Pointer(point);yield return 4;Still("06-suggestion");
        AssertUi(_creating?.Kind==Kind.Ocean&&_preview?.Count>100&&W.Bodies.Count==1,"live trajectory with no commit");
        Click("guideAlt");yield return 3;
        AssertUi(_creating==null&&W.Bodies.Count==1,"cancelled planet returns to same lesson step");
        Click("guideNext");yield return 3;Click("guideNext");yield return 4;
        AssertUi(_creating==null&&W.Bodies.Count==2&&W.Orbit.Circular&&Math.Abs(W.Bodies[1].U.Y-Math.Sqrt(W.Bodies[0].Mass+W.Bodies[1].Mass))<1e-12,"one-click suggested circular orbit");
        Click("speed");yield return 3;Fill("8");yield return 4;
        if(Size.X<=1000)Press(Key.Space);else Click("guideNext");
        yield return 4;
        double started=_now;
        while(!_paused&&_now-started<15)yield return 1;
        AssertUi(_paused&&W.Orbit.Revolutions>=1&&W.Events.Any(e=>e.Kind=="公转"),"worker completed the first orbit");
        AssertUi(W.Events.Last(e=>e.Kind=="公转").Step==W.Steps,"automatically paused on the first completed revolution");
        yield return 4;Still("07-orbit");CheckLayout("orbit lesson");Click("guideNext");yield return 3;
        AssertUi(_lesson==Lesson.None&&W.Bodies.Count==2&&_sim.Now.BeforeEdits.Count==2,"leaving onboarding keeps work");
        var old=W.Copy();Click("inspector0");yield return 3;Still("08-law");
        AssertUi(_hits.All(h=>h.Name!="gravity"&&h.Name!="r0"),"specialist parameters collapsed by default");
        Click("lawMore");yield return 4;Still("09-more");CheckLayout("expanded physics");
        Click("gravity");yield return 4;Still("10-number");
        AssertUi(_editHelp.Contains("正值"),"numeric explanation includes physical meaning");
        _entry.Text="1.234";Press(Key.F1);yield return 4;Still("10-example");
        AssertUi(_tryHint&&_editTerm?.Try.Contains("增大 G")==true&&_entry.Text=="1.234"&&W.Law.G==1,
            "contextual advice does not overwrite draft or experiment");
        Click("tryHint");yield return 4;
        AssertUi(!_tryHint&&_entry.Text=="1.234","collapse suggestion without losing input");
        Click("cancel");yield return 4;
        Click("contacts");yield return 3;Click("contact3");yield return 4;
        AssertUi(_hits.Any(z=>z.Name=="bounce")&&_hits.All(z=>z.Name!="impactSeed"),"inelastic-only restitution option");
        Click("bounce");yield return 3;Fill("1.3");yield return 3;
        AssertUi(_modal=="edit"&&_error!=""&&W.Elasticity==.5,"invalid restitution rejected, scene unchanged");
        Fill("0.4");yield return 3;Click("contact5");yield return 4;Still("11-rules");
        AssertUi(_hits.Any(z=>z.Name=="impactSeed")&&_hits.All(z=>z.Name!="bounce"),"fragmentation-only seed");
        Click("lawCancel");yield return 4;
        Same([old],[W],"guide and cancelled controls leave orbit unchanged");
        Click("body2");yield return 3;Click("editSelected");yield return 3;Still("12-properties");
        Click("density");yield return 3;Fill((2*W.Bodies[1].Density).ToString("R"));yield return 4;
        AssertUi(Math.Abs(_draft.Mass-2*W.Bodies[1].Mass)<1e-18&&_draft.Radius==W.Bodies[1].Radius,"draft density recomputes mass at fixed radius");
        Click("property1");yield return 3;Still("13-position");
        AssertUi(FindButton("vel2").Click==null&&FindButton("pos2").Click==null,"planar height and vertical speed disabled");
        Click("property2");yield return 3;Still("14-spin");Click("cancelBody");yield return 4;
        Click("editSelected");yield return 3;Click("property3");yield return 3;
        Click("material5");yield return 3;Click("hue5");yield return 3;Click("rings");yield return 3;
        Still("15-appearance");CheckLayout("appearance");Click("applyBody");yield return 4;
        AssertUi(_sim.Selected is {Kind:Kind.Ocean,Look:Kind.Ice,Color:"b794ff",Rings:true}&&
            W.Orbit.Revolutions>=1&&old.Tracks[1].Points.SequenceEqual(W.Tracks[1].Points),
            "appearance changed independently of kind, physics and accumulated orbit");
        Press(Key.F1);yield return 3;Click("lesson0");yield return 3;
        while(_fileWork!=null)yield return 1;
        AssertUi(Directory.GetFiles(Saves,"*.aether").Length==1&&W.Bodies.Count==0,
            "new practice automatically preserves edited project");
        var saved=ProjectFile.Read(Directory.GetFiles(Saves,"*.aether").Single());
        AssertUi(saved.Main.Orbit.Revolutions>=1&&saved.Selected?.Look==Kind.Ice&&saved.Main.Bodies.Count==2,
            "autosaved exercise can be opened with all observations");
    }
}
