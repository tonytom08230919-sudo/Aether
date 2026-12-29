namespace Aether.Physics;

public sealed partial class Experiment
{
    private Timeline ForkAttempt(World[] group,string name)
    {
        return Timeline.From(group,name,Challenge?.Fork(group[0]));
    }
    private Timeline FreshAttempt(Challenge rules,World seed,string series,string title)
    {
        var start=seed.Copy(false);start.Watch=null;start.Name="A";start.EventNumber=0;
        var trial=rules.Rules();trial.Started=start.Time;trial.Series=series;
        trial.CheckOrigin(start);start.RestartSegment();start.Validate();
        trial.Origin=start.Copy(false);
        var branch=Timeline.From([start],title,trial);
        branch.Validate();return branch;
    }
    private void EnterAttempt(Timeline branch)
    {
        Archive(branch);Active=0;View.Selected=Main.Bodies[1].Id;View.Split=false;
        View.Visible=[true,true,true,true];
    }
    public void BeginChallenge(Challenge rules)
    {
        var branch=FreshAttempt(rules,Main,Guid.NewGuid().ToString("N"),"挑战 · "+rules.Name);
        EnterAttempt(branch);
    }
    public void RetryChallenge()
    {
        if(Challenge is not {Origin:{} origin} c)throw new SimulationFault("缺少起点。请从当前状态新建挑战。");
        int n=Branches.Count(b=>b.Trial?.Series==c.Series)+2;
        EnterAttempt(FreshAttempt(c,origin,c.Series,$"尝试 {n} · "+c.Name));
    }
    public void EndChallenge()
    {
        if(Challenge==null)return;
        Isolate();Now.Title="自由探索 · "+Branches[^1].Trial!.Name;
    }
    // A question contains only its starting world. No other branch, move,
    // high score, approach trace or time-series sample can reveal a solution.
    public Experiment Question()
    {
        if(Challenge is not {Origin:{} origin} c)throw new SimulationFault("此挑战缺少原始起点。");
        var q=new Experiment{Title=c.Name,Now=FreshAttempt(c,origin,c.Series,"挑战 · "+c.Name),
            Speed=Speed,Units=Units.Copy(),View=View.Copy(),Scenario="challenge"};
        q.View.Selected=origin.Bodies[1].Id;q.View.Split=false;q.View.Visible=[true,true,true,true];
        q.RepairSelection();q.Validate();
        return q;
    }
    // Reintegrate every fixed step. Inspect validates each proposed change
    // again, including the restriction and budget. No end state is copied.
    public Experiment Reproduce(CancellationToken stop=default)
    {
        var c=Challenge??throw new SimulationFault("当前分支没有挑战。");
        if(!c.Won||c.Legacy||c.EndStep<0)throw new SimulationFault("需要一条附完整干预记录的达标方案。");
        stop.ThrowIfCancellationRequested();
        c.Validate(Now);
        var replay=Question();int move=0;
        while(replay.Main.Steps<c.EndStep){
            stop.ThrowIfCancellationRequested();
            if(replay.Challenge!.Closed)throw new SimulationFault("复算提前结束，达标步号与原记录不符。");
            while(move<c.Moves.Count&&c.Moves[move].Step==replay.Main.Steps){
                var m=c.Moves[move++];
                replay.Edit(m.Apply,m.Description);
            }
            replay.Advance();
        }
        var actual=replay.Challenge!;
        if(move!=c.Moves.Count||!actual.Won||actual.EndTime!=c.EndTime||actual.EndStep!=c.EndStep||
           Math.Abs(actual.EndValue!.Value-c.EndValue!.Value)>1e-9*Math.Max(1,Math.Abs(c.EndValue.Value)))
            throw new SimulationFault("复算结果与达标记录不一致，原方案未改变。请检查初态、步长与平台差异。");
        replay.Now.Title="复算 · "+c.Name;replay.Validate();
        return replay;
    }
    public void AdoptReplay(Experiment replay)
    {
        if(Challenge is not {Won:true} current||replay.Challenge is not {Won:true} other||
            current.Series!=other.Series||current.EndStep!=other.EndStep)
            throw new SimulationFault("本次复算与当前挑战不符。");
        EnterAttempt(replay.Now);
    }
}

public static partial class Presets
{
    public static readonly (string Title,string Detail,string Hint)[] Puzzles=[
        ("一次变轨","从圆轨道出发，只改一次初速度，让偏心率达到 0.2。","在半径 1 L 处沿 Y 轴发射。先算相对速度 √1.2，再加上主星的 Y 速度。"),
        ("转动的椭圆","只改引力指数 p，让近心点每圈前进约 1.8°。","从 p = 2 向上微调约 0.01。保持步长不变，等待下一次近心点。"),
        ("穿过光环","在 4.25 至 4.55 T 间，飞入半径 0.04 L 的目标区。","目标在远心点附近。试着在起点把次星的 Y 速度调到 0.995 L/T 左右。")];
    public static Experiment Puzzle(int index)
    {
        var e=index==1?Experiment.Create(Binary(2,true),"转动的椭圆","challenge",3.25):Make("launch",true);
        e.Speed=index==1?1.5:.75;
        e.View.Frame=5;e.View.PlaneSpan=3.5;e.View.ShowLabels=false;e.View.ShowPrediction=false;
        e.View.ShowPeri=index==1;
        var rules=index switch{
            0=>new Challenge{Type=0,Allowed=3,Limit=1,Goal=.2,Tolerance=.002,Until=1,Deadline=4},
            1=>new Challenge{Type=1,Allowed=2,Limit=1,Goal=1.8,Tolerance=.05,Until=1,Deadline=16},
            2=>new Challenge{Type=4,Allowed=1,Limit=2,Center=new(-1.35,.042,0),Goal=0,Tolerance=.04,Until=4.25,Deadline=4.55},
            _=>throw new ArgumentOutOfRangeException(nameof(index))};
        rules.Name=Puzzles[index].Title;rules.RequireMove=true;
        e.BeginChallenge(rules);
        return e.Question();
    }
}
