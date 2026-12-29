using Aether.Physics;
using System.Text.Json;
using System.IO.Compression;

internal static class ChallengeChecks
{
    private static void Need(bool ok,string message="challenge invariant")
    {
        if(!ok)throw new InvalidDataException(message);
    }
    private static void Reject(Action fn)
    {
        try{fn();}catch(Exception e) when(e is ArgumentException or SimulationFault or InvalidDataException or OperationCanceledException){return;}
        throw new InvalidDataException("invalid attempt was accepted");
    }
    private static void Go(Experiment e,int n){for(int i=0;i<n;i++)e.Advance();}
    private static void Finish(Experiment e)
    {
        for(int i=0;i<50000&&!e.Challenge!.Closed;i++)e.Advance();
        Need(e.Challenge!.Closed,"trial did not finish");
    }
    private static void Same(Experiment a,Experiment b)
    {
        Need(a.Main.Steps==b.Main.Steps&&a.Main.Time==b.Main.Time&&a.Main.Bodies.Count==b.Main.Bodies.Count);
        Need(JsonSerializer.Serialize(a.Main.Bodies)==JsonSerializer.Serialize(b.Main.Bodies),"body diff");
        Need(a.Challenge!.Won&&b.Challenge!.Won&&a.Challenge.EndTime==b.Challenge.EndTime&&a.Challenge.EndValue==b.Challenge.EndValue);
    }
    private static void Act(Experiment e,int k)
    {
        if(k==1)e.Edit(w=>w.Law.P=2.01,"改指数");
        else e.Edit(w=>w.Bodies[1].U=w.Bodies[0].U+new V(0,Math.Sqrt(1.2)),"改初速度");
    }
    public static void Register(Action<string,Action> test)
    {
        test("v3 global challenge keeps its outcome but cannot invent an origin, moves or a replay",()=>{
            const string path="artifacts/check-files/old-trial.aether";
            static void WriteV3(Experiment source)
            {
                source.Format=3;
                using var stream=File.Create(path);
                stream.Write("AETHER01\n"u8);
                using var zip=new GZipStream(stream,CompressionLevel.Fastest);
                JsonSerializer.Serialize(zip,source);
            }
            var old=Presets.Make("ellipse");Go(old,128);
            old.OldChallenge=new(){Name="旧版目标",Type=2,Won=true,Tries=2,Limit=3,Best=.001};
            WriteV3(old);var e=ProjectFile.Read(path);
            Need(e.Format==Experiment.CurrentFormat&&e.OldChallenge==null&&e.Challenge is {Legacy:true,Won:true,Tries:2,Best:.001,Origin:null,Moves.Count:0});
            ProjectFile.Save(path+".v4",e);var again=ProjectFile.Read(path+".v4");
            Reject(()=>again.Reproduce());Reject(()=>again.Question());
            Need(again.Challenge is {Legacy:true,Won:true}&&again.Main.Steps==128);
            WriteV3(Presets.Puzzle(2));Reject(()=>ProjectFile.Read(path));
            WriteV3(Presets.Cluster(64,42));Reject(()=>ProjectFile.Read(path));
        });
        test("release examples contain an unanswered puzzle, preserved attempts, a cluster and an editable long exposure",()=>{
            const string path="artifacts/evidence";
            Portability.PrepareStageFive(path);
            Need(Portability.VerifyStageFive(path,path),File.ReadAllText(path+"/studio.json"));
        });
        for(int j=0;j<3;j++){
            int k=j;
            test("challenge "+Presets.Puzzles[k].Title+" / new question, score, retry, reproduce, save, load",()=>{
                var e=Presets.Puzzle(k);var q=e.Challenge!;Need(q.Tries==0&&e.Branches.Count==0);
                Act(e,k);Need(q.Tries==1);Finish(e);
                Console.WriteLine($"    score {q.EndValue:G12} best gap {q.Best:G8} at step {q.EndStep}");
                Need(q.Won&&q.EndTime==e.Main.Time,"winning sample "+q.Status(e.Main));
                var blank=e.Question();
                Need(blank.Main.Steps==0&&blank.Challenge!.Tries==0&&!blank.Challenge.Won&&blank.Main.Events.Count==0&&
                    blank.Now.Frames.Count==1&&blank.Now.BeforeEdits.Count==0&&blank.Main.Bodies[1].U==q.Origin!.Bodies[1].U);
                var file="artifacts/evidence/挑战 "+k+".aether";
                ProjectFile.Save(file,e);
                var copy=ProjectFile.Read(file);
                Same(e,copy);Same(e,copy.Reproduce());Reject(()=>copy.Reproduce(new CancellationToken(true)));
                Go(copy,16);var after=copy.Main.Time;
                var replay=copy.Reproduce();Same(e,replay);Need(copy.Main.Time==after);
                copy.AdoptReplay(replay);copy.RetryChallenge();
                Need(copy.Challenge!.Tries==0&&!copy.Challenge.Won&&copy.Main.Time==0&&copy.Branches.Count==2);
                copy.SwitchTimeline(0);Need(copy.Challenge!.Won&&copy.Main.Time==after);
                copy.EndChallenge();Need(copy.Challenge==null&&copy.Branches[^1].Trial!.Won);copy.Validate();
            });
        }
        test("constraints follow actual changes, never captions, including the step and body editor",()=>{
            var e=Presets.Puzzle(0);var c=e.Challenge!;
            var w=e.Main;
            Reject(()=>e.Edit(g=>g.Bodies[0].U=default,"调整次星速度"));
            Reject(()=>e.Edit(g=>{g.Bodies[1].U+=V.J*.02;g.Bodies[0].Mass=4;},"调整次星速度"));
            Reject(()=>e.Edit(g=>g.Bodies[1].U=g.Bodies[1].U,"调整次星速度"));
            Reject(()=>e.Edit(g=>{g.Bodies[1].U+=V.J;g.Law.Drag=.1;},"调整次星速度"));
            Reject(()=>e.Edit(g=>g.Bodies.RemoveAt(0),"删除"));
            Reject(()=>e.ChangeStep(w.Dt/2));
            var body=w.Bodies[1].Copy();body.Spin=12;
            Reject(()=>e.UpdateBody(body,"修改自转"));
            Need(c.Tries==0&&w==e.Main&&e.Now.BeforeEdits.Count==0&&w.Events.Count==0);
            e.Advance();Need(c.Closed&&!c.Won&&c.EndStep==1&&c.Tries==0);Reject(()=>Act(e,0));e.RetryChallenge();
            Act(e,0);Reject(()=>e.Edit(g=>g.Bodies[1].U+=V.J,"再改一次"));
            var p=Presets.Puzzle(1);
            Reject(()=>p.Edit(g=>{g.Law.P=2.01;g.Law.Formula="1";},"p = 2.01"));
            Reject(()=>p.Edit(g=>{g.Law.P=2.01;g.Bodies[1].R+=V.I;},"p = 2.01"));
            p.Edit(g=>g.Law.P=2.01,"一个与指数无关的名字");Need(p.Challenge!.Tries==1);
        });
        test("branching at a timestamp or on either side of co-timed edits retains exactly the causal prefix",()=>{
            var e=Presets.Puzzle(2);
            Go(e,8);
            e.Edit(g=>g.Bodies[1].U+=V.J*.05,"甲");
            e.Edit(g=>g.Bodies[1].U+=V.J*.04,"乙");
            var events=e.Main.Events.Where(t=>t.EditEvent).ToArray();
            Go(e,150);var now=e.Main.Time;
            e.BranchOn(0,events[0],false);Need(e.Challenge!.Tries==1);
            e.SwitchTimeline(0);
            e.BranchOn(0,events[0],true);Need(e.Challenge!.Tries==0);
            e.SwitchTimeline(1);
            e.BranchBeforeEdit();Need(e.Challenge!.Tries==1);
            e.SwitchTimeline(2);e.BranchAt(0,"初态");Need(e.Challenge!.Tries==0);
            e.SwitchTimeline(3);Need(e.Main.Time==now&&e.Challenge!.Tries==2);
            e.BranchAt(.1,"回放");Need(e.Challenge!.Tries==2);e.Validate();
        });
        test("discarded future cannot win, even when undoing a launch at the origin",()=>{
            var e=Presets.Puzzle(0);Act(e,0);Finish(e);
            e.BranchAt(.5,"提前");Need(e.Challenge is {Won:false,Tries:1,BestStep:-1});
            Finish(e);Need(e.Challenge!.Won);e.SwitchTimeline(0);e.UndoEdit();
            Need(e.Challenge!.Tries==0&&e.Main.Time==0&&!e.Challenge.Won);
            Reject(()=>Act(e,0));Need(e.Reviewing&&e.Recording.Trial!.Won);
            e.Revise(false,()=>Act(e,0));Finish(e);Same(e,e.Reproduce());e.Validate();
        });
        test("rewind restores prefix score and the terminal event, including after save and a second fork",()=>{
            var e=Presets.Puzzle(2);Act(e,2);
            Go(e,2193);
            var past=e.Challenge!;
            Need(past.BestStep==2193&&!past.Closed);
            var best=past.Best;
            Finish(e);Need(past.Won&&past.EndStep==2217&&past.Best<best);
            var reached=e.Main.Events.Last();
            Go(e,75);
            const string path="artifacts/check-files/attempt-score.aether";
            ProjectFile.Save(path,e);var copy=ProjectFile.Read(path);
            copy.BranchAt(past.EndTime,"达标时刻");
            Need(copy.Main.Events.Last()==reached&&copy.Challenge!.Won);
            copy.SwitchTimeline(0);copy.BranchAt(2193*copy.Main.Dt,"计算步之间");
            Need(copy.Challenge is {Won:false,BestStep:2193,Tries:1}&&copy.Challenge.Best==best);
            Go(copy,50);copy.BranchAt(2193*copy.Main.Dt,"上一次分支起点");
            Need(copy.Challenge is {Won:false,BestStep:2193}&&copy.Challenge.Best==best);
            Finish(copy);Same(copy,copy.Reproduce());copy.Validate();
            var checkpoint=copy.Now.Frames[0];
            copy.Now.Frames[0]=checkpoint with {Score=new TrialMinimum(2217,past.EndTime,past.Best)};
            Reject(copy.Validate);
        });
        test("free challenges store body and law deltas, not a winning state",()=>{
            var e=Presets.Make("launch");Go(e,37);
            e.BeginChallenge(new(){Name="自由",Type=2,Goal=1,Tolerance=.25,Until=.21,Deadline=1,Limit=3,RequireMove=true});
            var initial=e.Main.Steps;
            Go(e,10);e.Edit(g=>{g.Law.G=.999;g.Bodies[1].Mass=.101;g.Bodies[0].R+=new V(.001,.002,.003);},"调整质量和定律");
            e.Edit(g=>g.Add(new Body{Name="暂存",Mode=Gravity.Passive,R=V.K*5,U=V.J}),"加入");
            Go(e,7);e.Edit(g=>g.Bodies.RemoveAt(2),"移除");Finish(e);
            Need(e.Challenge is {Won:true,Tries:3}&&e.Challenge.Origin!.Steps==initial);
            string file="artifacts/evidence/自由挑战.aether";
            ProjectFile.Save(file,e);Same(e,ProjectFile.Read(file).Reproduce());
        });
        test("deadline, missing edit, invalid plane and time, and malformed solution histories",()=>{
            var e=Presets.Puzzle(2);Finish(e);Need(!e.Challenge!.Won&&e.Challenge.Tries==0);
            Reject(()=>e.Reproduce());
            Reject(()=>e.BeginChallenge(new(){Type=4,Center=V.K,Tolerance=.01}));
            Reject(()=>e.BeginChallenge(new(){Until=5,Deadline=3}));
            Reject(()=>e.BeginChallenge(new(){Until=1.0001,Deadline=1.0002}));
            Reject(()=>e.BeginChallenge(new(){Allowed=2,Type=0}));
            e.RetryChallenge();Act(e,2);Finish(e);var c=e.Challenge!;Need(c.Won);
            var move=c.Moves[0];
            c.Moves[0]=move with {Velocity=new V(0,.65)};
            Reject(()=>e.Reproduce());
            c.Moves[0]=move with {Step=c.EndStep+1};Reject(e.Validate);
            c.Moves[0]=move with {Power=2.001};Reject(e.Validate);
            c.Moves[0]=move;c.Tries=0;Reject(e.Validate);
            c.Tries=1;c.EndValue=123;Reject(e.Validate);
        });
        test("custom conditions at a nonzero start, exact inclusive window and terminal target identity",()=>{
            var e=Presets.Make("launch",true);Go(e,7);
            e.BeginChallenge(new(){Type=3,Until=.25,Deadline=.25,Goal=1,Tolerance=.01});
            Go(e,127);Need(!e.Challenge!.Closed);
            e.Advance();Need(e.Challenge!.Won);Same(e,e.Reproduce());
            var merge=Presets.Make("impact",true);merge.BeginChallenge(new(){Type=2,Goal=100,Deadline=2});
            Finish(merge);Need(!merge.Challenge!.Won);merge.Validate();
        });
    }
}
