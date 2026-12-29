using Aether.Physics;
using Godot;
namespace Aether;

public partial class Main
{
    private void RetryGoal()
    {
        _sim.RetryChallenge();OnBranch();_foldLeft=false;
        Notice("已回到干预前的起点，旧尝试保留在「比较与复算」。",4);
    }
    private void ReplayGoal()
    {
        var source=_sim;
        Experiment? result=null;
        _solutionStop=new();var token=_solutionStop.Token;
        AsyncFile("正在从起点重做每次干预   ·   Esc 取消",()=>{
            result=source.Reproduce(token);
            token.ThrowIfCancellationRequested();
        },()=>{
            source.AdoptReplay(result!);OnBranch();_foldLeft=false;
            Notice("复算一致   ·   首次达标在第 "+W.Steps+" 步，已保留独立分支。",5);
        });
    }
    private void AttemptDetails(float x,float y,float w,Challenge c)
    {
        float col=413,X=x+col+34,n=w-col-34;
        Section(x,y+186,"当前尝试   #"+_sim.Now.Line,"target",Blue);
        Txt(c.Name,x,y+230,20,TextInk,col,HorizontalAlignment.Left,_bold);
        Row(x,y+272,col,Metrics[c.Type],GoalText(c),"",ink:Blue);
        Row(x,y+310,col,"起点后的判定时间",GoalWindow(c),"",ink:Sky);
        Row(x,y+348,col,Restrictions[c.Allowed],MoveCount(c),"",plain:true);
        if(c.Type==4)Row(x,y+386,col,"惯性系球心 L",c.Center.Format("G5"),"");
        else Row(x,y+386,col,"固定步长 h",Num(W.Dt,8)+" T","");
        Stroke(x,y+413,x+col,y+413,Line);
        Txt(c.Status(W),x,y+446,15,c.Won?Blue:Gold,col);
        Txt(c.RequireMove?"至少需要一次干预。":"允许原始轨道直接达标。",x,y+481,14,Soft,col);
        if(c.Legacy)TextBlock("旧版存档没有可重算的起点。选择「自己出题」可以从此刻重新建立挑战。",x,y+531,col,14,Dim,23,3);
        else{
            var hint=Presets.Puzzles.FirstOrDefault(t=>t.Title==c.Name).Hint;
            if(hint!=null&&_sim.Scenario=="challenge"){
                Button(R(x,y+510,118,35),"attemptHint",_revealHint?"收起提示":"给我提示",()=>_revealHint=!_revealHint,icon:"eye");
                if(_revealHint)TextBlock(hint,x,y+566,col,13,Gold,20,2);
            }else TextBlock("每次修改并应用后计一次。回到较早时刻只继承当时已经发生的干预。",x,y+529,col,14,Dim,23,3);
        }
        Stroke(X-16,y+174,X-16,y+594,Line);
        Section(X,y+186,"干预记录","history",Sky);
        if(c.Moves.Count>5)Pages(x+w-144,y+168,_movePage,(c.Moves.Count+4)/5,p=>_movePage=p);
        if(c.Moves.Count==0){
            TextBlock(c.Legacy?"未记录干预。":"还没有干预。修改参数后按空格运行。达标时将自动暂停，并记录首次命中的步号和读数。",X,y+248,n,15,Soft,25,4);
        }else for(int i=0;i<5;i++){
            int k=5*_movePage+i;if(k>=c.Moves.Count)break;
            var m=c.Moves[k];float b=y+220+61*i;
            Box(R(X,b,n,55),Surface,9);
            Txt("第 "+(k+1)+" 次   ·   第 "+m.Step+" 步   ·   "+Num(m.Time,8)+" T",X+14,b+16,13,Dim,n-28);
            Txt(m.Summary(),X+14,b+38,14,TextInk,n-28);
        }
        if(!c.Legacy){
            Button(R(X,y+553,148,42),"shareQuestion","导出空白题目",()=>ExportProject(true),true,"download",
                "只保存起点、规则与视角，不包含尝试和解法。");
            Button(R(X+160,y+553,135,42),"saveAttempt","保存尝试",SaveDialog,icon:"save");
            Button(R(X+306,y+553,n-306,42),"compareGoals","比较与复算",()=>_goalPage=3,icon:"compare");
        }
        Stroke(x,y+615,x+w,y+615,Line);
        Button(R(x,y+635,137,43),"endGoal","分支自由探索",()=>{_sim.EndChallenge();OnBranch();Notice("已进入自由探索，挑战保留在原分支。");},hint:"保留本次尝试，并在自由副本中继续。");
        if(!c.Legacy)Button(R(x+151,y+635,144,43),"retryGoal","新分支重试",RetryGoal,icon:"reset");
        Button(R(x+w-322,y+635,129,43),"cancelGoal","回到实验",Dismiss);
        if(c.Won&&!c.Legacy)Button(R(x+w-180,y+635,180,43),"replayGoal","新分支复算方案",ReplayGoal,primary:true);
        else if(c.LockReason(W)==null&&c.Allowed!=0)Button(R(x+w-180,y+635,180,43),"adjustGoal",c.Allowed==2?"调整指数 p":"调整次星速度",ChangeGoal,primary:true);
        else Button(R(x+w-180,y+635,180,43),"tryTimeline","查看时间线",()=>Modal("timeline"),primary:true);
    }
    private void CompareAttempts(float x,float y,float w,Challenge c)
    {
        var attempts=_sim.Branches.Where(t=>!c.Legacy&&t.Trial?.Series==c.Series).Reverse().Prepend(_sim.Now).ToArray();
        Txt("同一初态与规则    ·    "+c.Name,x,y+174,16,TextInk,w-200,HorizontalAlignment.Left,_bold);
        Pages(x+w-142,y+157,_attemptPage,(attempts.Length+5)/6,n=>_attemptPage=n);
        var headings=new[]{"时间线","干预","最小偏差","用时 T","首次达标步","判定"};
        float[] offsets=[0,292,396,516,622,744];
        for(int j=0;j<headings.Length;j++)Txt(headings[j],x+offsets[j]+10,y+218,13,Dim);
        for(int i=0;i<6;i++){
            int idx=_attemptPage*6+i;
            if(idx>=attempts.Length)break;
            var t=attempts[idx];var result=t.Trial!;int sel=_sim.Branches.IndexOf(t);
            var r=R(x,y+239+52*i,w,46);float b=r.GetCenter().Y;
            bool here=sel<0;
            Box(r,here?Highlight:Hover(r)?Highlight:Surface,8,here?Blue:Edge);
            Txt("#"+t.Line+"    "+t.Title,x+10,b,14,here?Blue:TextInk,270);
            Txt(MoveCount(result),x+302,b,13,Soft,102);
            Txt(result.Best==double.MaxValue?"—":Num(result.Best,4),x+406,b,13,Sky,112,HorizontalAlignment.Left,_mono);
            Txt(Num((result.Closed&&!result.Legacy?result.EndTime:t.Time)-result.Started,5),x+526,b,13,Soft,95,HorizontalAlignment.Left,_mono);
            Txt(result.Won&&!result.Legacy?result.EndStep.ToString():"—",x+632,b,14,TextInk,105,HorizontalAlignment.Left,_mono);
            Txt(result.Legacy?"旧记录":result.Won?"达标":result.Closed?"未达标":"进行中",x+754,b,14,result.Won?Blue:Gold,88);
            Right(here?"当前":"切换",x+w-18,b,14,here?Blue:Sky,88);
            if(!here)Hit(r,"inspectTrial"+sel,()=>{
                _sim.SwitchTimeline(sel);OnBranch();Modal("challenge");_goalPage=2;
            },"切到此尝试，查看每次干预和保存的状态");
            if(!here)Button(R(x+823,b-16,55,32),"overlay"+sel,"叠看",()=>OverlayAttempt(t),sz:13,hint:"叠看两条时间线上同一时刻的次星位置");
        }
        TextBlock("最小偏差取已判定的采样点。回溯时不带入未来成绩。复算从原始起点重新执行每个计算步和干预，并核对首次达标步号、时刻与读数。",x,y+567,w,14,Soft,22,2);
        Stroke(x,y+615,x+w,y+615,Line);
        Button(R(x,y+635,142,43),"inspectNow","查看干预记录",()=>_goalPage=2,icon:"history");
        if(!c.Legacy)Button(R(x+156,y+635,142,43),"retryGoal","新分支重试",RetryGoal,icon:"reset");
        Button(R(x+w-333,y+635,139,43),"shareSolution","导出工程",()=>ExportProject(false),icon:"download",hint:"包含所有时间线、已保存的解法和视角。");
        if(c.Won&&!c.Legacy)Button(R(x+w-180,y+635,180,43),"replayGoal","新分支复算方案",ReplayGoal,primary:true);
        else Button(R(x+w-180,y+635,180,43),"goalBack","回到实验",Dismiss,primary:true);
    }
}
