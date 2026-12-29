using Aether.Physics;
using Godot;
namespace Aether;

public partial class Main
{
    private enum Lesson { None,Orbit,Impact }
    private Lesson _lesson;
    private bool _welcome;
    private string WelcomeFile=>Path.Combine(_root,"first-orbit-v3.txt");
    private int _impactLine;
    private double _practiceEnd;
    private void RememberIntroduction()
    {
        _welcome=false;
        try{File.WriteAllText(WelcomeFile,"F1");}
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){
            Notice("无法记录引导偏好，下次启动仍会提示。");
        }
    }
    private void WelcomePanel(float x,float y,float w)
    {
        FirstOrbit(R(x,y+13,w,94));
        Txt("搭起第一条轨道",x,y+138,20,TextInk,w,HorizontalAlignment.Left,_bold);
        TextBlock("放置恒星和行星，看看速度怎样决定它们的轨道。",x,y+174,w,14,Soft,22,2);
        Button(R(x,y+220,w,40),"learnOrbit","开始新手引导",()=>BeginLesson(Lesson.Orbit),icon:"book",primary:true,sz:15);
        var skip=R(x,y+265,w,34);
        Mid("先自由探索",skip,14,Hover(skip)?TextInk:Dim);
        Hit(skip,"skipWelcome",RememberIntroduction,"以后可从右上角「指南」重新进入");
    }
    private void BeginLesson(Lesson track,bool planar=false)
    {
        void Start()
        {
            RememberIntroduction();
            var practice=Presets.Make(track==Lesson.Orbit?"blank":"impact",track==Lesson.Orbit||planar);
            if(track==Lesson.Orbit){
                practice.Title="我的第一条轨道";practice.Speed=1;
                practice.View.ShowPrediction=false;practice.View.PlaneSpan=3.9;
            }
            Load(practice);
            _lesson=track;_impactLine=_sim.Now.Line;_practiceEnd=0;
            _toast="";_resume=false;
        }
        if(NeedsSave(replacing:true))AutoSaveThen(Start);else Start();
    }
    private void LeaveLesson()
    {
        _lesson=Lesson.None;_practiceEnd=0;_panel=Inspector.Body;
        _toast="";_foldRight=false;
    }
    private bool CheckPracticeEnd()
    {
        if(_lesson==Lesson.None||_practiceEnd<=0)return false;
        if(W.Time<_practiceEnd&&(_lesson!=Lesson.Orbit||W.Orbit.Revolutions==0))return false;
        _practiceEnd=0;Pause();return true;
    }
    private void RunPractice(double until)
    {
        _practiceEnd=until;_toast="";
        if(_paused)TogglePlay();
    }
    private void DrawLessonTarget()
    {
        if(_lesson!=Lesson.Orbit||W.Bodies.Count>=2||!View.Ortho||_drag=="place"||_foldRight)return;
        bool first=W.Bodies.Count==0;
        V at=first?V.Zero:W.First!.R+V.I;
        if(!_q.Project(at,out var pt,out _))return;
        var tint=first?LightGold:LightBlue;float rad=first?32:24;
        for(int i=0;i<4;i++)
            DrawArc(pt,rad,i*Mathf.Pi/2+.10f,(i+1)*Mathf.Pi/2-.10f,20,Alpha(tint,.84f),2,true);
        var r=R(pt.X-67,pt.Y+rad+12,134,31);
        if(r.Position.X>258&&r.End.X<RightX&&r.End.Y<_height-121){
            Box(r,Night,10,Alpha(tint,.38f));
            Mid(first?"恒星建议位置":"行星建议位置",r,13,tint);
        }
    }
    private void PrepareLessonPlacement(Kind kind)
    {
        Pause();Fit();View.Ortho=true;View.PlaneSpan=3.9;
        _q.Sync(_sim,new(_width,_height));
        Place(kind);
        if(_creating is not {} b)return;
        b.R=kind==Kind.Star?V.Zero:W.First!.R+V.I;
        Suggest();Predict();
    }
    private void LessonPanel(float x,float y,float w)
    {
        if(_lesson==Lesson.Orbit)OrbitPractice(x,y,w);
        else EncounterPractice(x,y,w);
    }
    private void Coach(float x,float y,float width,int n,int total,string title,string body,
        string tip,string primary,Action go,string? secondary=null,Action? alternate=null)
    {
        float height=alternate==null?408:454;
        Card(R(x,y,width,height),18);
        x+=19;float w=width-38;
        Icon("book",new(x+9,y+31),18,Blue);
        Txt(_lesson==Lesson.Orbit?"第一条轨道":"改写一次相遇",x+29,y+31,15,TextInk,w-98,HorizontalAlignment.Left,_bold);
        Right($"{n} / {total}",x+w-31,y+31,13,Soft,58,_mono);
        Symbol(R(x+w-27,y+14,35,34),"leaveGuide","close","结束引导，保留当前实验",LeaveLesson);
        for(int k=0;k<total;k++)Box(R(x+k*(w+6)/total,y+61,(w+6)/total-6,4),k<n?Blue:Surface,2);
        Txt(title,x,y+102,19,TextInk,w,HorizontalAlignment.Left,_bold);
        TextBlock(body,x,y+142,w,15,Soft,24,4);
        Box(R(x,y+242,w,88),Highlight,12);
        TextBlock(tip,x+14,y+264,w-28,13,Sky,21,3);
        Button(R(x,y+348,w,41),"guideNext",primary,go,primary:true,sz:15);
        if(alternate!=null)Button(R(x,y+397,w,37),"guideAlt",secondary!,alternate);
    }
    private void OrbitPractice(float x,float y,float w)
    {
        if(W.Bodies.Count<2){
            bool first=W.Bodies.Count==0;
            var kind=first?Kind.Star:Kind.Ocean;
            bool ready=_creating?.Kind==kind;
            string word=first?"恒星":"行星";
            Coach(x,y,w,first?1:2,3,(first?"放一颗恒星":"让行星绕起来"),
                ready?"把指针移到"+(first?"金色":"蓝色")+"圆圈内，单击放置"+word+"。也可以用下方按钮精确放在圈心。":
                    first?"从空白画布开始。点击下方按钮选一颗恒星，再把它放在画布中央。":"接下来放一颗海洋行星。移动鼠标时，虚线会显示它即将走过的轨迹。",
                first?"恒星的质量会影响行星的绕行速度。先用默认质量 1 M。":"单击采用建议圆速度。拖动箭头可以手动改变速度方向和大小。",
                ready?"放在建议位置":"选择"+(first?"恒星":"海洋行星"),()=>{
                    PrepareLessonPlacement(kind);
                    if(ready)CommitPlacement();
                },ready?"取消放置":null,ready?CancelPlacement:null);
            return;
        }
        if(_creating!=null){PlacementPanel(x,y,w);return;}
        var el=Elements.Kepler(W.Bodies[0],W.Bodies[1],W.Law);
        if(W.Time==W.Orbit.StartTime&&_paused){
            string tip=el is {} o&&double.IsFinite(o.Period)?"这条轨道的预计周期是 "+Clock(o.Period)+"。实际轨迹会随时间逐渐画出。":"当前初速度可能让行星飞离。可先编辑速度，再观察轨迹。";
            Coach(x,y,w,3,3,"观察真实轨迹","按下播放，看行星运动。按空格可以随时暂停，滚轮可以拉近镜头。",tip,
                "播放并观察",TogglePlay,"调整行星速度",()=>BodyEditor(W.Bodies[1],tab:1));
        }else{
            bool round=W.Orbit.Revolutions>=1;
            string description=round?"你已经观察到至少一次完整绕行。打开时间线，可查看公转记录。":
                "实际走过的路径会逐渐显现。可以按空格暂停，或调整速度比较不同轨道。";
            Coach(x,y,w,3,3,round?"完成第一次绕行":"行星已开始运动",description,
                "轨道形状由位置、速度与引力共同决定。初速度越大，不一定绕得越快。",
                "完成引导，继续探索",LeaveLesson,"保存这次实验",SaveDialog);
        }
    }
    private string PracticeVelocity=>Units.Real?"约 "+Vel(-.95):"−0.95 L/T";
    private void EncounterPractice(float x,float y,float w)
    {
        bool original=_sim.Now.Line==_impactLine;
        var hit=W.Events.LastOrDefault(e=>e.Kind=="合并"&&e.Impact!=null);
        bool both=_sim.Branches.Count>0;
        if(original&&!both&&hit==null){
            Coach(x,y,w,1,4,"看两颗行星相遇","蓝屿与赤砂正要在恒星旁相遇。这次使用真实半径，接触时会合并。",
                $"建议先按原速度播放。运行到 {Clock(1.25)} 会暂停，方便回看发生了什么。",
                _paused?"播放到合并后":"暂停观察",()=>{if(_paused)RunPractice(1.25);else Pause();});
        }else if(original&&!both&&W.Time<1.25){
            Coach(x,y,w,1,4,"相遇后只剩两颗天体","蓝屿和赤砂已合并。金色圆点标出接触时的质心，虚线是两颗天体接触前的轨迹。",
                $"让它继续到 {Clock(1.25)}，便于跟另一条时间线在相同时刻对照。",
                _paused?"继续到 "+Clock(1.25):"暂停观察",()=>{if(_paused)RunPractice(1.25);else Pause();});
        }else if(original&&!both&&hit!=null){
            Coach(x,y,w,2,4,"回到碰撞以前","合并发生在 "+Clock(hit.Time)+"。打开记录，选择「创建分支，提前调速」，给它们留出改变轨道的时间。",
                "新分支会保留原时间线。若想重现原碰撞，选「接触前一步」后直接单步。",
                "查看合并记录",()=>ShowEvent(hit));
        }else if(!original&&_sim.Now.BeforeEdits.Count==0&&W.Bodies.Count==3&&W.Bodies.Find(b=>b.Id==3) is {} red){
            Coach(x,y,w,3,4,"只改变一次速度",$"打开赤砂的位置与速度，把 vX 改成 {PracticeVelocity}，其他值不动，点击「应用修改」。",
                "负号表示朝 X 轴负向运动。点「填入建议速度」可使用完整精度。",
                "调整赤砂的速度",()=>BodyEditor(red,tab:1));
        }else{
            bool done=W.Time>=1.25;
            bool aligned=_sim.Branches.Any(line=>line.Time==W.Time);
            string result=original?"原轨道发生了合并。":hit==null?"两颗行星擦肩而过。":"这次调速后仍然发生了合并。";
            Coach(x,y,w,4,4,done?"对照两条时间线":"继续观察相遇",
                done?result+$"当前有 {W.Bodies.Count} 颗天体。"+(aligned?"切换时间线，比较同一时刻的结果。":"打开时间线，查看各分支停留的时刻。"):"让时间继续前进，观察两颗行星的去向。原有的合并事件保留在原时间线中。",
                "保存一份工程即可保留所有分支。重开后按 L 查看时间线。",
                done?"切换时间线":_paused?"运行到 "+Clock(1.25):"暂停观察",
                ()=>{if(done)Modal("timeline");else if(_paused)RunPractice(1.25);else Pause();},
                done?"保存两条时间线":"退出引导",done?SaveDialog:LeaveLesson);
        }
    }
}
