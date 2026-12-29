using Aether.Physics;
using Godot;
namespace Aether;

public partial class Main
{
    private void FindText(string q)
    {
        AssertUi(_modal=="find"&&_entry.Visible,"search input visible for "+q);
        _entry.Text=q;_entry.EmitSignal(LineEdit.SignalName.TextChanged,q);
    }
    private IEnumerable<int> ObserverTest()
    {
        Pause();Load(Presets.Make("haven",false));yield return 3;
        Press(Key.K,true);yield return 4;
        AssertUi(_results.Count>8,"keyboard opens tools and live body finder");
        Press(Key.Down);Press(Key.Up);Press(Key.Pagedown);yield return 2;
        AssertUi(_selectedResult==8&&_firstResult>0,"keyboard keeps highlighted rows in view");
        FindText("暂停");yield return 3;Still("01-quick");CheckLayout("quick finder");
        Press(Key.Enter);yield return 3;
        AssertUi(_modal=="timeline"&&_historyTab==3,"command opens the selected tool directly");
        Press(Key.Escape);yield return 3;Click("quickFind");yield return 3;
        FindText("#4");yield return 3;Click("result0");yield return 3;
        AssertUi(_modal==""&&View.Selected==4,"ID locates a body");
        Click("readings");yield return 3;Click("参照天体pick");yield return 3;
        FindText("云冕");yield return 3;Click("result0");yield return 3;
        AssertUi(_modal=="observe"&&_station==3&&_observed==4,"choose station by name without reordering the system");
        Click("观测对象pick");yield return 3;FindText("不存在的天体");yield return 3;
        Press(Key.Enter);yield return 2;AssertUi(_results.Count==0&&_modal=="find","no false matches");
        Press(Key.Escape);yield return 3;Still("02-pair");CheckLayout("observatory");
        Click("trackPair");yield return 3;Still("03-track");CheckLayout("observation confirmation");
        Click("commitPair");yield return 4;CrossStep(2300);yield return 5;
        AssertUi(_modal==""&&W.Watch==new OrbitPair(3,4)&&W.Orbit.Target==4&&W.Tracks.Count==5&&_sim.Branches.Count==0,
            "live inertial pair selected without a parallel branch");
        _toast="";yield return 4;Still("04-watching");CheckLayout("live observation");
        Click("pairCard");yield return 3;Click("readFrame");yield return 3;
        Click("frame3");yield return 3;Click("close");yield return 3;
        AssertUi(_q.RefIndex==2&&_q.Frame==3&&Math.Abs(_q.Basis.Point(W.Bodies[3].R).Y)<1e-11,
            "co-rotating axes follow the two requested IDs");
        Click("page2");yield return 4;Still("05-measurements");CheckLayout("analysis");
        Click("showPair");yield return 3;AssertUi(_observed==4&&_station==3,"analysis opens with the observed bodies");
        Click("readDone");yield return 3;
        Press(Key.C);yield return 3;Click("compareP0");yield return 3;Fill("1.994");yield return 3;
        Click("resetPowers");yield return 3;AssertUi(_powers[0]==2,"restore default exponents");
        Click("compareP2");yield return 3;Fill("2.0575");yield return 3;
        CheckLayout("comparison draft");Still("06-powers");
        Click("fourDifferent");yield return 4;
        AssertUi(_sim.Worlds[2].Law.P==2.0575&&_sim.Worlds[1].Law.P==2.001&&SharedPair&&SharedOrbitStart,
            "four user exponents and observer pair used for this comparison");
        Press(Key.I);yield return 3;Click("观测对象Right");yield return 3;Click("trackPair");yield return 3;
        Click("pairScope0");yield return 3;Click("commitPair");yield return 3;
        AssertUi(!SharedPair&&double.IsNaN(Difference(_sim.Worlds[1],true))&&CommonIndex()==-1,
            "different tracked pairs are not subtracted");
        Click("page2");yield return 3;
        foreach(int n in SelectPlot(10))yield return n;
        _toast="";yield return 3;Still("07-different");
        Click("showPair");yield return 3;Click("trackPair");yield return 3;Click("pairScope1");yield return 3;
        Click("commitPair");yield return 3;
        AssertUi(SharedPair&&SharedOrbitStart&&W.Watch==new OrbitPair(3,5),"new common interval selected for every group");
        Press(Key.C);yield return 3;Click("perturbBody");yield return 3;FindText("#2");yield return 2;
        Press(Key.Enter);yield return 3;Click("perturbVy");yield return 2;Click("delta");yield return 3;Fill("−0.0002");yield return 3;
        var before=W.Copy();Click("fourDelta");yield return 4;
        AssertUi(_sim.Worlds[3].Bodies[1].U==before.Bodies[1].U+V.J*(-.0002*3)&&_sim.Worlds[3].Bodies[4].U==before.Bodies[4].U&&
            _sim.Worlds.All(g=>g.SamePair(before)),"velocity perturbation may target a third body");
        CrossStep(560);yield return 4;
        Click("page2");yield return 3;foreach(int n in SelectPlot(10))yield return n;
        AssertUi(Difference(_sim.Worlds[3],true)>0&&_plotBuffers[3].Count>2,"shared observer shows the effect on another pair");
        _toast="";yield return 3;Still("08-delta");CheckLayout("common pair differences");
        Press(Key.L);yield return 3;Click("history3");yield return 3;Click("stopKind1");yield return 2;Click("stopTime");yield return 3;
        _sim.Speed=24;
        double until=W.Time+W.Dt*18.75;
        Fill(until.ToString("R",System.Globalization.CultureInfo.InvariantCulture));yield return 3;
        long step=W.Steps;Click("armStop");yield return 4;
        double end=_now+7;while(!_paused&&_now<end)yield return 1;
        AssertUi(_paused&&W.Steps==step+19&&W.Time>=until&&W.Time-W.Dt<until&&_sim.Worlds.All(g=>g.Time==W.Time),
            "time threshold stops the four groups on the first full step");
        _sim.Validate();
    }
}
