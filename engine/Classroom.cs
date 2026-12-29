using Aether.Physics;
using Godot;
namespace Aether;

public partial class Main
{
    private LabCard _card=Laboratory.Cards[0];
    private int _choice,_reading;
    private bool _classPlanar=true,_tutor;
    private LabSession? _previousLab;
    private double? _inspectionTime;
    private string _classReturn="";
    private static readonly LabCard[] Classics=Laboratory.Cards.Where(c=>c.Group>0&&c.Id!="triangle").ToArray();
    private static readonly LabCard[] Exercises=Laboratory.Cards.Where(c=>c.IsLaw).ToArray();

    private void OpenClass(string id="",bool? planar=null)
    {
        _classReturn=_modal is "library" or "help" or "results"?_modal:"";
        _classPlanar=planar??(_sim.Lab!=null?W.Planar:true);
        Modal("class");
        string key=id==""?_sim.Lab?.Id??Laboratory.Cards.FirstOrDefault(c=>c.Id==_sim.Scenario)?.Id??"ellipse":id;
        if(id==""&&_sim.Lab==null&&key==_sim.Scenario)_classPlanar=W.Planar;
        ChooseClass(Laboratory.Card(key),_sim.Lab?.Id==key?_sim.Lab.Choice:0);
    }
    private void ChooseClass(LabCard card,int choice=0)
    {
        _card=card;_choice=choice;
        PrepareDiagram();
    }
    private void StartClass()
    {
        var previous=_sim.Lab;
        var prior=previous is {Ready:true}&&previous.Id==_card.Id&&previous.Samples.Count>1?previous:null;
        if(prior!=null&&_classPlanar!=W.Planar)prior=null;
        void Start(){
            RememberIntroduction();
            var e=Laboratory.Create(_card.Id,_choice,_classPlanar);
            Load(e);_previousLab=prior;
            _resume=false;_toast="";
        }
        if(NeedsSave(replacing:true))AutoSaveThen(Start);else Start();
    }
    private void RestoreClass()
    {
        StopDiagram();_previousLab=null;_inspectionTime=null;
        _tutor=_sim.Lab is {Hidden:false};
        if(_sim.Lab is not {} lab)return;
        _reading=lab.Card.Plot;
        _page=Page.Universe;
    }
    private void CloseClass()
    {
        _tutor=false;
        if(_sim.Lab is {Ready:false})_sim.Lab=null;
        else if(_sim.Lab is {} current)current.Hidden=true;
        _panel=Multi?Inspector.Law:Inspector.Body;
    }
    private void ClassBook()
    {
        var (x,y,w)=Dialog("实验手册",1096,742,"先选一个问题，再改变一项参数。开始时会保存上次实验的未保存修改。");
        Segments(R(x+w-510,y+23,274,40),"collection",["经典实验  ·  10","定律入门  ·  3"],_card.IsLaw?1:0,n=>{
            if(_card.IsLaw!=(n==1))ChooseClass(n==0?Classics[0]:Exercises[0]);
        });
        Segments(R(x+w-224,y+23,179,40),"classDim",["二维运动","三维运动"],_classPlanar?0:1,n=>{
            if(_classPlanar!=(n==0)){_classPlanar=n==0;PrepareDiagram();}
        });
        if(_sim.Lab is {Hidden:true} current&&current.Id==_card.Id)
            Button(R(x+149,y+24,155,37),"resumeLab","查看当前记录",()=>{
                _classReturn="";Dismiss(false);current.Hidden=false;_tutor=true;_page=Page.Universe;SeeLabResults();
            },true,"chart");
        Stroke(x,y+96,x+w,y+96,Line);
        var cards=_card.IsLaw?Exercises:Classics;
        float top=y+118;
        for(int i=0;i<cards.Length;i++){
            var c=cards[i];bool on=c==_card||c.Group==4&&_card.Group==4;
            float t=top+51*i;var item=R(x,t,212,44);
            if(on||Hover(item))Box(item,on?Highlight:Surface,11,on?Alpha(Blue,.2f):default);
            Mono((i+1).ToString("00"),x+12,t+22,13,on?Blue:Dim,28);
            Txt(c.Group==4?"三体的两种构型":c.Title,x+45,t+22,15,on?TextInk:Soft,157,
                HorizontalAlignment.Left,on?_bold:_normal);
            if(on)Box(R(x,t+11,3,22),Blue,1);
            Hit(item,"class_"+c.Id,()=>ChooseClass(c));
        }
        if(_card.IsLaw){
            float b=top+189;
            Stroke(x,b,x+205,b,Line);
            Txt("怎样做对照",x+8,b+35,16,Blue,189,HorizontalAlignment.Left,_bold);
            TextBlock("两组从同一条轨道出发。保留 A 组，把新规则只加在 B 组。\n\n每项练习都能手动输入，也可以用示例检查设置。\n\n应用后再播放，两组会在相同的一步停下。",x+8,b+76,185,14,Soft,23,12);
        }
        float a=x+251,col=w-251;
        Stroke(x+229,top,x+229,y+624,Line);
        var c0=_card;
        float helpX=x+w-(c0.Group==4?423:164);
        Txt(c0.Title,a,top+17,23,TextInk,helpX-a-9,HorizontalAlignment.Left,_bold);
        Button(R(helpX,top-3,164,40),"explainReadings","读数说明   F1",ExplainReadings,icon:"book",hint:"读懂三项观测量，做一道小题");
        Txt(c0.Question,a,top+55,16,Blue,col);
        if(c0.Group==4)
            Segments(R(x+w-245,top-3,245,40),"shape",["八字形","等边构型"],c0.Id=="eight"?0:1,
                n=>ChooseClass(Laboratory.Card(n==0?"eight":"triangle"),_choice));
        float left=318,bx=a+left+27,bw=col-left-27;
        DrawDiagram(R(a,top+87,left,188));
        Section(bx,top+102,"实验原理","galaxy",Sky);
        TextBlock(c0.Principle,bx,top+139,bw,15,Soft,24,5);
        Section(a,top+309,"操作方法","book",Blue);
        string[] steps=[c0.First,c0.Second,c0.Third];
        for(int i=0;i<3;i++){
            float t=top+347+i*56;
            DrawCircle(new Vector2(a+12,t),12,Alpha(Blue,.12f),true,-1,true);
            Mid((i+1).ToString(),R(a,t-12,24,24),13,Blue,_mono);
            TextBlock(steps[i],a+37,t,left-37,14,TextInk,21,2);
        }
        Section(bx,top+309,"观测目标","target",Gold);
        TextBlock(c0.Watch,bx,top+346,bw,15,TextInk,23,3);
        Box(R(bx-1,top+416,bw+1,87),Surface,12);
        TextBlock(c0.Caution,bx+14,top+438,bw-28,13,Soft,21,3);
        Stroke(x,y+640,x+w,y+640,Line);
        Txt("可改参数",x,y+670,13,Dim,200);
        Txt(c0.Parameter,x,y+698,16,TextInk,225,HorizontalAlignment.Left,_bold);
        Segments(R(a,y+662,385,46),"choice",c0.Choices,_choice,n=>ChooseClass(_card,n));
        Button(R(x+w-335,y+662,133,46),"classBack","返回",Dismiss);
        Button(R(x+w-188,y+662,188,46),"startClass",c0.IsLaw?"进入定律练习":"开始实验",StartClass,icon:"play",primary:true,sz:15);
    }

