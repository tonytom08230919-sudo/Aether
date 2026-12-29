using Aether.Physics;
using Godot;
namespace Aether;

public partial class Main
{
    private int _historyTab,_eventFilter,_editPage;
    private SimEvent? _focused;
    private SimEvent? _leadFor;
    private double? _leadTime;
    private double? AvailableLead(SimEvent item)
    {
        if(ReferenceEquals(_leadFor,item))return _leadTime;
        _leadFor=item;_leadTime=null;
        if(item.Impact!=null&&item.Before>History.Frames[0].Time){
            try{_leadTime=_sim.LeadTime(item);}
            catch(SimulationFault){/* The pinned pre-impact step can still be used. */}
        }
        return _leadTime;
    }
    private SimEvent[] _historyEvents=[];
    private static int EventClass(SimEvent item)=>item.ContactEvent||item.Kind=="近遇"?1:
        item.Kind is "近心点" or "远心点" or "捕获" or "公转" or "逃逸"?2:3;
    private static Color EventInk(SimEvent item)=>item.Kind=="失稳"?Rose:item.ContactEvent?Gold:
        item.Kind is "编辑" or "外观" or "步长"?Lilac:Sky;
    private static string EventLabel(SimEvent e)=>e.Kind=="公转"?"整圈":e.Kind;
    private void OpenHistory()
    {
        _historyTab=_eventFilter=_branchPage=_eventPage=_editPage=0;_leadFor=null;
        RefreshEvents();ResetAlarmForm();
    }
    private void RefreshEvents(SimEvent? focus=null)
    {
        _historyEvents=HistoryWorld.Events.Where(e=>_eventFilter==0||EventClass(e)==_eventFilter)
            .Reverse().OrderByDescending(e=>e.Time).ToArray();
        _focused=focus??_historyEvents.FirstOrDefault();
        _eventPage=_focused==null?0:Math.Max(0,Array.IndexOf(_historyEvents,_focused)/7);
    }
    private void ShowEvent(SimEvent e)
    {
        Modal("timeline");_historyTab=1;RefreshEvents(e);
    }
    private void EventPage(int page)
    {
        _eventPage=Math.Clamp(page,0,Math.Max(0,(_historyEvents.Length-1)/7));
        _focused=_historyEvents.ElementAtOrDefault(_eventPage*7);
    }
    private void ScrollHistory(int dir)
    {
        if(_historyTab==1)EventPage(_eventPage-dir);
        else if(_historyTab==2)_editPage=Math.Clamp(_editPage-dir,0,Math.Max(0,(History.BeforeEdits.Count-1)/7));
        else _branchPage=Math.Clamp(_branchPage-dir,0,Math.Max(0,(_sim.Branches.Count-1)/6));
    }
    private void EventMarkers(float x,float y,float width,double start,double end)
    {
        var events=HistoryWorld.Events;
        float last=float.MaxValue;
        for(int i=events.Count-1;i>=0&&i>=events.Count-256;i--){
            var e=events[i];if(e.Time<start||e.Time>end)continue;
            float px=x+width*(float)((e.Time-start)/(end-start));
            if(last-px<10&&!e.ContactEvent)continue;
            bool major=e.ContactEvent||e.Kind=="失稳";
            var c=e.ContactEvent?Sun:EventInk(e);
            Stroke(px,y-9,px,y-3,c,1.7f);
            if(major){
                DrawCircle(new(px,y-13),4,c,true,-1,true);
                Hit(R(px-7,y-22,14,11),"pinEvent"+i,()=>ShowEvent(e),EventLabel(e)+"   "+Clock(e.Time)+"   ·   查看记录");
            }
            last=px;
        }
    }
    private void LastEventCard(float x,float y,float w)
    {
        var e=W.Events.LastOrDefault(s=>s.ContactEvent||s.Kind is "失稳" or "捕获" or "逃逸");
        if(e==null||e.Time<History.Frames[0].Time)return;
        var r=R(x,y,w,76);Card(r,14);
        Color c=EventInk(e);
        Icon("history",new(x+25,y+24),18,c);
        Txt("最近事件  ·  "+EventLabel(e),x+43,y+24,15,c,w-121,HorizontalAlignment.Left,_bold);
        Icon("right",new(x+w-24,y+24),16,Soft);
        Txt(e.Note,x+18,y+52,13,Soft,w-35);
        Hit(r,"lastEvent",()=>ShowEvent(e),"查看事件详情与回溯选项");
    }
    private void JumpTimeInput()
    {
        var factor=Units.TimeFactor;
        Numeric("定位时刻  ·  "+Units.Time,Math.Max(W.Time,History.Frames[0].Time)*factor,n=>{
            SeekTime(n==History.Time*factor?History.Time:n/factor);
        },History.Frames[0].Time*factor,History.Time*factor,
            "可定位 "+Clock(History.Frames[0].Time,9)+" 到 "+Clock(History.Time,9)+"，取不晚于所填时刻的完整步。");
    }
    private void JumpStepInput()
    {
        long start=History.Frames[0].Worlds[0].Steps;
        Numeric("定位计算步",Math.Max(W.Steps,start),n=>{
            if(Math.Truncate(n)!=n)throw new ArgumentException("请输入整数步号。");
            SeekStep((long)n);
        },start,History.Steps,$"可定位第 {start} 至 {History.Steps} 步。步长变化不会改变步号。");
    }
    private void TimelineDialog()
    {
        var (x,y,w)=Dialog("时间线",990,702,"拖动底部时间轴回看，按空格沿原记录播放。只有主动创建分支，才会从选定时刻独立演化。");
        Segments(R(x,y+101,554,46),"history",["平行分支","事件记录","编辑前快照","自动暂停"],_historyTab,n=>_historyTab=n);
        if(_historyTab==1&&Multi)Right("当前主宇宙   "+W.Name+" 组",x+w,y+124,15,GroupColor(W),220);
        else Button(R(x+w-179,y+103,179,42),"branchNow","在此创建分支",BranchHere,icon:"branch");
        if(_historyTab==0)BranchList(x,y+170,w);
        if(_historyTab==1)EventList(x,y+170,w);
        if(_historyTab==2)EditList(x,y+170,w);
        if(_historyTab==3)AlarmPanel(x,y+170,w);
        Stroke(x,y+615,x+w,y+615,Line);
        if(_historyTab==0){
            Pages(x,y+640,_branchPage,(_sim.Branches.Count+5)/6,n=>_branchPage=n);
            if(_sim.Branches.Count>0)Button(R(x+176,y+637,164,40),"prune","另存并精简历史",()=>{
                SaveAs(_sim.Title,()=>{_sim.Branches.Clear();_changed=true;Notice("完整历史已存入收藏，当前工程仅保留主时间线。");});
            },hint:"将完整存档留在收藏中，当前副本只保留主时间线");
        }else if(_historyTab==1)Pages(x,y+640,_eventPage,(_historyEvents.Length+6)/7,EventPage);
        else if(_historyTab==2)Pages(x,y+640,_editPage,(History.BeforeEdits.Count+6)/7,n=>_editPage=n);
        Button(R(x+w-467,y+637,136,40),"stepInput","按步定位",JumpStepInput,icon:"step");
        Button(R(x+w-319,y+637,149,40),"timeInput","按时刻定位",JumpTimeInput,icon:"clock");
        if(_sim.Reviewing)Button(R(x+w-158,y+637,158,40),"goLive","回到最新",GoLatest,true,"history");
        else Button(R(x+w-158,y+637,158,40),"resetTimeline","回到起点",JumpStart,icon:"reset");
    }
    private void BranchList(float x,float y,float w)
    {
        void Item(Timeline t,float top,int index)
        {
            bool here=index<0;
            var r=R(x,top,w,53);float center=r.GetCenter().Y;
            Box(r,here?Highlight:Hover(r)?Highlight:Surface,11,here?Alpha(Blue,.22f):Edge);
            var tint=here?Blue:Lilac;
            Icon("branch",new(x+23,center),18,tint);
            Mono("#"+t.Line,x+44,center,15,tint,55);
            Txt(t.Title,x+90,center,15,TextInk,274,HorizontalAlignment.Left,_bold);
            if(t.ParentLine>0)Txt("从 #"+t.ParentLine+" 分出",x+371,center,13,Dim,132);
            var world=t.Worlds[here?_sim.Active:t.SavedActive];
            Txt($"{t.Worlds.Length} 组   /   {world.Bodies.Count} 颗天体",x+507,center,14,Soft,173);
            Right(Clock(t.Time,8),x+w-114,center,15,Soft,174);
            if(here){
                Tag("当前",x+w-94,center,Blue);
                Symbol(R(x+w-39,center-17,32,34),"renameBranch","edit","重命名当前分支",()=>EditText("分支名称",t.Title,s=>{
                    if(s.Length==0)throw new ArgumentException("请输入分支名称。");
                    t.Title=_sim.Now.Title=s;_changed=true;
                },max:48));
            }else{
                Right("切换",x+w-42,center,14,Sky,55);
                Icon("right",new(x+w-23,center),15,Sky);
                Hit(r,"switch"+index,()=>{_sim.SwitchTimeline(index);OnBranch(continuePractice:true);});
            }
        }
        Item(History,y,-1);
        for(int i=0;i<6;i++){
            int j=i+_branchPage*6;if(j>=_sim.Branches.Count)break;
            Item(_sim.Branches[j],y+65+i*61,j);
        }
        if(_sim.Branches.Count==0){
            MiniOrbit(new(x+w/2,y+182),1.8f,3,Lilac);
            Mid("还没有其他时间线",R(x,y+252,w,40),19,TextInk,_bold);
            Mid("可以复制当前时刻，或从一条事件记录出发，试试改变初速度。",R(x,y+300,w,34),15,Soft);
            Button(R(x+w/2-89,y+360,178,41),"goEvents","查看事件记录",()=>_historyTab=1,true,"history");
        }else if(_sim.Branches.Count<=3)LineagePlot(x,y+246,w);
    }
    private void LineagePlot(float x,float y,float w)
    {
        var list=_sim.Branches.Append(History).OrderBy(t=>t.Line).ToArray();
        double first=list.Min(t=>t.Frames[0].Time),last=list.Max(t=>t.Time);
        if(last<=first)return;
        var area=R(x,y,w,182);Box(area,Sheet,13,Edge);
        Txt("时间线对照",x+20,y+25,15,TextInk,130,HorizontalAlignment.Left,_bold);
        Txt("竖线表示分支起点，金色圆点表示实体接触。",x+151,y+25,13,Dim,w-193);
        float a=x+97,len=w-133;
        float Point(double time)=>a+len*(float)Math.Clamp((time-first)/(last-first),0,1);
        float Baseline(int i)=>y+63+80*i/(list.Length-1);
        for(int i=0;i<list.Length;i++){
            var t=list[i];float row=Baseline(i);
            Color ink=t==History?Blue:Lilac;
            Mono("#"+t.Line,x+23,row,14,ink,67);
            float start=Point(t.Frames[0].Time);
            Stroke(a,row,a+len,row,Line);
            int parent=Array.FindIndex(list,p=>p.Line==t.ParentLine);
            if(parent>=0)Stroke(start,Baseline(parent),start,row,Alpha(ink,.65f),1.4f);
            Stroke(start,row,Point(t.Time),row,ink,2.2f);
            DrawCircle(new(start,row),4.2f,ink,true,-1,true);
            DrawCircle(new(Point(t.Time),row),4.5f,ink,true,-1,true);
            var world=t.Worlds[t==History?_sim.Active:t.SavedActive];
            foreach(var e in world.Events.Where(e=>e.ContactEvent&&e.Time>=t.Frames[0].Time).TakeLast(64))
                DrawCircle(new(Point(e.Time),row),5,Gold,true,-1,true);
            if(t!=History){
                int at=_sim.Branches.IndexOf(t);
                Hit(R(x+8,row-11,w-16,22),"track"+at,()=>{_sim.SwitchTimeline(at);OnBranch(continuePractice:true);},"切换到 "+t.Title);
            }
        }
        Txt(Clock(first),a,y+165,12,Dim);
        Right(Clock(last),a+len,y+165,12,Dim,190);
    }
    private void EditList(float x,float y,float w)
    {
        var edits=History.BeforeEdits;
        Txt("选择一项回看修改之前的天体和定律。按 End 可随时返回最新记录。",x,y+19,14,Soft,w);
        if(edits.Count==0)Mid("还没有编辑记录",R(x,y+85,w,221),18,Dim);
        for(int i=0;i<7;i++){
            int j=edits.Count-1-(_editPage*7+i);if(j<0)break;
            var item=edits[j];var rr=R(x,y+50+55*i,w,47);float t=rr.GetCenter().Y;
            Box(rr,Hover(rr)?Highlight:Surface,10,Edge);
            Txt(item.Description,x+17,t,15,TextInk,w-364);
            Right(Clock(item.Time,8),x+w-159,t,15,Soft,195);
            Right("回看修改前",x+w-41,t,14,Blue,128);
            Icon("history",new(x+w-22,t),16,Blue);
            Hit(rr,"restore"+j,()=>RestoreEdit(j));
        }
    }
    private void EventList(float x,float y,float w)
    {
        Segments(R(x,y,414,42),"eventType",["全部","接触","轨道","操作 / 异常"],_eventFilter,i=>{_eventFilter=i;RefreshEvents();});
        if(_historyEvents.Length==0){
            MiniOrbit(new(x+w*.5f,y+187),1.6f,0,Blue);
            Mid("这类事件尚未发生",R(x,y+250,w,41),19,TextInk,_bold);
            Mid("先运行模拟，或切换分类。轨道转折点和整圈按观测台跟踪的天体计算。",R(x,y+292,w,41),14,Soft);
            return;
        }
        for(int i=0;i<7;i++){
            int j=i+_eventPage*7;if(j>=_historyEvents.Length)break;
            var e=_historyEvents[j];
            var row=R(x,y+57+53*i,414,48);
            bool on=e==_focused;
            if(on||Hover(row))Box(row,on?Highlight:Surface,10);
            float h=row.GetCenter().Y;
            var ink=EventInk(e);
            DrawCircle(new(x+18,h),4,ink,true,-1,true);
            Txt(EventLabel(e),x+34,h,15,ink,80);
            Txt(Clock(e.Time,8),x+123,h,14,on?TextInk:Soft,165);
            Right(e.Step>=0?"步 "+e.Step:"历史",x+381,h,13,Dim,112);
            if(on)Icon("right",new(x+395,h),14,Blue);
            Hit(row,"event"+j,()=>_focused=e,e.Note);
        }
        if(_focused==null)return;
        var item=_focused;var c=EventInk(item);
        x+=437;w-=437;
        Box(R(x,y,w,428),Sheet,15,Edge);
        x+=21;w-=42;
        Txt(EventLabel(item),x,y+32,20,c,w-200,HorizontalAlignment.Left,_bold);
        Right(Clock(item.Time,10),x+w,y+32,16,TextInk,202);
        TextBlock(item.Note,x,y+76,w,15,TextInk,23,3);
        if(item.Impact is {} hit){
            string ids=string.Join("、",hit.Products.Select(id=>"#"+id));
            Txt($"#{item.A}  +  #{item.B}   →   {ids}",x,y+119,14,Soft,w);
            Stroke(x,y+146,x+w,y+146,Line);
            Row(x,y+169,w,"碰前法向速率",Vel(hit.NormalSpeed),"");
            Row(x,y+200,w,"平动动能变化",Num(hit.KineticChange,6)+" ML²/T²","",ink:Gold);
            Row(x,y+231,w,"质量偏差",Mass(hit.MassChange),"");
            Row(x,y+262,w,"动量偏差",Num(hit.MomentumChange,4)+" ML/T","");
            Row(x,y+293,w,"总角动量偏差",Num(hit.AngularChange,4)+" ML²/T","",hint:"包含自转，按碰撞瞬间参与的天体计算");
        }else{
            string msg=item.Kind switch{
                "失稳" or "接触暂停"=>"已保留最后一个共同有效步。可回到这个时刻调整定律或步长，再继续运行。",
                "逃逸" or "捕获"=>ParameterHint("binding"),
                "近遇"=>"球心距达到物理半径和的三倍。靠近时引力可能迅速变化，请复核步长。",
                "编辑" or "步长" or "外观"=>"每次调整都独立记录。即使暂停时改了多项，也能分别回到某一次修改之前或之后。",
                _=>"事件时刻可能位于两个计算步之间。回溯会使用已提交的完整步，原时间线和事件仍保留。"
            };
            ShowFacts(x,y+184,w,"怎样理解这一刻",msg,Sky);
        }
        if(!History.CanVisit(_sim.Active,item)){
            Txt("该事件在可回溯范围外，请切换至原分支。",x,y+367,14,Gold,w);return;
        }
        bool impact=item.Impact!=null;
        if(AvailableLead(item) is {} lead){
            Button(R(x,y+323,w,39),"changeCourse", "创建分支，提前调速   ·   "+Clock(lead,6),()=>{
                bool inLesson=_lesson==Lesson.Impact&&History.Line==_impactLine&&item.Kind=="合并";
                _sim.RequireBranchSlot();
                var start=History.AtTime(lead);
                _sim.Display(start);_sim.BranchHere("相遇前 · 调整初速度");OnBranch(continuePractice:inLesson);
                if(W.Bodies.Any(b=>b.Id==item.B))View.Selected=item.B;
                _panel=Inspector.Body;
                Notice("已保留原路线。现在可以修改初速度。");
            },icon:"branch",primary:true);
        }else Txt("回溯后保留现有时间线",x,y+339,14,Blue,w);
        if(item.EditEvent){
            Button(R(x,y+374,w/2-5,37),"editBefore","这次修改前",()=>SeekEvent(item,true),true,"previous");
            Button(R(x+w/2+5,y+374,w/2-5,37),"editAfter","这次修改后",()=>SeekEvent(item,false),icon:"step");
        }else if(item.After==item.Before&&item.Before!=null){
            Button(R(x,y+374,w,37),"eventAt","回看这一步",()=>SeekEvent(item,true),true,"history");
        }else{
            Button(R(x,y+374,w/2-5,37),"eventBefore",impact?"接触前一步":"事件前一步",()=>SeekEvent(item,true),true,"previous");
            Button(R(x+w/2+5,y+374,w/2-5,37),"eventAfter",impact?"接触后的状态":"事件后的状态",()=>SeekEvent(item,false),icon:"step");
        }
    }
}
