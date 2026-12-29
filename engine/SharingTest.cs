using Aether.Physics;
using Godot;
namespace Aether;

public partial class Main
{
    private IEnumerable<int> EnterLaunch(string y)
    {
        Click("goalQuick");yield return 3;Click("vel1");yield return 3;Fill(y);yield return 3;
        Click("applyBody");yield return 4;
    }
    private IEnumerable<int> RunUntilClosed(double speed=2)
    {
        _sim.Speed=speed;Press(Key.Space);yield return 2;
        double start=_now;
        while(!_paused&&_now-start<12)yield return 1;
        AssertUi(_paused&&_sim.Challenge?.EndStep==W.Steps,"worker paused at the exact terminal step");
        _toast="";yield return 4;
    }
    private IEnumerable<int> SharingTest()
    {
        Pause();yield return 4;
        Press(Key.F1);yield return 3;Click("helpPuzzles");yield return 4;CheckLayout("puzzles");Still("01-puzzles");
        Click("puzzle2");yield return 2;Click("showClue");yield return 2;Click("openPuzzle");yield return 3;
        while(_modal=="busy")yield return 1;
        yield return 4;CheckLayout("on-screen trial");Still("02-region");
        AssertUi(_sim.Challenge is {Type:4,Limit:2,Tries:0}&&W.Time==0,"start a region puzzle from F1");
        foreach(int frame in EnterLaunch(".91"))yield return frame;
        foreach(int frame in RunUntilClosed(4))yield return frame;
        AssertUi(_sim.Challenge is {Won:false,Closed:true,Tries:1},"failed attempt preserved at the deadline");
        Click("goalRetry");yield return 4;
        AssertUi(_sim.Challenge!.Tries==0&&W.Steps==0&&_sim.Branches[0].Trial!.Tries==1,"retry starts before even a same-step launch");
        foreach(int frame in EnterLaunch(".9954451150103322"))yield return frame;
        foreach(int frame in RunUntilClosed(4))yield return frame;
        AssertUi(_sim.Challenge!.Won&&W.Steps==2217,"region reached by a real velocity edit");
        var control=W.Copy();
        Still("03-arrival");
        Click("viewGoal");yield return 4;CheckLayout("solutions");Still("04-compare");
        Click("overlay0");yield return 4;
        AssertUi(_modal=="trialPaths"&&_matches.Count>100&&_matches[^1].Time<=W.Time,"overlay joins on common simulation samples");
        Click("axisView1");yield return 3;Click("axisView0");yield return 3;
        Click("pathTime");yield return 3;
        AssertUi(Math.Abs(_matchIndex*2-_matches.Count)<=2,"interactive common time cursor");
        CheckLayout("path overlay");Still("04b-paths");
        Click("backToAttempts");yield return 3;
        Click("inspectTrial0");yield return 3;
        AssertUi(!_sim.Challenge!.Won&&_goalPage==2,"compare both outcomes of the same question");
        Click("compareGoals");yield return 3;Click("inspectTrial0");yield return 4;
        AssertUi(_sim.Challenge!.Won,"restore winning attempt");
        Still("05-moves");
        Click("shareQuestion");yield return 3;while(_modal=="busy")yield return 1;
        var q=ProjectFile.Read(_lastShared);
        AssertUi(q.Main.Time==0&&q.Challenge is {Won:false,Tries:0}&&q.Branches.Count==0&&q.Main.Events.Count==0&&q.Now.BeforeEdits.Count==0,"question has no solution, later branches or scores");
        File.Copy(_lastShared,Path.Combine(_outputDir,"question.aether"),true);
        yield return 3;Click("replayGoal");yield return 2;
        while(_modal=="busy")yield return 1;
        yield return 4;Same([control],[W],"reconstructed trajectory, events and state match the first win");
        AssertUi(_sim.Branches.Count==2&&_sim.Challenge!.Won,"new replay branch kept alongside the original and the failed attempt");
        Click("save");yield return 3;Fill("穿过光环 解法");yield return 2;
        while(_modal=="busy")yield return 1;
        yield return 3;Click("open");yield return 3;CheckLayout("shelf");Still("06-shelf");
        Click("shelfTab4");yield return 3;Click("starFile0");yield return 2;Click("shelfTab1");yield return 3;
        AssertUi(_fileList.Length==1&&_shelfItems[_fileList[0]].Card is {Category:"challenge",Solved:true,Timelines:3},"starred challenge indexed from embedded card");
        var first=_fileList[0];var bytes=File.ReadAllBytes(first);
        Click("copyFile0");yield return 3;Fill("独立版本");yield return 3;
        while(_modal=="busy")yield return 1;
        yield return 3;Click("shelfSearch");yield return 3;Fill("独立");yield return 3;
        var clone=_fileList.Single();
        AssertUi(clone!=first&&ProjectFile.Read(clone).Title=="独立版本"&&File.ReadAllBytes(first).SequenceEqual(bytes)&&_sim.Title=="穿过光环 解法","copy and search without rewriting source or live title");
        Click("clearShelf");yield return 2;Click("exportProject");yield return 2;
        while(_modal=="busy")yield return 1;
        File.Copy(_lastShared,Path.Combine(_outputDir,"accepted.aether"),true);
        var portable=ProjectFile.Read(_lastShared);
        Same([control],[portable.Main],"complete share includes full solution");
        yield return 3;Click("close");yield return 3;
        Click("open");yield return 3;Click("shelfTab1");yield return 2;
        AssertUi(_fileList.Single()==first,"stars retained after a fresh shelf scan");
        Click("close");yield return 3;
        Press(Key.F4);yield return 3;Click("goalTab0");yield return 3;Click("puzzle1");yield return 3;
        Click("openPuzzle");yield return 3;while(_modal=="busy")yield return 1;
        yield return 3;Click("goalQuick");yield return 3;Fill("2.01");yield return 3;
        foreach(int f in RunUntilClosed(6))yield return f;
        AssertUi(_sim.Challenge is {Won:true,Allowed:2,Tries:1}&&W.Steps==3496,"change only p and measure next apsidal rotation");
        Load(Presets.Puzzle(0));yield return 4;
        Press(Key.Period);yield return 3;
        AssertUi(_sim.Challenge is {Closed:true,Won:false,EndStep:1,Tries:0},"missed launch shows retry immediately");
        Click("goalRetry");yield return 4;
        AssertUi(W.Steps==0&&_sim.Challenge is {Closed:false,Tries:0},"return to the starting velocity");
        Click("inspector0");yield return 3;Click("power");yield return 3;Fill("2.01");yield return 3;
        AssertUi(_modal=="edit"&&_error!=""&&W.Law.P==2&&_sim.Challenge!.Tries==0,"forbidden power rejected with actionable feedback");
        Press(Key.Escape);yield return 3;
        foreach(int f in EnterLaunch(".9954451150103322"))yield return f;
        foreach(int f in RunUntilClosed())yield return f;
        AssertUi(_sim.Challenge!.Won&&W.Steps==512,"initial velocity only");
        Press(Key.F4);yield return 3;Click("goalTab1");yield return 3;Click("goal4");yield return 3;
        CheckLayout("custom rule");Still("07-create");
        Click("goalName");yield return 3;Fill("我设计的距离挑战");yield return 3;
        Click("goal2");yield return 3;Click("goalValue");yield return 3;Fill("1");yield return 3;
        Click("goalTolerance");yield return 3;Fill("0.5");yield return 3;
        Click("mustAct");yield return 3;Click("restrict0");yield return 3;Click("applyGoal");yield return 3;
        AssertUi(_sim.Challenge is {Type:2,Allowed:0,RequireMove:false,Started:1}&&_sim.Branches[^1].Trial!.Won,"create custom target from the current moment");
        foreach(int f in RunUntilClosed())yield return f;
        AssertUi(_sim.Challenge!.Won&&_sim.Challenge.Tries==0&&W.Time==2,"custom waiting interval measured from its own start");
    }
    private IEnumerable<int> RestoreChallenge()
    {
        Pause();_toast="";yield return 5;
        var solved=W.Copy();int archived=_sim.Branches.Count;
        AssertUi(_sim.Challenge is {Type:4,Won:true,Tries:1}&&_sim.Branches.Any(b=>b.Trial is {Won:false,Closed:true})&&
            W.Steps==2217,"independent process opened the portable challenge with both outcomes");
        Still("01-reopened");
        var expected=solved.Copy();for(int i=0;i<72;i++)expected.Step();
        CrossStep(72);yield return 3;Same([expected],[W],"continued exactly after loading");
        Press(Key.F4);yield return 3;Click("replayGoal");yield return 3;
        while(_modal=="busy")yield return 1;
        yield return 4;Same([solved],[W],"new process reproduces the first hit from origin and journal");
        Press(Key.L);yield return 3;Click("timeInput");yield return 3;Fill("1");yield return 3;
        while(Seeking)yield return 1;
        AssertUi(_sim.Reviewing&&_sim.Branches.Count==archived+1&&History.Trial!.Won,"jump before the goal without a fork");
        Click("doBranch");yield return 4;
        AssertUi(W.Time==1&&_sim.Challenge is {Won:false,Tries:1,BestStep:-1},"past branch lost future success but kept the launch");
        foreach(int f in RunUntilClosed(4))yield return f;
        Same([solved],[W],"rewinding and running again resolves the same arrival");
        Press(Key.F4);yield return 3;Click("goalTab1");yield return 3;Click("goalName");yield return 3;Fill("缩小目标区");yield return 3;
        Click("goalTolerance");yield return 3;Fill("0.02");yield return 3;Click("applyGoal");yield return 4;
        AssertUi(_sim.Challenge is {Name:"缩小目标区",Won:false,Tolerance:.02,Tries:0}&&_sim.Branches[^1].Trial!.Won,
            "target edited on a separate trial with original retained");
        Click("save");yield return 3;Fill("独立路径 验证");yield return 3;
        while(_modal=="busy")yield return 1;
        var again=ProjectFile.Read(Directory.GetFiles(Saves,"独立路径*.aether").Single());
        AssertUi(again.Challenge is {Name:"缩小目标区",Tolerance:.02}&&again.Branches.Count==archived+3&&
            again.Branches[0].Trial is {Won:false,Closed:true}&&again.Branches.Skip(archived).All(t=>t.Trial is {Won:true,EndStep:2217})&&
            again.Branches[archived].Worlds[0].Steps==2289&&again.Branches[^1].Worlds[0].Steps==2217,
            "new version, continued branch and both successful replays persisted in isolated profile");
        Evidence("restore",new{time=solved.Time,step=solved.Steps,count=again.Branches.Count+1,goal=again.Challenge!.Tolerance});
    }
}
