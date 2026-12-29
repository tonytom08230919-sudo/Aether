using Aether.Physics;
using Godot;
namespace Aether;

public partial class Main
{
    private IEnumerable<int> BuilderTest()
    {
        Pause();yield return 3;
        Click("new");yield return 3;Click("lib3");yield return 3;
        foreach(int i in new[]{1,2,0}){
            Click("shelf"+i);yield return 3;
            AssertUi(Shelves[i].All(key=>_hits.Any(z=>z.Name=="preset_"+key)),"all templates reachable on shelf "+i);
        }
        Click("preset_blank");yield return 4;Click("compose");yield return 5;
        AssertUi(_arranged is {CreatesPrimary:true,Members.Length:5}&&W.Bodies.Count==0&&_hits.All(z=>z.Name!="inner"),
            "composition opens with a preview and hidden advanced options");
        Still("01-planets");CheckLayout("composition");
        var first=_arranged!.Members[0].R;
        Click("shuffle");yield return 3;
        AssertUi(first!=_arranged!.Members[0].R&&W.Bodies.Count==0,"random arrangement remains a pure preview");
        Click("arrangementSeed");yield return 3;Fill("42");yield return 4;
        AssertUi(first==_arranged!.Members[0].R&&W.NextId==1,"seeded preview exactly restored");
        Click("formation0");yield return 3;Click("memberCount");yield return 3;Fill("1.5");yield return 3;
        AssertUi(_modal=="edit"&&_error!=""&&_recipe.Count==1,"reject non-integral number of companions");
        Fill("2");yield return 4;Click("arrangeMore");yield return 3;Still("02-triple");
        Click("outer");yield return 3;Fill("1");yield return 4;
        AssertUi(_arranged==null&&_arrangeError!=""&&_hits.All(z=>z.Name!="applyFormation")&&W.Bodies.Count==0,
            "invalid multi-star layout cannot be applied");
        Still("03-invalid");Click("outer");yield return 3;Fill("4.4");yield return 4;
        Click("applyFormation");yield return 5;
        AssertUi(_paused&&W.SourceCount==3&&W.Bodies.All(b=>b.Kind==Kind.Star)&&W.Measure().Drift.Length<1e-13,"triple at rest in barycentric frame");
        Press(Key.Space);yield return 9;Press(Key.Space);yield return 5;_toast="";yield return 4;Still("04-triple");
        Click("body1");yield return 3;Click("add");yield return 3;Click("composeHere");yield return 3;
        Click("formation3");yield return 3;Click("arrangeMore");yield return 4;Still("05-belt");
        CheckLayout("advanced belt");
        Click("passiveBelt");yield return 4;
        AssertUi(!_recipe.Passive&&_arranged?.Members.All(b=>b.Mode==Gravity.Mutual)==true,"preview self-gravitating belt");
        Click("passiveBelt");yield return 3;
        var before=W.Copy();Click("applyFormation");yield return 4;_toast="";yield return 4;
        AssertUi(W.Bodies.Count==131&&W.SourceCount==3&&W.Bodies[3] is {Kind:Kind.Asteroid,Mode:Gravity.Passive},
            "combined passive belt and triple");
        AssertUi(before.Bodies.Zip(W.Bodies,(a,b)=>a.R==b.R&&a.U==b.U).All(v=>v),"original positions and velocities unchanged by passive belt");
        Click("findBody");yield return 3;Fill("#120");yield return 4;
        AssertUi(View.Selected==120&&_hits.Any(z=>z.Name=="body120"),"large-scene search and list navigation");
        Still("06-search");
        Press(Key.Z,true);yield return 4;
        AssertUi(W.Bodies.Count==3&&_sim.Reviewing&&_sim.Branches.Count==0&&HistoryWorld.Bodies.Count==131,
            "one edit undoes entire composition without losing combined scene");
        Load(Presets.Make("haven"));yield return 4;Click("body3");yield return 3;Click("compose");yield return 4;
        AssertUi(_recipe.Type==Formation.Satellites&&_arranged?.SourceId==3,"default moons around selected gas planet");
        Click("applyFormation");yield return 4;
        AssertUi(W.Bodies.Count==8&&W.Bodies.Skip(5).All(b=>b.Kind==Kind.Moon)&&View.Selected==3,"three moons attached");
        var host=W.Bodies[2];
        AssertUi(View.Follow==3&&W.Bodies.Skip(5).All(b=>(b.R-host.R).Length>host.Radius*host.Size*2.55),
            "visual size leaves room for satellites without modifying physical radii");
        _toast="";yield return 4;Still("07-moons");

        Load(Presets.Make("impact",true));yield return 4;
        Click("inspector0");yield return 3;Click("contacts");yield return 3;Click("contact5");yield return 3;
        Click("impactSeed");yield return 3;Fill("3681");yield return 3;Click("lawApply");yield return 4;
        AssertUi(W.Contact==Contact.Fragment&&W.Seed==3681,"fragment rule and seed apply through physics panel");
        CrossStep(920);yield return 5;_toast="";yield return 4;
        var outcome=W.Events.Single(e=>e.Kind=="破碎");
        AssertUi(W.Bodies.Count==7&&outcome.Impact is {Products.Length:6,Seed:3681},"seeded six-piece fragmentation");
        Still("08-fragments");Click("lastEvent");yield return 4;Still("09-budget");
        Click("eventAfter");yield return 4;
        AssertUi(W.Bodies.Count==7&&W.Time==outcome.After,"open post-impact state directly");
    }
}
