using Aether.Physics;
using Godot;
namespace Aether;
public partial class Main
{
    private static readonly string[] PanelNames=["物理","天体","显示"];
    private static readonly int[] PanelOrder=[1,0,2];
    private double? _pDrag;
    private bool _lawMore,_viewMore,_placementMore;
    private void RightPanel()
    {
        float x=RightX,y=82,w=RightWidth;
        if(_page==Page.Studio&&_creating==null){StudioPanel(x,y,w);return;}
        if(GuideActive){ClassPanel(x,y,w);return;}
        if(_page==Page.Universe&&_lesson!=Lesson.None){LessonPanel(x,y,w);return;}
        if(_creating!=null){PlacementPanel(x,y,w);return;}
        bool welcome=_welcome&&_panel==Inspector.Body&&_page==Page.Universe;
        float h=welcome?362:_panel switch{
            Inspector.Body=>_sim.Selected==null?242:354,
            Inspector.View=>_viewMore?602:422,_=>_lawMore?574:379};
        Card(R(x,y,w,h),18);
        var bar=R(x+10,y+10,w-54,38);
        Box(bar,Desk,11);
        for(int k=0;k<3;k++){
            int i=PanelOrder[k];float width=(bar.Size.X-6)/3;
            var rect=R(x+13+width*k,y+13,width,32);
            bool on=(int)_panel==i;
            if(on||Hover(rect))Box(rect,on?White:Surface,9,on?Alpha(Sky,.12f):default);
            Mid(PanelNames[i],rect,15,on?Blue:Soft,on?_bold:_normal);
            Hit(rect,"inspector"+i,()=>{_panel=(Inspector)i;_welcome=false;},
                i switch{0=>"引力、碰撞、步长与计算方式",1=>"查看和编辑选中的天体",_=>"参考系、图层与画面质量"});
        }
        Symbol(R(x+w-41,y+12,32,34),"foldRight","right","收起面板",()=>_foldRight=true);
        if(welcome)WelcomePanel(x+18,y+54,w-36);
        else if(_panel==Inspector.Law)LawPanel(x+18,y+54,w-36);
        else if(_panel==Inspector.Body)BodyPanel(x+18,y+54,w-36);
        else VisualPanel(x+18,y+54,w-36);
        if(W.Watch!=null&&!welcome&&y+h+159<_height-128){
            PairCard(x,y+h+14,w);
            if(!Multi&&y+h+248<_height-128)LastEventCard(x,y+h+165,w);
        }else if(Multi&&y+h+164<_height-128)MetricsPanel(x,y+h+14,w);
        else if(!Multi&&!welcome&&y+h+84<_height-128)LastEventCard(x,y+h+14,w);
    }

