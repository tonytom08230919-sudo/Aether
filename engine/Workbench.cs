using Godot;
using Aether.Physics;
using System.Globalization;
namespace Aether;

public partial class Main
{
    private enum Page { Universe, Compare, Analysis, Studio }
    private Page _page;
    private enum Inspector { Law, Body, View }
    private Inspector _panel;
    private string _modal="";
    private bool _inModal;
    private int _bodyScroll;
    private bool _foldLeft,_foldRight;
    private const float LeftWidth=228,RightWidth=292;
    private float RightX=>_width-RightWidth-22;
    private float CX=>_width*.5f;
    private float CY=>_height*.5f;
    private bool Multi=>_sim.Worlds.Length>1;
    private Units Units=>_sim.Units;
    private string Dist(double v,int n=5)=>Num(v*Units.DistanceFactor,n)+" "+Units.Distance;
    private string Vel(double v)=>Num(v*Units.SpeedFactor)+" "+Units.Speed;
    private string Mass(double v)=>Num(v*Units.MassFactor)+" "+Units.Mass;
    private string Clock(double v,int n=6)=>Num(v*Units.TimeFactor,n)+" "+Units.Time;
    private static string KindName(Kind kind)=>kind switch{Kind.Star=>"恒星",Kind.Ocean=>"海洋行星",Kind.Gas=>"气态行星",Kind.Rock=>"岩石行星",Kind.Ice=>"冰行星",Kind.Moon=>"卫星",Kind.Comet=>"彗星",Kind.Asteroid=>"小行星",_=>"探测器"};
    private static readonly string[] Frames=["质心系","主星系","次星系","共转系","指定天体系","惯性系"];
    private string FrameLabel=>_q.Frame==View.Frame?Frames[View.Frame]:"惯性系（参照不可用）";
    private static readonly string[] CollisionModes=["忽略","接触暂停","弹性","非弹性","合并","破碎"];
    private static readonly string[] Modes=["双向引力","测试粒子","关闭引力"];
    private static readonly string[] Qualities=["轻量","高画质","极致"];
    private static readonly double[] Speeds=[.001,.005,.01,.025,.05,.1,.18,.25,.5,1,1.5,2,4,8,16,32,64,128,256,512];
    private static readonly string[] Names=["探索","平行对照","实验分析","轨道艺术"];
    private static readonly string[] Signs=["galaxy","compare","chart","star"];

