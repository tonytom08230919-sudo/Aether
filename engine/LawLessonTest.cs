using Godot;
using Aether.Physics;
namespace Aether;
public partial class Main
{
    private IEnumerable<int> LawLessonTest()
    {
        Pause();Press(Key.F1);yield return 3;Click("lawBook");yield return 4;
        var records=new List<object>();
        foreach(var c in Exercises){
            Click("class_"+c.Id);yield return 3;
            var start=_now;
            while(_diagram is{IsCompleted:false}&&_now-start<15)yield return 1;
            yield return 4;
            AssertUi(_diagram is {IsCompletedSuccessfully:true}&&_card==c,"paired preview "+c.Id);
            Still("book-"+c.Id);CheckLayout(c.Id+" explanation");
            foreach(int n in CheckReadingGuide(c,true))yield return n;
            Click("startClass");yield return 3;while(_modal=="busy")yield return 2;
            yield return 4;
            AssertUi(GuideActive&&_sim.Active==1&&PendingLab?.Id==c.Id&&W.Steps==0&&_paused,"pending B only "+c.Id);
            var reference=_sim.Worlds[0].Copy();Still("prepare-"+c.Id);
            Press(Key.Space);yield return 4;
            AssertUi(_modal=="rules"&&_ruleTab==c.Tab&&W.Time==0,"space opens setup before first step "+c.Id);
            Click("lawApply");yield return 3;
            AssertUi(_modal=="rules"&&_lawError!=""&&W.Steps==0&&_sim.Lab is {Ready:false},"incomplete exercise cannot start "+c.Id);
            Click("labExample");yield return 3;
            AssertUi(Laboratory.CheckSetup(_sim,_rules)==null,"one click example "+c.Id);
            Still("example-"+c.Id);Click("lawCancel");yield return 3;
            AssertUi(W.Law.Standard&&W.Law.P==2&&W.Law.Drag==0&&W.Steps==0,"cancel leaves baseline "+c.Id);
            Click("runClass");yield return 3;
            switch(c.Id){
                case "formula":
                    Click("newtonFormula");yield return 3;
                    AssertUi(_rules.P==0&&_rules.Formula=="(r0/r)^2","baseline preset resets exponent");
                    Click("testFormula");yield return 3;Click("probeDouble");yield return 3;
                    var same=ProbeDraft();
                    AssertUi(Math.Abs(same.RadialForce-reference.Law.Probe(reference.Bodies[1],reference.Bodies[0],2,1,0).RadialForce)<1e-14,"probe agrees with inverse square");
                    break;
                case "brush":
                    var r=FindButton("drawCurve").R;
                    Vector2 At(int i,double k)=>r.Position+new Vector2(r.Size.X*i/128,r.Size.Y*(float)((2-k)/4));
                    Pointer(At(32,1),true);Pointer(At(64,.65));Pointer(At(96,1));Pointer(At(96,1),false);yield return 3;
                    foreach(int n in TypeField("nodeIndex","64"))yield return n;
                    foreach(int n in TypeField("nodeValue","0.65"))yield return n;
                    Click("probeNode");yield return 4;
                    AssertUi(ProbeDraft() is {Radius:1,Curve:.65},"manual brush verifies centre multiplier");
                    break;
                case "damping":
                    Click("lawDrag");yield return 3;_entry.Text="0.06";Press(Key.F1);yield return 4;
                    AssertUi(_tryHint&&_editTerm?.Meaning.Contains("机械能")==true&&_entry.Text=="0.06","in-place drag power help");
                    Still("damping-help");Click("apply");yield return 3;
                    break;
            }
            Still("setup-"+c.Id);
            Click("lawApply");yield return 4;
            Same([reference],[_sim.Worlds[0]],"A stays untouched "+c.Id);
            AssertUi(_modal==""&&_sim.Lab is {Ready:true}&&GuideActive&&W.Steps==0&&_paused,"guide survives setup "+c.Id);
            foreach(int n in WaitForLab())yield return n;
            var lab=_sim.Lab!;var point=lab.Samples[^1];
            AssertUi(c.Id switch{
                "formula"=>point.A<1e-10&&point.B<1e-10,
                "brush"=>point.B>.01&&lab.Samples[0].A==.65,
                _=>point.A<0&&point.B>0&&Math.Abs(point.C)<1e-6&&W.Balance()?.Change==point.A
            },"observation goal "+c.Id);
            Still("view-"+c.Id);
            records.Add(new{lab.Id,lab.Choice,W.Steps,W.Time,point});
            Click("runClass");yield return 4;Still("values-"+c.Id);CheckLayout(c.Id+" result");
            foreach(int n in CheckReadingGuide(c,false))yield return n;
            Click("readoutCsv");yield return 3;
            AssertUi(File.ReadLines(_readoutPath).Count()==lab.Samples.Count+1,"law CSV "+c.Id);
            File.Copy(_readoutPath,Path.Combine(_outputDir,c.Id+".csv"));
            if(c.Id!="damping"){
                Click("changeChoice");yield return 4;
            }else{
                Click("returnClass");yield return 3;
                Press(Key.I);yield return 3;Click("read5");yield return 3;Still("damping-budget");
                Click("readDone");yield return 3;Click("runClass");yield return 3;
                Click("classSave");yield return 3;Fill("耗散与收支");yield return 3;
                while(_fileWork!=null)yield return 2;
                yield return 3;
                var file=Directory.GetFiles(Saves,"耗散与收支*.aether").Single();
                File.Copy(file,Path.Combine(_outputDir,"accepted.aether"));
                var opened=ProjectFile.Read(file);
                AssertUi(opened.Lab!.Samples.SequenceEqual(lab.Samples)&&opened.Main.Balance()==W.Balance(),"lesson observations and budget saved");
            }
        }
        Evidence("lawlessons",records);
    }
    private IEnumerable<int> RestoreLawTest()
    {
        Pause();yield return 5;
        if(_sim.Lab is {Id:"damping"} lab){
            AssertUi(lab.Ready&&GuideActive&&W.Steps==lab.Target&&_sim.Active==1,"fresh app restores B and teaching panel");
            Click("runClass");yield return 3;Still("results");
            var point=lab.Samples[^1];
            AssertUi(_modal=="results"&&W.Balance()?.Dissipated==point.B&&point.A<0&&Math.Abs(point.C)<1e-6,"stored points agree with recomputed work");
            Click("returnClass");yield return 3;Click("leaveClass");yield return 3;
        }else{
            AssertUi(_sim.Scenario=="force-comparison"&&_sim.Four&&W.Steps==4096&&W.Time==4&&_sim.Active==3,"four laws open in a fresh application");
            AssertUi(_sim.Worlds[0].Law.Standard&&_sim.Worlds[1].Law.Formula=="(r0/r)^2"&&_sim.Worlds[2].Law.Curve.Length==129&&W.Law.Drag==.06,
                "bundled file contains Newton, expression, hand curve and drag");
            Still("comparison");
        }
        Press(Key.I);yield return 3;Click("read5");yield return 4;
        var z=W.Balance()!.Value;
        AssertUi(z.Dissipated>0&&z.Change<0&&Math.Abs(z.Residual)<1e-6&&!W.HasEnergy,"correct work in a fresh process");
        Still("budget");Click("readDone");yield return 3;
        var replay=_sim.Worlds.Select(g=>g.Copy()).ToArray();
        Timeline.Advance(replay);Press(Key.Period);yield return 5;
        Same(_sim.Worlds,replay,"restart advances all laws together");
        AssertUi(replay[^1].Balance()==W.Balance()&&W.Balance()!.Value.Dissipated>z.Dissipated,"work accumulates on resumed step");
    }
}