    private void FindBody()
    {
        EditText("查找天体","",s=>{
            if(string.IsNullOrWhiteSpace(s))throw new ArgumentException("请输入名称或编号。");
            var b=int.TryParse(s.TrimStart('#'),out int id)?W.Bodies.Find(b=>b.Id==id):
                W.Bodies.Find(b=>b.Name.Contains(s,StringComparison.OrdinalIgnoreCase));
            if(b==null)throw new ArgumentException("没有找到对应天体，请检查名称或编号。");
            SelectBody(b.Id,true);
        },"支持名称片段或天体编号，例如 #12。找到后会选中它并定位到列表中的对应行。",80);
    }
    private void MoreSettings(float x,float y,float w,string label,string id,bool open,Action toggle)
    {
        var rect=R(x-5,y-18,w+10,36);
        if(Hover(rect))Box(rect,Surface,8);
        Txt(label,x,y,14,Sky,w-28);
        Icon(open?"up":"down",new(x+w-8,y),15,Sky);
        Hit(rect,id,toggle);
    }
    private void Row(float x,float y,float w,string caption,string value,string key,Action? change=null,string hint="",Color? ink=null,bool plain=false)
    {
        var r=R(x-5,y-16,w+10,32);
        if(Hover(r)&&change!=null)Box(r,Highlight,7);
        float l=Math.Min(w*.6f,TextSize(caption,13)+6);
        Txt(caption,x,y,13,Soft,l);
        var col=ink??(change==null?Soft:TextInk);
        Right(value,x+w-(change==null?0:17),y,14,col,Math.Max(9,w-l-(change==null?0:17)),plain?_normal:_mono);
        if(change!=null)Icon("right",new(x+w-5,y),12,Dim);
        if(change!=null||hint!="")Hit(r,key,change,hint);
    }
    private void Field(float x,float y,float w,string label,string value,string key,Action change,string hint="",Color? ink=null)
    {
        var r=R(x+w-114,y-16,114,32);
        Txt(label,x,y,14,Soft,w-120);
        Box(r,Hover(r)?Highlight:White,8,Hover(r)?Alpha(Blue,.5f):Edge);
        Right(value,x+w-11,y,15,ink??TextInk,96,_mono);
        Hit(R(x,y-17,w,34),key,change,hint==""?"精确输入 "+label:hint);
    }
    private void Section(float x,float y,string label,string icon,Color? color=null)
    {
        Icon(icon,new(x+9,y),18,color??Soft);
        Txt(label,x+25,y,16,TextInk,-1,HorizontalAlignment.Left,_bold);
    }
    private void LawPanel(float x,float y,float w)
    {
        var l=W.Law;var p=_pDrag??l.P;
        Section(x,y+26,"引力与碰撞","galaxy",Blue);
        if(Multi)Right("宇宙 "+W.Name,x+w,y+26,13,GroupColor(W),80);
        else Right(!l.Standard||l.SignedPairs||l.Soft!=0?"扩展模型":l.G<0?"排斥":l.G==0?"无引力":p==2?"平方反比":"幂律",x+w,y+26,13,l.G<=0?Gold:Blue,98);
        Field(x,y+72,w,"引力指数  p",p.ToString("0.000####"),"power",
            ()=>Numeric("引力指数  p",l.P,SetPower,-100,100,ParameterHint("power")),ParameterHint("power"),Blue);
        Txt(l.Formula!=""||l.Curve.Length>0?"p 只控制基础幂律，另有径向乘子。":l.Driven?"按 I 查看功与守恒。":"先用 2。改成 2.001 可观察微小进动。",x,y+105,13,Dim,w);
        Row(x,y+145,w,"碰撞时",CollisionModes[(int)W.Contact],"contacts",OpenContacts,ink:Gold,plain:true);
        Stroke(x,y+170,x+w,y+170,Line);
        MoreSettings(x,y+194,w,"引力常数、距离与步长","lawMore",_lawMore,()=>_lawMore=!_lawMore);
        if(_lawMore){
            Field(x,y+235,w,"引力常数  G",Num(l.G,8),"gravity",()=>Numeric("引力常数  G",l.G,v=>Change(q=>q.Law.G=v,"修改引力常数"),-1e24,1e24,ParameterHint("gravity")),ParameterHint("gravity"));
            Field(x,y+277,w,"参考距离  r₀",Num(l.R0*Units.DistanceFactor,7),"r0",()=>Numeric("参考距离  r₀  ·  "+Units.Distance,l.R0*Units.DistanceFactor,v=>Change(q=>q.Law.R0=v/Units.DistanceFactor,"修改参考距离"),1e-24,1e32,ParameterHint("r0")),ParameterHint("r0"));
            Row(x,y+319,w,"计算步长",Clock(W.Dt,6),"precision",()=>Modal("precision"));
            var r=R(x,y+342,w,38);
            Box(r,Highlight,9,Edge);
            string formula=l.Soft==0?"F = G m₁m₂ / r₀² × (r₀ / r)":"ε > 0    r → √(r² + ε²)";
            if(!l.Standard||l.SignedPairs)Mid("扩展定律    ·    点击查看全部修正",r,14,Gold);
            else if(l.Soft==0){
                float fw=TextSize(formula,15),uf=TextSize(Num(p,6),11);
                float xx=x+(w-fw-uf-2)/2;
                Txt(formula,xx,r.GetCenter().Y,15,TextInk);
                Txt(Num(p,6),xx+fw+1,r.GetCenter().Y-8,11,Blue,54,HorizontalAlignment.Left,_bold);
            }else Mid(formula,r,15,TextInk);
            Hit(r,"formulaInfo",()=>Modal("rules"),"查看完整的力与距离关系");
            Slider(R(x+1,y+382,w-2,16),"pSlide",p,0,4,u=>_pDrag=Math.Round(u*4,3),Blue,"拖动设置 0 到 4 的引力指数，松开生效。上方数值支持精确输入。");
            y+=181;
        }
        Button(R(x,y+224,w*.61f,37),"fullLaw","全部定律",()=>Modal("rules"),false,"tune","引力公式、作用范围、外场和手绘曲线");
        Button(R(x+w*.64f,y+224,w*.36f,37),"computation",W.Tree?"树近似":"算力",Processing,W.Tree,hint:"算力与精度、星团生成与误差复核   ·   K");
        Button(R(x,y+270,w,37),"compare",Multi?"分析同步结果":"创建四组对照",()=>{if(Multi)Navigate(Page.Analysis);else Modal("compare");},true,"compare");
    }
    private void SetPower(double p)
    {
        if(W.Tree&&p!=2)throw new ArgumentException("请先按 K 切换到逐对直接计算，树近似只支持 p = 2。");
        Change(q=>q.Law.P=p,"p = "+Num(p,9));
        if(p>=3)Notice("p ≥ 3 时，牛顿式稳定近圆轨道条件已不成立。请密切检查步长。",5);
    }
    private void MetricsPanel(float x,float y,float w)
    {
        Card(R(x,y,w,147));
        x+=17;w-=34;
        Section(x,y+26,Multi?"同步测量":"计算监测","chart",Sky);
        Symbol(R(x+w-29,y+11,34,32),"analytics","right","打开实验分析",()=>Navigate(Page.Analysis),false,16);
        if(Multi){
            int n=CommonIndex();
            Row(x,y+58,w,"共同近心序号",n<0?"—":"#"+n,"");
            Row(x,y+90,w,"相对 "+_sim.Worlds[0].Name+" 位置差",Dist(Difference(W,true),4),"");
            Row(x,y+121,w,"累计进动",SharedOrbitStart?DriftText(W,n):"起点不同","",ink:GroupColor(W),plain:true);
        }else{
            Row(x,y+57,w,"固定步长",Clock(W.Dt,5),"precision",()=>Modal("precision"));
            var m=W.Measure();double err=Math.Abs(W.Orbit.RelativeError(m));
            Row(x,y+90,w,"归一能量差",double.IsFinite(err)?Num(err,3):"不适用","metricInfo",()=>Navigate(Page.Analysis),"以起始动能与势能绝对值之和归一化，不能单独判定进动误差",!double.IsFinite(err)||err>1e-4?Gold:Blue,!double.IsFinite(err));
            Row(x,y+121,w,"碰撞规则",CollisionModes[(int)W.Contact],"contacts",()=>Modal("rules"),plain:true);
        }
    }
    private void BodyPanel(float x,float y,float w)
    {
        if(_sim.Selected is not { } b){
            Section(x,y+32,"从一颗恒星开始","star",Gold);
            TextBlock("点击画布放置恒星，再到它身边加入一颗行星。系统可帮你估算圆轨道速度。",x,y+73,w,14,Soft,22,3);
            Button(R(x,y+130,w,39),"emptyAdd","放置恒星",()=>Place(Kind.Star),true,"plus");return;
        }
        Disc(b,new(x+27,y+46),21);
        Txt(b.Name,x+70,y+34,19,TextInk,w-108,HorizontalAlignment.Left,_bold);
        Txt(KindName(b.Kind)+"   ·   "+Modes[(int)b.Mode],x+70,y+61,13,Dim,w-66);
        Symbol(R(x+w-31,y+17,32,35),"editBody","edit","编辑名称和属性",()=>BodyEditor(b));
        Button(R(x,y+93,w*.48f,36),"viewClose","近观",()=>Near(b),icon:"target",hint:"靠近这颗天体，按 Home 回到全景");
        Button(R(x+w*.52f,y+93,w*.48f,36),"followBody",View.Follow==b.Id?"解除跟随":"跟随",ToggleFollow,View.Follow==b.Id,icon:View.Follow==b.Id?"":"camera",hint:"让镜头随这颗天体移动");
        Row(x,y+160,w,"质量",Mass(b.Mass),"bodyMass",()=>BodyEditor(b,tab:0));
        Row(x,y+196,w,"速度",Vel(b.U.Length),"bodyU",()=>BodyEditor(b,tab:1));
        Stroke(x,y+224,x+w,y+224,Line);
        Button(R(x,y+243,w*.54f-4,39),"editSelected","编辑天体",()=>BodyEditor(b),true,"edit");
        Button(R(x+w*.54f+4,y+243,w*.46f-4,39),"readings","观测台",Readings,icon:"chart",hint:"查看位置、速度、受力与轨道要素");
    }
    private void VisualPanel(float x,float y,float w)
    {
        Section(x,y+27,"观察方式","camera",Blue);
        Row(x,y+65,w,"参考系与单位",FrameLabel,"frame",()=>Modal("units"),plain:true);
        Row(x,y+102,w,"画面质量",Qualities[View.Quality],"quality",()=>View.Quality=(View.Quality+1)%3,plain:true);
        Stroke(x,y+129,x+w,y+129,Line);
        Switch(x,y+156,"showTracks","已走过的轨迹",View.ShowTracks,()=>View.ShowTracks=!View.ShowTracks,w);
        Switch(x,y+192,"guides","估算轨道",View.ShowPrediction,()=>View.ShowPrediction=!View.ShowPrediction,w);
        Switch(x,y+228,"showVectors","速度与加速度",View.ShowVectors,()=>View.ShowVectors=!View.ShowVectors,w);
        Switch(x,y+264,"labels","天体名称",View.ShowLabels,()=>View.ShowLabels=!View.ShowLabels,w);
        MoreSettings(x,y+300,w,"尺寸、网格与数学视图","viewMore",_viewMore,()=>_viewMore=!_viewMore);
        if(_viewMore){
            Switch(x,y+336,"realSize","真实半径",View.TrueSize,()=>View.TrueSize=!View.TrueSize,w);
            Switch(x,y+372,"grid","坐标网格与质心",View.ShowGrid,()=>View.ShowGrid=!View.ShowGrid,w);
            Switch(x,y+408,"peri","近心方向",View.ShowPeri,()=>View.ShowPeri=!View.ShowPeri,w);
            Switch(x,y+444,"math","数学视图",View.MathMode,()=>View.MathMode=!View.MathMode,w);
            Switch(x,y+480,"showImpacts","接触前轨迹与标记",View.ShowImpacts,()=>View.ShowImpacts=!View.ShowImpacts,w,
                "在质心系或惯性系用虚线标记上一场碰撞前的轨迹。需要开启实际轨迹。");
            y+=180;
        }
        Button(R(x,y+321,w,34),"toStudio","轨迹样式与导出",()=>Navigate(Page.Studio),icon:"star");
    }
}