    partial void DrawTools()
    {
        _hits.Clear();_hint="";_inModal=false;
        if(Split)SplitPanel();
        else if(_page==Page.Analysis&&!_hide)DrawRect(R(0,0,_width,_height),Desk);
        else SceneInk();
        if(_hide){if(_demo=="artclip"&&_chapter!=null)ClipCaption();return;}
        if(_page==Page.Universe&&!Split&&_sim.Challenge is {Type:4} target)GoalMarker(target);
        Header();
        if(_page==Page.Analysis)AnalysisPage();
        else if(!Split){
            if(!_foldLeft){if(_page==Page.Studio)ArtCoach();else LeftPanel();}
            else Symbol(R(20,82,40,38),"sideLeft","list",_page==Page.Studio?"展开创作指南":"展开天体列表",()=>_foldLeft=false,true);
            if(!_foldRight)RightPanel();
            else Symbol(R(_width-60,82,40,38),"sideRight","tune","展开检查器",()=>_foldRight=false,true);
            CameraStrip();
            HudScale();
        }
        Transport();
        if(_creating!=null&&_lesson!=Lesson.Orbit)PlacementHud();
        if(_modal==""&&_page==Page.Universe&&!Split)DrawLessonTarget();
        if(_modal!=""){
            _inModal=true;
            Box(R(0,0,_width,_height),new Color("0e224d7f"),0);
            Hit(R(0,0,_width,_height),"shade",Dismiss);
            Dialogs();
            _inModal=false;
        }
        if(_toast!=""&&_noticeUntil>=_now){
            float width=Math.Min(850,TextSize(_toast,14)+48);
            var area=R(CX-width/2,_height-178,width,41);
            Box(area,White,11,SelectedEdge);Box(R(area.Position.X+8,area.Position.Y+12,3,17),Sun,2);
            Mid(_toast,area,14,TextInk);
        }else if(_hint!=""&&_idle>.55&&_drag==""){
            float width=Math.Min(490,TextSize(_hint,14)+32);
            float height=TextSize(_hint,14)>width-25?54:36;
            float x=Math.Clamp(_mouse.X+10,8,_width-12-width);
            float y=_mouse.Y>_height-95?_mouse.Y-height-10:_mouse.Y+22;
            var bb=R(x,y,width,height);Box(bb,White,9,Edge);
            if(height>40)TextBlock(_hint,x+14,y+17,width-28,14,TextInk,20,2);else Mid(_hint,bb,14,TextInk);
        }
        if(_chapter!=null)ClipCaption();
    }
    private void Header()
    {
        DrawRect(R(0,0,_width,62),White);Stroke(0,62,_width,62,Edge);
        Hit(R(0,0,_width,62),"header");
        Logo(new(37,31));
        Txt("A E T H E R",65,31,17,Blue,116,HorizontalAlignment.Left,_bold);
        Stroke(182,19,182,43,Line);
        var title=R(193,11,202,40);
        if(Hover(title))Box(title,Surface,9);
        Txt(_sim.Title,205,31,15,Soft,154);
        Icon("down",new(375,31),16,Soft);
        Hit(title,"library",()=>Modal("library"),"选择实验模板   ·   N");
        for(int i=0;i<4;i++){
            int n=i;bool on=(int)_page==i;
            float x=CX-215+i*109;
            var r=R(x,11,105,40);
            if(Hover(r))Box(r,Surface,10);
            if(on)Box(R(x+15,58,75,4),ActionBlue,2);
            var col=on?Blue:Hover(r)?TextInk:Soft;
            var offset=(105-23-TextSize(Names[i],15,on?_bold:_normal))*.5f;
            Icon(Signs[i],new(x+offset+8,31),18,col);
            Txt(Names[i],x+offset+23,31,15,col,-1,HorizontalAlignment.Left,on?_bold:_normal);
            Hit(r,"page"+i,()=>Navigate((Page)n));
        }
        Symbol(R(_width-368,12,37,38),"quickFind","search","快速查找工具、参数和天体   ·   Ctrl K",QuickFind);
        Symbol(R(_width-329,12,37,38),"open","open","打开收藏或工程   ·   Ctrl O",()=>Modal("open"));
        Symbol(R(_width-290,12,37,38),"save","save","保存工程副本   ·   Ctrl S",SaveDialog);
        Symbol(R(_width-251,12,37,38),"full","expand","全屏   ·   F11",FullScreen);
        Stroke(_width-204,20,_width-204,42,Line);
        var guide=R(_width-194,12,74,38);
        if(Hover(guide))Box(guide,Surface,9);
        Icon("book",new(_width-176,31),18,Sky);Txt("指南",_width-160,31,14,TextInk);
        Hit(guide,"help",()=>Modal("help"),"新手引导、经典实验、参数与快捷键   ·   F1   /   实验手册 F2");
        Button(R(_width-112,13,90,36),"new","新建",()=>Modal("library"),icon:"plus",primary:true);
    }
    private void Logo(Vector2 c)
    {
        var tip=c+new Vector2(0,-14);
        DrawPolyline([c+new Vector2(-12,12),tip,c+new Vector2(12,12)],ActionBlue,3.4f,true);
        OrbitCurve(c+new Vector2(-1,3),20,5,-.42f,Sun,2.4f,6.75f);
        DrawCircle(c+new Vector2(15,-7),3.1f,Sun,true,-1,true);
    }
    private void CameraStrip()
    {
        float x=CX-169,y=82;
        Card(R(x,y,338,42),13);
        for(int i=0;i<2;i++){
            bool flat=i==0,on=flat==View.Ortho;
            var r=R(x+5+48*i,y+5,48,32);
            if(on||Hover(r))Box(r,on?ActionBlue:Surface,9);
            Mid(flat?"2D":"3D",r,15,on?White:Soft,_bold);
            Hit(r,flat?"ortho":"perspective",()=>CameraMode(flat),flat?"俯视投影，保留全部物理量   ·   2":"自由相机   ·   3");
        }
        Stroke(x+111,y+10,x+111,y+32,Line);
        var view=R(x+117,y+4,100,34);
        if(Hover(view))Box(view,Surface,8);
        Icon("cube",new(x+130,y+21),16,Dim);
        Txt(W.Planar?"二维物理":"三维物理",x+145,y+21,13,Soft);
        Icon("down",new(x+207,y+21),13,Soft);
        Hit(view,"dimension",()=>Modal("dimension"),"从当前快照创建另一维度的副本");
        Stroke(x+222,y+10,x+222,y+32,Line);
        Symbol(R(x+228,y+4,34,34),"fit","home","回到全景   ·   Home",Fit);
        Symbol(R(x+262,y+4,34,34),"follow","target","跟随或解除选择目标   ·   F",ToggleFollow,View.Follow>=0);
        Symbol(R(x+296,y+4,36,34),"hide","eye","沉浸观赏   ·   H 切换界面",Immersive);
        if(View.Follow>=0&&W.Bodies.Find(x=>x.Id==View.Follow) is { } t){
            var r=R(CX-80,y+53,160,30);Box(r,Panel,9,Edge);
            Mid("跟随  "+t.Name,r,13,Blue);Hit(r,"unfollow",ToggleFollow);
        }
    }
    private void Navigate(Page page)
    {
        CancelPlacement();
        if(page==Page.Compare&&!Multi){Modal("compare");return;}
        if(page==Page.Studio&&_page!=page){_foldLeft=false;_artBefore=View.Copy();}
        _page=page;
        _foldRight=false;
        if(page==Page.Compare){_foldLeft=false;_panel=Inspector.Law;}
        if(page==Page.Analysis){_graph=0;_toast="";}
    }
    private void Disc(Body b,Vector2 pt,float r)=>Globe(pt,r,b.Look,b.Ink(),b.Rings);
    private int Rows=>Math.Clamp((int)((_height-(Multi?678:_sim.Challenge!=null?624:352))/50f),2,10);
    private void LeftPanel()
    {
        float x=22,y=82,w=LeftWidth;
        int count=W.Bodies.Count,n=Math.Min(count,Rows);
        float listHeight=count==0?146:111+50*n;
        Card(R(x,y,w,listHeight));
        Icon("orbits",new(x+25,y+25),19,Blue);
        Txt("天体",x+41,y+25,16,TextInk,-1,HorizontalAlignment.Left,_bold);
        Tag(count.ToString(),x+82,y+25,Blue);
        if(count>n)Symbol(R(x+w-77,y+8,32,33),"findBody","search","按名称或编号查找天体",FindBody);
        Symbol(R(x+w-40,y+8,32,33),"foldLeft","left","收起列表",()=>_foldLeft=true);
        _bodyScroll=Math.Clamp(_bodyScroll,0,Math.Max(0,count-n));
        for(int i=0;i<n;i++){
            var b=W.Bodies[_bodyScroll+i];float t=y+49+i*50;
            var row=R(x+8,t,w-16,46);
            bool on=View.Selected==b.Id,over=Hover(row);
            if(on||over)Box(row,on?Highlight:Surface,10);
            if(on)Box(R(x+8,t+11,3,24),ActionBlue,2);
            Disc(b,new(x+32,t+23),10);
            Txt(b.Name,x+55,t+15,15,on?Blue:TextInk,w-111,HorizontalAlignment.Left,on?_bold:_normal);
            Txt(KindName(b.Kind)+(b.Mode==Gravity.Passive?" · 测试粒子":""),x+55,t+34,12,on?Blue:Dim,w-95);
            Hit(row,"body"+b.Id,()=>SelectBody(b.Id,true),"查看参数与初速度");
            Symbol(R(x+w-46,t+6,32,32),"lock"+b.Id,"target","跟随 "+b.Name,()=>{SelectBody(b.Id,false);ToggleFollow();},View.Follow==b.Id,16);
        }
        if(count==0)Txt("先放置一颗恒星",x+18,y+59,14,Soft);
        if(count>n){
            var y0=y+49+_bodyScroll*50f*n/count;
            Box(R(x+w-6,y0,3,Math.Max(4,n*n*50f/count)),Dim,2);
            Hit(R(x+10,y+11+1+listHeight-65,w-20,9),"listBar",null,"在天体列表上滚动查看更多天体");
        }
        Button(R(x+12,y+listHeight-50,112,37),"add","添加天体",()=>Modal("add"),true,"plus","放置单颗天体并预览轨迹   ·   B");
        Button(R(x+132,y+listHeight-50,w-144,37),"compose","组合",OpenBuilder,icon:"orbits",hint:"在所选天体周围生成伴星、行星、卫星或小行星带");
        y+=listHeight+14;
        if(Multi){
            float h=137+45*_sim.Worlds.Length;
            Card(R(x,y,w,h));
            Icon("compare",new(x+25,y+24),18,Blue);
            Txt("平行宇宙",x+42,y+24,15,TextInk,-1,HorizontalAlignment.Left,_bold);
            Right("同步",x+w-18,y+24,12,Blue,72);
            for(int i=0;i<_sim.Worlds.Length;i++){
                int idx=i;
                var g=_sim.Worlds[i];bool on=_sim.Active==i,vis=View.Visible[i];
                var c=vis?GroupColor(g):Dim;
                float t=y+45+45*i;
                var rr=R(x+8,t,w-16,40);
                if(Hover(rr)||on)Box(rr,on?Highlight:Surface,9);
                Mono(g.Name,x+20,t+20,16,c);
                KeyLine(x+42,t+20,31,c,GroupId(g));
                var label=LawLabel(g.Law);
                Txt(label,x+85,t+20,14,on?TextInk:c,84);
                Hit(rr,"world"+i,()=>ChooseWorld(idx),"切换主宇宙，各组仍同步计算。"+ShortLaw(g.Law));
                Symbol(R(x+w-47,t+4,34,32),"vis"+i,vis?"eye":"hide",vis?"隐藏轨迹，保留计算":"显示本组轨迹",()=>View.Visible[idx]=!View.Visible[idx],false,16);
            }
            Switch(x+16,y+h-70,"lastOrbit","只看最近一圈",View.LatestOrbit,()=>View.LatestOrbit=!View.LatestOrbit,w-32,"按各组最近测得的径向周期限制显示，保留全部已采样数据");
            Button(R(x+12,y+h-46,w*.5f-16,34),"groupEdit","对照设置",()=>Modal("compare"),sz:13);
            Button(R(x+w*.5f+4,y+h-46,w*.5f-16,34),"split","同步分屏",()=>{View.Split=true;_page=Page.Compare;},true,sz:13);
        }else if(_sim.Challenge is {} trial){
            GoalCard(x,y,w,trial);
        }else if(_sim.Branches.Count>0&&y+67<_height-135){
            var r=R(x,y,w,58);Card(r,14);
            Icon("branch",new(x+27,y+29),19,Lilac);
            Txt(_sim.Now.Title,x+47,y+19,14,TextInk,w-80);
            Txt($"分支 {_sim.Now.Line}   ·   共 {_sim.Branches.Count+1} 条时间线",x+47,y+40,12,Dim,w-73);
            Icon("right",new(x+w-19,y+29),14,Soft);
            Hit(r,"branchCard",()=>Modal("timeline"),"查看或切换保留分支");
        }
    }
    private void Transport()
    {
        float y=_height-126,w=Math.Clamp(_width-506,752,846),x=CX-w/2;
        bool replay=_sim.Reviewing;
        Card(R(x,y,w,108),19);
        Symbol(R(x+12,y+8,34,35),"reset","reset","回到最早保留步   ·   R",JumpStart);
        Symbol(R(x+48,y+8,34,35),"back","previous","回看上一步   ·   ←",BackStep);
        var play=R(x+87,y+6,40,40);
        DrawCircle(play.GetCenter(),20,Hover(play)?PressedBlue:ActionBlue,true,-1,true);
        Icon(_paused?"play":"pause",play.GetCenter(),20,White);
        Hit(play,"play",TogglePlay,!_paused?"暂停   ·   空格":replay?"沿原记录播放，到最新时自动暂停   ·   空格":"播放   ·   空格");
        Symbol(R(x+132,y+8,34,35),"step","step","向前一步   ·   →",Step);
        Stroke(x+175,y+13,x+175,y+39,Line);
        Symbol(R(x+181,y+10,32,32),"slower","minus","减慢   ·   [",()=>Speed(-1),false,15);
        var rate=R(x+214,y+10,88,32);Box(rate,Hover(rate)?Highlight:Surface,8);
        Mid(Num(_sim.Speed,4)+" T/s",rate,13,TextInk,_mono);
        Hit(rate,"speed",()=>Numeric("模拟速度  ·  T/s",_sim.Speed,v=>_sim.Speed=v,.000001,1e5,"每秒钟推进的模拟时间。固定步长保持不变。"));
        Symbol(R(x+303,y+10,32,32),"faster","plus","加快   ·   ]",()=>Speed(1),false,15);
        Stroke(x+342,y+13,x+342,y+39,Line);
        string label=_filmStep?"逐帧":Seeking?"定位中":replay?_paused?"回看":"回放中":_paused?"已暂停":"模拟中";
        var badge=R(x+357,y+9,60,32);
        Box(badge,replay||_paused?Cream:Highlight,9);
        Mid(label,badge,13,replay||_paused?Gold:Blue,_bold);
        float tools=x+w-(replay?234:_alarm!=null?243:119);
        var clock=R(x+426,y+7,tools-x-434,36);
        int digits=clock.Size.X>162?9:6;
        string now=Clock(W.Time,digits);
        while(digits>3&&TextSize(now,14,_mono)>clock.Size.X-3)now=Clock(W.Time,--digits);
        Txt(now,clock.Position.X,y+25,TextSize(now,16,_mono)>clock.Size.X-3?14:16,TextInk,clock.Size.X,HorizontalAlignment.Left,_mono);
        Hit(clock,"clockInput",JumpTimeInput,"按时刻定位到最近的完整步");
        if(replay){
            Button(R(tools,y+8,87,36),"goLive","回到最新",GoLatest,true,hint:"回到原记录的末尾   ·   End");
            Button(R(tools+94,y+8,88,36),"doBranch","创建分支",BranchHere,icon:"branch",hint:"从当前时刻独立演化，保留原时间线",sz:13);
            Symbol(R(tools+187,y+8,36,36),"timeline","history","时间线、事件与自动暂停   ·   L",()=>Modal("timeline"));
        }else{
            if(_alarm!=null)Button(R(tools,y+8,118,36),"armed",_alarm.Label,OpenAlarm,true,"clock",sz:12);
            Button(R(x+w-116,y+8,100,36),"timeline","时间线",()=>Modal("timeline"),icon:"history",hint:"查看事件、自动暂停与分支   ·   L");
        }
        RulerBar(x+22,y+68,w-44);
    }
    private void RulerBar(float sx,float sy,float len)
    {
        var (first,last)=Ruler;
        float Fraction(double t)=>last<=first?0:(float)Math.Clamp((t-first)/(last-first),0,1);
        double time=PendingClock??W.Time;
        float cursor=sx+Fraction(time)*len;
        var r=R(sx-7,sy-11,len+14,23);
        Box(R(sx,sy-2,len,4),TrackFill,2);
        for(int i=0;i<=40;i++){
            float t=sx+len*i/40;
            Stroke(t,sy-3,t,sy-(i%5==0?9:5),i%5==0?TrackFill:Line);
        }
        if(last>first){
            Box(R(sx,sy-2,cursor-sx,4),ActionBlue,2);
            EventMarkers(sx,sy,len,first,last);
            if(Hover(r)||_drag=="seek"){
                float xx=Math.Clamp(_mouse.X,sx,sx+len);
                var tag=R(Math.Clamp(xx-95,sx-8,sx+len-182),sy-116,190,38);
                double target=first+(xx-sx)/len*(last-first);
                Box(tag,White,11,SelectedEdge);Icon("history",new(tag.Position.X+21,tag.GetCenter().Y),16,Blue);
                Mid(Clock(_drag=="seek"&&!Seeking?W.Time:target,9),R(tag.Position.X+35,tag.Position.Y,146,38),14,Blue,_bold);
                if(_drag!="seek")DrawCircle(new(xx,sy),4,ActionBlue,true,-1,true);
            }
            Hit(r,"seek",null,"拖动回放   ·   滚轮缩放时间轴   ·   双击还原",SeekFraction);
        }
        var pt=new Vector2(cursor,sy);
        if(_drag=="seek"||Hover(r))DrawCircle(pt,12,Alpha(Sun,.25f),true,-1,true);
        DrawCircle(pt,8,White,true,-1,true);DrawCircle(pt,6.5f,Sun,true,-1,true);
        DrawCircle(pt,2.5f,White,true,-1,true);
        Txt(Clock(first,6),sx,sy+22,12,Dim,len*.22f);
        Right((_zoomRange!=null?"局部   ":"最新   ")+Clock(last,7),sx+len,sy+22,12,Dim,len*.25f);
        string info="第 "+W.Steps+" 步";
        if(_zoomRange!=null)info+="     ·     双击时间轴还原";
        else if(_filmStep)info+="     ·     30 帧/秒";
        else if(_drag=="seek"||Seeking)info+="     ·     "+(Seeking?"定位中   Esc 取消":"松手停在这里");
        else if(_sim.Reviewing)info+=" / "+History.Steps+"     ·     空格回放原记录";
        else if(!_paused)info+="     ·     实际 "+Num(_actualRate,3)+" T/s";
        else info+=last>first?"     ·     拖动回看":"     ·     播放后可拖动回看";
        var details=R(sx+len*.25f,sy+12,len*.5f,21);
        Mid(info,details,12,_sim.Reviewing?Blue:Dim);
        Hit(details,"stepInput",JumpStepInput,"按计算步定位");
    }
    private void HudScale()
    {
        float y=_height-49;
        double dx=92/_q.Pixels;
        double base10=Math.Pow(10,Math.Floor(Math.Log10(dx)));
        double dist=base10*(dx/base10>=5?5:dx/base10>=2?2:1);
        float pixels=(float)(_q.Pixels*dist);
        Stroke(28,y,28+pixels,y,Starlight,1.5f);Stroke(28,y-5,28,y+5,Starlight);Stroke(28+pixels,y-5,28+pixels,y+5,Starlight);
        Txt(Dist(dist,4),28,y-20,13,Starlight,223);
        Txt(FrameLabel+(View.TrueSize?"  ·  真实半径":"  ·  视觉放大"),28,y+20,12,CaptionInk,231);
        Hit(R(18,y-42,216,77),"units",()=>Modal("units"),"切换单位、观察参考系与视觉尺度");
        float right=_width-28;
        Right(Qualities[View.Quality]+(_frames>100?"   /   "+Engine.GetFramesPerSecond()+" FPS":""),right,y+18,12,CaptionInk,215);
        if(_page!=Page.Studio){
            var r=R(right-185,y-44,185,42);
            if(Hover(r))Box(r,Night,8);
            Right("右键旋转   滚轮缩放   F1 帮助",right,y-17,12,Starlight,200);Hit(r,"gestures",()=>Modal("help"));
        }
    }
}
