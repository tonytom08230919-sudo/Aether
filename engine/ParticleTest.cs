using Godot;
using Aether.Physics;
namespace Aether;
public partial class Main
{
    private IEnumerable<int> ParticleTest()
    {
        Pause();Click("inspector0");yield return 3;Click("computation");yield return 3;
        AssertUi(_modal=="compute","open compute dialog");
        Click("members");yield return 3;Fill("768");yield return 3;
        Click("cseed");yield return 3;Fill("42");yield return 3;
        Click("cluster");yield return 1;
        while(_fileWork!=null)yield return 1;
        Pause();yield return 9;
        AssertUi(W.Bodies.Count==768&&W.Tree&&W.SourceCount==768&&_cosmos.Batched>735,"all cluster stars accounted for");
        Still("01-cluster");
        var start=W.Copy();
        Press(Key.K);yield return 3;Click("audit");yield return 1;
        while(_fileWork!=null)yield return 1;
        yield return 7;AssertUi(_audit is {Targets:768, RelativeRms:<.015},"audit matches reference");Still("02-audit");
        Same([W],[start],"measurement has no effect on experiment");
        Click("directSolve");yield return 4;
        AssertUi(!W.Tree&&W.HasEnergy,"change to direct");CrossStep(2);yield return 3;
        Press(Key.K);yield return 3;Click("opening");yield return 3;Fill("0.3");yield return 3;
        Click("treeSolve");yield return 4;
        AssertUi(W.Tree&&W.Opening==.3&&!W.HasEnergy,"return to tree at chosen tolerance");
        CrossStep(16);yield return 3;
        Press(Key.Key2);yield return 12;Still("03-cluster-plane");
        Load(Presets.Make("belt",false,43,10000));yield return 8;
        AssertUi(W.SourceCount==2&&_cosmos.Batched>9800,"test particles batched");
        Still("04-belt");CrossStep(4);yield return 6;
        var refSim=Presets.Make("belt",false,43,2);
        for(int n=0;n<4;n++)refSim.Advance();
        AssertUi(W.Bodies.Take(2).Zip(refSim.Main.Bodies,(a,b)=>a.U==b.U&&a.R==b.R).All(z=>z),"no back reaction");
        View.MathMode=true;View.Ortho=true;_dirty=true;yield return 6;
        AssertUi(_cosmos.Batched==_cosmos.Projected.Count,"technical point mode");Still("05-belt-math");
        Load(Presets.Make("haven"));yield return 5;
        AssertUi(_cosmos.Batched==0,"clear instances on scene change");
    }
}
