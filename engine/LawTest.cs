using Godot;
using Aether.Physics;
namespace Aether;

public partial class Main
{
    private IEnumerable<int> TypeField(string id,string value)
    {
        Click(id);yield return 3;Fill(value);yield return 3;
        if(_modal=="edit"||_error!="")throw new InvalidOperationException(id+" did not accept "+value+" "+_error);
    }
    private ForceProbe ProbeDraft()=>_rules.Probe(W.Bodies[_subject],W.Bodies[_source],_probeR,_probeV,_probeT);
    private IEnumerable<int> LawTest()
    {
        Load(Presets.Make("haven",false));Pause();yield return 3;
        var before=W.Copy();
        Click("inspector0");yield return 3;Click("fullLaw");yield return 4;
        for(int i=0;i<RuleSections.Length;i++){
            Click("ruleTab"+i);yield return 3;CheckLayout("laws "+i);Still("law-"+i);
        }
        Click("ruleTab0");yield return 3;
        foreach(int n in TypeField("lawRange","1.1"))yield return n;
        foreach(int n in TypeField("lawRepel","１"))yield return n;
        Click("goProbe");yield return 3;
        foreach(int n in TypeField("probeR","0.99"))yield return n;
        var near=ProbeDraft();Still("near");
        foreach(int n in TypeField("probeR","1"))yield return n;
        var far=ProbeDraft();
        Click("probeDouble");yield return 3;
        var cut=ProbeDraft();
        AssertUi(near.RadialForce<0&&far.RadialForce>0&&!cut.InRange&&cut.RadialForce==0,"relative orientation and range boundary");
        Click("lawDefault");yield return 3;
        AssertUi(ProbeDraft().RadialForce*4==far.RadialForce,"doubling unsoftened distance quarters the force");
        Click("ruleTab2");yield return 3;
        Click("expression");yield return 3;Fill("sin(r");yield return 3;
        AssertUi(_error.Contains("解析")&&_modal=="edit"&&W.Law.Formula=="","invalid syntax retains the draft editor");Still("syntax");
        Fill("1/(r-r)");yield return 3;Click("lawApply");yield return 4;
        AssertUi(_modal=="rules"&&_lawError.Contains("除数")&&W.Law.Formula=="","dry step rejects singular multiplier with an actionable reason");
        Still("domain-error");Same([W],[before],"failed application atomic");
        Click("testFormula");yield return 3;Still("probe-error");
        Click("ruleTab2");yield return 3;
        foreach(int n in TypeField("expression","1+0.1×cos(t)/(1+v²)+0.05*m2/(m1+m2)"))yield return n;
        AssertUi(_rules.UsesTime&&_rules.UsesSpeed&&!_rules.LegacyVelocity,"input notation normalized and compiled");
        Press(Key.F1);yield return 3;
        AssertUi(_modal=="help"&&_guideTopic==7&&_hits.All(h=>h.Name!="helpPresets"),"reference stays inside draft");
        foreach(int n in TypeField("searchTerm","m1"))yield return n;
        AssertUi(_filtered[0].Name.Contains("质量变量"),"search formula variable m1");Still("glossary-mass");
        Press(Key.Escape);yield return 3;
        AssertUi(_modal=="rules"&&_ruleTab==2&&_rules.Formula.Contains("0.1*cos(t)")&&W.Law.Formula=="","return from manual keeps unapplied formula");
        Still("formula");Click("ruleTab3");yield return 3;
        foreach(int n in TypeField("domain","2"))yield return n;
        var r=FindButton("drawCurve").R;
        Vector2 At(int i,double k)=>r.Position+new Vector2(r.Size.X*i/128,r.Size.Y*(float)((2-k)/4));
        Pointer(At(32,1),true);Pointer(At(64,.25));Pointer(At(96,1));Pointer(At(96,1),false);yield return 4;
        var samples=(double[])_rules.Curve.Clone();
        AssertUi(samples.Length==129&&samples.Select((v,i)=>Math.Abs(v-(1-.75*Math.Max(0,1-Math.Abs(i-64)/32d)))).Max()<.00001,"one stroke bridges skipped pointer samples in both segments");
        Pointer(At(0,-1),true);Pointer(At(0,-1),false);yield return 3;
        AssertUi(Math.Abs(_rules.Curve[0]+1)<.00001&&_rules.Curve[16]==1,"independent strokes stay separate");
        Press(Key.Z,true);yield return 2;
        AssertUi(_rules.Curve.SequenceEqual(samples),"undo one stroke");
        Press(Key.Y,true);yield return 2;
        AssertUi(_rules.Curve[0]<0,"redo one stroke");
        Click("undoCurve");yield return 2;
        foreach(int n in TypeField("nodeIndex","64"))yield return n;
        foreach(int n in TypeField("nodeValue","0.5"))yield return n;
        foreach(int n in TypeField("nodeIndex","65"))yield return n;
        foreach(int n in TypeField("nodeValue","1"))yield return n;
        Click("saveNodes");yield return 3;
        var csv=File.ReadAllLines(_curveFile);
        File.Copy(_curveFile,Path.Combine(_outputDir,"samples.csv"));
        bool matches=csv.Length==130;
        for(int i=0;i<129;i++){
            var cells=csv[i+1].Split(',');
            matches&=int.Parse(cells[0])==i&&double.Parse(cells[1])==i/64d&&double.Parse(cells[2])==_rules.Curve[i]&&
              (i==128?cells[3]==""&&cells[4]=="":double.Parse(cells[3])==(i+.5)/64&&double.Parse(cells[4])==.5*(_rules.Curve[i]+_rules.Curve[i+1]));
        }
        AssertUi(matches,"129 exported samples and 128 midpoints match the drawn nodes");
        AssertUi(csv[1].Split(',')[11]=="undefined"&&csv[1].Split(',')[9]==""&&
            csv.Skip(2).Select((row,i)=>double.Parse(row.Split(',')[9])==
              _rules.Probe(W.Bodies[_subject],W.Bodies[_source],(i+1)/64d,_probeV,_probeT).RadialForce).All(x=>x),
            "CSV includes signed physical forces and a labelled blank at a singularity");
        Still("drawn");Click("probeNode");yield return 3;
        foreach(int n in TypeField("probeR","1.0078125"))yield return n;
        AssertUi(ProbeDraft().Curve==.75,"editor and physical probe share midpoint");
        Still("probe");Click("ruleTab4");yield return 3;
        foreach(int n in TypeField("lawWave","0.125"))yield return n;
        foreach(int n in TypeField("lawPeriod","4"))yield return n;
        foreach(int n in TypeField("lawDrag","0.06"))yield return n;
        foreach(int n in TypeField("lawForce0","0.03"))yield return n;
        Click("extraPage");yield return 3;
        Click("signed");yield return 2;Click("pair2");yield return 3;
        int first=W.Bodies[_subject].Id,second=W.Bodies[_source].Id;
        foreach(int n in TypeField("extra2","−0.01"))yield return n;
        AssertUi(_rules.PairOverride(second,first)==-1&&_rules.Extra(first).Z==-.01,"ID-linked pair and 3D thrust");
        Still("pairs");Click("ruleTargetRight");yield return 3;
        Click("nextExtra");yield return 3;
        AssertUi(W.Bodies[_subject].Id==first,"jump to assigned acceleration");
        Click("nextPair");yield return 3;Click("pair3");yield return 2;Click("testPair");yield return 3;
        AssertUi(ProbeDraft() is {PairSign:0,RadialForce:0,Expression:null},"masked pair skips user formula");
        Click("ruleTab5");yield return 3;Click("pair1");yield return 3;
        Click("testPair");yield return 3;
        foreach(int n in TypeField("probeT","1"))yield return n;
        AssertUi(ProbeDraft().EffectiveG==1.125,"modulation preview is evaluated at probe time");
        Click("lawApply");yield return 4;
        AssertUi(_modal==""&&W.Law.Pairs.Length==1&&W.Law.UsesSpeed&&W.Law.Extras.Length==1&&W.Law.Drag==.06&&W.Law.Curve[64]==.5,"compound draft applied once");
        CrossStep(80);yield return 4;
        Press(Key.I);yield return 3;Click("read1");yield return 3;Still("forces");
        Click("read5");yield return 3;CheckLayout("mixed power");Still("budget-na");
        AssertUi(!W.HasEnergy&&W.Balance()==null,"no implied potential for an arbitrary formula");
        Click("readDone");yield return 3;
        Press(Key.Z,true);yield return 4;
        Same([W],[before],"undo compound edit");
        AssertUi(W.Law.Standard&&W.Law.Formula==""&&W.Law.Pairs.Length==0,"all draft corrections undone");
        Load(Presets.Make("launch",true));yield return 4;
        Click("inspector0");yield return 3;Click("fullLaw");yield return 3;Click("ruleTab4");yield return 3;
        Click("ruleTab3");yield return 3;
        foreach(int n in TypeField("drawPower","0"))yield return n;
        foreach(int n in TypeField("nodeValue","−0.25"))yield return n;
        Click("probeNode");yield return 3;
        AssertUi(Math.Abs(ProbeDraft().RadialForce+.25*.9*.1)<1e-14,"constant baseline maps hand curve to signed force");
        Click("lawDefault");yield return 3;Click("ruleTab4");yield return 3;
        AssertUi(_hits.All(z=>z.Name!="lawForce2"),"planar field hides vertical component");
        foreach(int n in TypeField("lawForce0","0.04"))yield return n;
        foreach(int n in TypeField("lawDrag","0.06"))yield return n;
        Click("extraPage");yield return 3;
        AssertUi(_hits.All(z=>z.Name!="extra2"),"planar drive hides vertical component");
        foreach(int n in TypeField("extra1","0.01"))yield return n;
        Click("lawApply");yield return 4;CrossStep(512);yield return 4;
        Press(Key.I);yield return 3;Click("read5");yield return 4;Still("budget-active");
        var work=W.Balance()!.Value;
        AssertUi(work.Work!=0&&work.Dissipated>0&&Math.Abs(work.Residual)<1e-5,"mixed field and drag close the work balance");
        Evidence("law-ui",new{near,far,cut,work});
    }
}