    private bool GuideActive=>_tutor&&_sim.Lab!=null&&_page==Page.Universe&&_creating==null;
    private bool RequireSetup()
    {
        if(!_tutor||_sim.Lab is not {Ready:false} lab)return false;
        ChooseWorld(1);Modal("rules");_ruleTab=lab.Card.Tab;return true;
    }
    private void SeeLabResults()
    {
        _inspectionTime=null;_readoutPath="";_readingError="";Modal("results");_resume=false;
    }
    private void ClassPanel(float x,float y,float width)
    {
        var lab=_sim.Lab!;var card=lab.Card;
        bool done=W.Steps==lab.Target;
        float w=width-36;
        Card(R(x,y,width,566),18);x+=18;
        Icon("book",new(x+9,y+28),18,Blue);
        Txt(card.IsLaw?"定律入门":$"经典实验   {card.Group:00} / 10",x+29,y+28,14,Blue,w-62);
        Symbol(R(x+w-28,y+11,34,34),"leaveClass","close","结束引导并保留当前轨道",CloseClass);
        Txt(card.Title,x,y+71,19,TextInk,w,HorizontalAlignment.Left,_bold);
        Txt(card.Parameter+"   "+card.Choices[lab.Choice],x,y+104,13,Sky,w);
        Box(R(x,y+130,w,4),Surface,2);
        if(W.Steps>0)Box(R(x,y+130,w*(float)Math.Clamp((double)W.Steps/lab.Target,0,1),4),Blue,2);
        if(!lab.Ready){
            Txt("先设置 B 组",x,y+167,16,TextInk,w,HorizontalAlignment.Left,_bold);
            TextBlock(card.First+" "+card.Second,x,y+204,w,14,Soft,23,5);
            Box(R(x,y+319,w,84),Surface,12);
            TextBlock("A 组已保留。输入框内按 F1 查看提示，或用「填入示例」完成设置。",x+13,y+342,w-26,14,Sky,22,3);
        }else{
            var p=lab.Read(_sim);
            Txt(done?"已到观测终点":_paused?"准备观察":"正在采样",x,y+164,14,done?Blue:Soft,120);
            Right(Num(W.Time,5)+" / "+Num(lab.Target*W.Dt,5)+" T",x+w,y+164,13,Dim,151);
            for(int i=0;i<3;i++){
                int j=i;float t=y+205+35*i;
                Row(x,t,w,card.Quantities[i],WithUnit(p[i],6,card.Units[i]),"labRead"+i,
                    ()=>{_reading=j;SeeLabResults();},"打开观测曲线",i==_reading?Blue:TextInk,true);
            }
            Box(R(x,y+302,w,108),Highlight,12);
            TextBlock(done?card.Watch:card.Question+" "+(card.IsLaw?card.Third:"播放后会在指定观测时刻自动暂停。"),
                x+13,y+325,w-26,14,done?Blue:Sky,21,4);
        }
        var action=!lab.Ready?"设置 B 组定律":done?"查看观测曲线":_paused?"播放并观察":"暂停观察";
        Button(R(x,y+426,w,42),"runClass",action,()=>{
            if(RequireSetup())return;
            if(done)SeeLabResults();else TogglePlay();
        },icon:!lab.Ready?"tune":done?"chart":_paused?"play":"pause",primary:true,sz:15);
        Button(R(x,y+478,w,36),"classAgain",done?"更换参数再试":"实验原理与操作",()=>OpenClass(card.Id),icon:"book");
        var free=R(x,y+519,w,33);
        Mid("结束引导，自由探索",free,13,Hover(free)?TextInk:Dim);
        Hit(free,"classExit",CloseClass);
    }
}
