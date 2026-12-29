using Aether.Physics;
using Godot;
namespace Aether;

public partial class Main
{
    private static readonly string[] Metrics=["瞬时偏心率","每圈进动角 °","相对距离 L","相对速度 L/T","目标区域 L"];
    private static readonly string[] Restrictions=["自由调整","只改次星速度","只改指数 p","只改次星初速度"];
    private Challenge _goal=null!;
    private int _goalPage,_puzzle,_attemptPage,_movePage;
    private bool _revealHint;
    private CancellationTokenSource? _solutionStop;
    private void StartGoalDialog()
    {
        _goal=_sim.Challenge?.Rules()??new Challenge{Until=1,Goal=.2,Allowed=3,Limit=1,Name="一次变轨",RequireMove=true};
        _goalPage=_sim.Challenge==null?0:2;_movePage=_attemptPage=0;_revealHint=false;
    }
    private static string GoalText(Challenge c)=>c.Type==4?"距球心 ≤ "+Num(c.Tolerance)+" L":Num(c.Goal,6)+" ± "+Num(c.Tolerance,4);
    private static string GoalWindow(Challenge c)=>c.Deadline==0?Num(c.Until)+" T 后":Num(c.Until)+" – "+Num(c.Deadline)+" T";
    private static string MoveCount(Challenge c)=>c.Tries+(c.Limit==0?" 次 · 不限":(" / "+c.Limit+" 次"));
    private void GoalMarker(Challenge c)
    {
        if(!_q.Project(c.Center,out var p,out var scale))return;
        double radius=c.Tolerance*scale;
        if(radius>Math.Max(_width,_height)*3||!(radius>0)||!p.IsFinite())return;
        float rad=(float)radius;
        Color col=c.Won?LightBlue:LightGold;
        DrawCircle(p,rad,Alpha(col,.13f),true,-1,true);
        DrawArc(p,rad,0,Mathf.Tau,80,col,1.65f,true);
        for(int j=0;j<4;j++)DrawArc(p,rad+6,j*Mathf.Pi*.5f+.33f,j*Mathf.Pi*.5f+1.24f,22,Alpha(col,.8f),1.9f,true);
        var r=R(Math.Max(255,p.X-63),p.Y+rad+14,126,28);
        if(r.Position.X>p.X)return;
        if(r.Position.X>252&&r.End.X<RightX&&r.End.Y<_height-123){
            Box(r,Night,8,Alpha(col,.48f));Mid(c.Won?"已进入目标区":"目标区投影",r,13,col);
        }
    }
    private void GoalCard(float x,float y,float w,Challenge c)
    {
        Card(R(x,y,w,264));x+=16;w-=32;
        Section(x,y+27,"轨道挑战","target",c.Won?Blue:Gold);
        Symbol(R(x+w-26,y+10,31,32),"goalDetails","right","查看挑战   ·   F4",()=>Modal("challenge"));
        Txt(c.Name,x,y+62,16,TextInk,w,HorizontalAlignment.Left,_bold);
        Txt(Metrics[c.Type]+"   "+GoalText(c),x,y+89,13,Soft,w);
        Txt(Restrictions[c.Allowed]+"   "+MoveCount(c),x,y+114,13,Soft,w);
        TextBlock(c.Status(W),x,y+144,w,13,c.Won?Blue:Gold,21,2);
        if(!c.Closed&&c.LockReason(W)==null&&c.Allowed!=0)
            Button(R(x,y+182,w,33),"goalQuick",c.Allowed==2?"调整引力指数":"调整次星速度",ChangeGoal,true,"edit");
        else if(c.Closed&&!c.Legacy)Button(R(x,y+182,w,33),"goalRetry","新分支重试",RetryGoal,icon:"reset");
        else Txt("判定时间   "+GoalWindow(c),x,y+198,13,Dim,w);
        Button(R(x,y+222,w,32),"viewGoal",c.Won?"比较与复算   F4":"查看规则与提示   F4",()=>{Modal("challenge");if(c.Won)_goalPage=3;},sz:13);
    }
    private void ChangeGoal()
    {
        var c=_sim.Challenge!;
        if(c.LockReason(W) is {} reason){Notice(reason);return;}
        if(c.Allowed==2){
            Numeric("挑战   ·   引力指数 p",W.Law.P,v=>{SetPower(v);_resume=false;},-100,100,ParameterHint("power"));
        }else{
            Pause();_resume=false;
            BodyEditor(W.Bodies[1],false,1);
        }
    }
    private void GoalDialog()
    {
        var (x,y,w)=Dialog("轨道挑战",992,710,"每个计算步判定一次。挑战使用内部单位 L、M、T，保留同一初态的每次尝试。按 F4 可随时回到这里。");
        string[] labels=_sim.Challenge==null?["入门挑战","自己出题"]:["入门挑战","自己出题","当前尝试","比较与复算"];
        Segments(R(x,y+97,labels.Length*147,44),"goalTab",labels,_goalPage,n=>{_goalPage=n;_revealHint=false;});
        Right("当前时刻   "+Num(W.Time,7)+" T",x+w,y+119,14,Dim,302);
        if(_goalPage==0)PuzzleShelf(x,y,w);
        else if(_goalPage==1)GoalDesigner(x,y,w);
        else if(_goalPage==2)AttemptDetails(x,y,w,_sim.Challenge!);
        else CompareAttempts(x,y,w,_sim.Challenge!);
    }
    private void PuzzleShelf(float x,float y,float w)
    {
        float col=(w-28)/3;
        for(int i=0;i<3;i++){
            int n=i;float a=x+i*(col+14);
            var demo=Presets.Puzzles[i];bool on=_puzzle==i;
            var area=R(a,y+171,col,274);
            var accent=new[]{Blue,Lilac,Gold}[i];
            Box(area,on?Highlight:Hover(area)?Surface:Sheet,14,on?accent:Edge);
            Tag(new[]{"初速度","引力定律","限时抵达"}[i],a+19,y+202,accent);
            float cx=a+col/2,cy=y+275;
            for(int t=0;t<(i==1?5:i==2?1:2);t++){
                var curve=new Vector2[101];
                float ecc=i==0&&t==0?0:i==1?.38f:.32f;
                float major=i==0&&t==0?43:58,minor=major*Mathf.Sqrt(1-ecc*ecc);
                for(int k=0;k<curve.Length;k++){
                    float phase=k*Mathf.Tau/100;
                    curve[k]=new Vector2(cx+15,cy)+new Vector2((Mathf.Cos(phase)-ecc)*major,Mathf.Sin(phase)*minor).Rotated(i==1?t*.24f-.48f:-.22f);
                }
                DrawPolyline(curve,Alpha(accent,i==1?.32f+t*.14f:t==0?.39f:.92f),1.5f,true);
            }
            DrawCircle(new(cx+15,cy),5,Gold,true,-1,true);
            if(i==2)DrawArc(new(cx-60,cy+17),12,0,Mathf.Tau,40,Blue,2,true);
            Txt(demo.Title,a+20,y+354,18,TextInk,col-40,HorizontalAlignment.Left,_bold);
            TextBlock(demo.Detail,a+20,y+386,col-40,14,Soft,22,3);
            Hit(area,"puzzle"+n,()=>{_puzzle=n;_revealHint=false;});
        }
        Section(x,y+488,"怎么玩","book",Blue);
        Txt("打开题目，在左侧调一次参数，然后按空格运行。达到目标或超过时限时，模拟会自动暂停。",x,y+525,15,Soft,w);
        Button(R(x,y+552,142,36),"showClue",_revealHint?"收起提示":"给我提示",()=>_revealHint=!_revealHint,icon:"eye");
        if(_revealHint)TextBlock(Presets.Puzzles[_puzzle].Hint,x+164,y+570,w-164,14,Gold,20,2);
        Stroke(x,y+615,x+w,y+615,Line);
        Txt("打开新题目前会自动保存当前实验的修改。",x,y+657,14,Dim,w-400);
        Button(R(x+w-386,y+635,160,43),"designOwn","为当前实验出题",()=>_goalPage=1,icon:"edit");
        Button(R(x+w-210,y+635,210,43),"openPuzzle","打开 · "+Presets.Puzzles[_puzzle].Title,()=>{
            void Begin(){Load(Presets.Puzzle(_puzzle));_hide=false;}
            if(NeedsSave(replacing:true))AutoSaveThen(Begin);else Begin();
        },primary:true);
    }
    private void GoalDesigner(float x,float y,float w)
    {
        var q=_goal;
        float col=(w-44)/2;
        Row(x,y+181,w,"挑战名称",q.Name,"goalName",()=>EditText("挑战名称",q.Name,v=>{
            if(string.IsNullOrWhiteSpace(v))throw new ArgumentException("请填写一个名称。");
            q.Name=v;
        },max:46),plain:true);
        for(int i=0;i<Metrics.Length;i++){
            int n=i;Button(R(x+i*(w+8)/5,y+218,(w+8)/5-8,39),"goal"+i,Metrics[i],()=>{
                q.Type=n;if(n==4)q.Goal=0;
            },q.Type==i,sz:14);
        }
        Row(x,y+291,col,"目标值",q.Type==4?"球心":Num(q.Goal),"goalValue",q.Type==4?null:()=>Numeric("目标值",q.Goal,v=>q.Goal=v),plain:q.Type==4);
        Row(x+w-col,y+291,col,q.Type==4?"目标半径 L":"绝对容差",Num(q.Tolerance),"goalTolerance",()=>Numeric("允许误差",q.Tolerance,v=>q.Tolerance=v,0,1e30));
        if(q.Type==4){
            for(int i=0;i<3;i++){
                int n=i;Row(x+i*(w+26)/3,y+333,(w+26)/3-26,"中心 "+Axes[i],Num(Component(q.Center,i)),"center"+i,()=>Numeric("惯性系的目标区中心   ·   "+Axes[n],Component(q.Center,n),v=>q.Center=Component(q.Center,n,v)));
            }
        }else Txt(q.Type switch{0=>"仅在适用时计算瞬时二体偏心率。改变 p 的题目建议选择每圈进动角。",1=>"至少需要记录两次近心点。用最近一次累计进动除以径向周期数，以度为单位。",_=>"采用第一颗与第二颗天体之间的三维相对量。"},x,y+333,14,Dim,w);
        Row(x,y+377,col,"等待时间 T",Num(q.Until),"goalUntil",()=>Numeric("起点后等待多久开始判定   ·   T",q.Until,v=>q.Until=v,0,1e9));
        Row(x+w-col,y+377,col,"截止时间 T（0 不限）",Num(q.Deadline),"goalDeadline",()=>Numeric("起点后多久停止判定   ·   T",q.Deadline,v=>q.Deadline=v,0,1e9));
        Row(x,y+421,col,"干预上限（0 不限）",q.Limit.ToString(),"goalLimit",()=>WholeNumber("干预上限",q.Limit,0,999,n=>q.Limit=n,"goalLimit"));
        Switch(x+w-col,y+421,"mustAct","至少要干预一次",q.RequireMove,()=>q.RequireMove=!q.RequireMove,col);
        for(int i=0;i<4;i++){
            int n=i;Button(R(x+i*(w+9)/4,y+463,(w+9)/4-9,39),"restrict"+i,Restrictions[i],()=>q.Allowed=n,q.Allowed==n);
        }
        TextBlock(q.Type==4?"目标球固定在惯性系，按次星球心到目标球心的三维距离判定。边界计入，步与步之间穿越可能漏过。":
            "从当前主宇宙前两颗天体出发，固定步长与维度。在等待时间和截止时间之间，每步首次落入绝对容差即达标。",x,y+540,w,14,Soft,22,2);
        Txt(q.Allowed==3?"只允许在挑战开始时改变次星速度。":q.Allowed==0?"自由调整可改天体与定律，须保留前两颗观测对象。":"在同一条时间线上按每次实际修改计数。",x,y+586,14,Gold,w);
        Stroke(x,y+615,x+w,y+615,Line);
        Txt("将从此刻创建独立尝试，原时间线保留。",x,y+657,14,Dim,w-380);
        Button(R(x+w-285,y+635,101,43),"cancelGoal","返回",Dismiss);
        Button(R(x+w-167,y+635,167,43),"applyGoal","创建挑战分支",()=>{
            _sim.BeginChallenge(q);OnBranch();_foldLeft=false;_welcome=false;
            Notice("已创建挑战   "+q.Name+"   ·   "+Restrictions[q.Allowed],4);
        },primary:true);
    }
}
