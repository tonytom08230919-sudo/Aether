using Aether.Physics;
using Godot;
namespace Aether;

public partial class Main
{
    private int _hostId;
    private Arrangement _recipe=null!;
    private AssemblyPreview? _arranged;
    private string _arrangeError="";
    private bool _arrangeMore;
    private void OpenBuilder()
    {
        _hostId=_sim.Selected?.Mode==Gravity.Mutual?View.Selected:W.Bodies.FirstOrDefault(b=>b.Mode==Gravity.Mutual)?.Id??-1;
        _arrangeMore=false;
        Modal("assemble");
        SuggestFormation(W.Bodies.Find(b=>b.Id==_hostId)?.Kind is null or Kind.Star?Formation.Planets:Formation.Satellites);
    }
    private void SuggestFormation(Formation kind)=>Configure(Arrangement.Suggest(W,_hostId,kind,_seed));
    private void Configure(Arrangement plan)
    {
        _recipe=plan;_arrangeError="";_arranged=null;
        try{_arranged=SystemBuilder.Preview(W,_hostId,plan);}
        catch(Exception ex)when(ex is SimulationFault or ArgumentException or ArithmeticException){_arrangeError=ex.Message;}
    }
    private void WholeNumber(string title,int value,int min,int max,Action<int> update,string key)
    {
        Numeric(title,value,v=>{
            if(Math.Truncate(v)!=v)throw new ArgumentException("请使用整数。");
            update((int)v);
        },min,max,ParameterHint(key));
    }
    private void Builder()
    {
        var d=_recipe;
        var (x,y,w)=Dialog("组合天体",916,686,"选定中心天体，先预览再加入。初速度按牛顿引力估算，多体系统的长期稳定性需要实际运行验证。");
        Segments(R(x,y+99,w,45),"formation",["多星系统","行星系","卫星群","小行星带"],(int)d.Type,i=>SuggestFormation((Formation)i));
        bool belt=d.Type==Formation.Belt;
        float col=363,rx=x+397;
        float p=y+179;
        var parent=W.Bodies.Find(b=>b.Id==_hostId);
        Row(x,p,col,"围绕",parent?.Name??(W.Bodies.Count==0?d.Type==Formation.Satellites?"新建气态行星":"新建恒星":"缺少引力源"),
            "host",W.SourceCount>1?()=>{
                int start=W.Bodies.FindIndex(b=>b.Id==_hostId);
                for(int k=1;k<=W.Bodies.Count;k++){
                    var b=W.Bodies[(start+k)%W.Bodies.Count];
                    if(b.Mode!=Gravity.Mutual)continue;
                    _hostId=b.Id;SuggestFormation(d.Type);break;
                }
            }:null,"选中已有的双向引力天体作为中心。点击可切换中心，并重算建议值。",plain:true);
        Row(x,p+42,col,"新增数量",d.Count+" 颗","memberCount",()=>WholeNumber("新增天体数量",d.Count,1,d.Maximum,n=>Configure(d with{Count=n}),"memberCount"),plain:true);
        Row(x,p+84,col-61,"随机种子",d.Seed.ToString(),"arrangementSeed",()=>WholeNumber("随机种子",d.Seed,0,int.MaxValue,n=>{_seed=n;Configure(d with{Seed=n});},"seed"));
        Button(R(x+col-55,p+68,55,32),"shuffle","换一组",()=>{
            _seed=d.Seed==int.MaxValue?0:d.Seed+1;Configure(d with{Seed=_seed});
        },sz:12,hint:"种子加 1，可手动输入原值复现");
        if(belt){
            Switch(x,p+126,"passiveBelt","只受力的测试粒子",d.Passive,()=>Configure(d with{Passive=!d.Passive,Count=d.Passive?Math.Min(128,d.Count):d.Count}),col);
            p+=42;
        }
        Stroke(x,p+113,x+col,p+113,Line);
        MoreSettings(x,p+140,col,"轨道范围与质量","arrangeMore",_arrangeMore,()=>_arrangeMore=!_arrangeMore);
        if(_arrangeMore){
            void Value(int i,string label,string key,double current,Action<double> set,double min,double max,string unit="")
                =>Row(x,p+179+i*36,col,label,Num(current,7)+unit,key,()=>Numeric(label+unit,current,set,min,max,ParameterHint(key)));
            double factor=Units.DistanceFactor;
            Value(0,d.Count==1?"起始距离":"内层距离","inner",d.Inner*factor,n=>Configure(d with{
                Inner=n/factor,Outer=d.Count==1?n/factor*Math.Max(d.Type==Formation.Stars?5:2,d.Outer/d.Inner):d.Outer
            }),1e-20,1e30," "+Units.Distance);
            if(d.Count>1)Value(1,"外层距离","outer",d.Outer*factor,n=>Configure(d with{Outer=n/factor}),1e-20,1e30," "+Units.Distance);
            Value(2,"偏心率上限","eccentric",d.Eccentricity,n=>Configure(d with{Eccentricity=n}),0,.8);
            if(!W.Planar)Value(3,"轨道倾角上限","inclination",d.TiltDegrees,n=>Configure(d with{TiltDegrees=n}),0,90,"°");
            else Row(x,p+287,col,"轨道倾角","二维固定为 0°","",plain:true);
            Value(4,"质量倍率","massScale",d.MassScale,n=>Configure(d with{MassScale=n}),.01,10," ×");
        }else{
            ShowFacts(x,p+194,col,"试着换一组",d.Type switch{
                Formation.Stars=>"加入一颗伴星形成双星。改为两颗时，第二颗会绕内层双星的共同质心运动。",
                Formation.Planets=>"不同种子会改变轨道朝向、质量和材质。相同中心、参数和种子会得到相同的初态。",
                Formation.Satellites=>"先选一颗行星作为中心。卫星绕它运动，也会受到附近恒星和其他行星的影响。",
                _=>d.Passive?"小行星只接受引力，不推回中心天体，也不参加实体碰撞。":"双向引力小行星会相互作用，也可能碰撞。数量上限会随计算方式变化。"});
        }
        var preview=R(rx,y+161,w-397,412);
        Box(preview,Sheet,15,Edge);
        if(_arranged is {} layout)DrawArrangement(preview,layout);
        else{
            MiniOrbit(preview.GetCenter()-new Vector2(0,62),1.4f,2,Gold);
            TextBlock(_arrangeError,rx+30,preview.GetCenter().Y+28,preview.Size.X-60,15,Gold,25,5);
        }
        if(_arranged is {} fit&&fit.SuggestedSize<fit.OriginalSize){
            Switch(x,y+571,"sizeFit","缩小中心天体显示倍率至 "+Num(fit.SuggestedSize,4)+" ×",d.FitPrimary,
                ()=>Configure(d with{FitPrimary=!d.FitPrimary}),col,
                "防止放大后的中心天体遮住近处成员，物理半径和轨道保持原值。");
        }
        Stroke(x,y+596,x+w,y+596,Line);
        Button(R(x,y+619,129,41),"defaultFormation","恢复建议值",()=>SuggestFormation(d.Type));
        if(W.LatestArrangement is {} last)
            Button(R(x+141,y+619,164,41),"previousFormation","上一次组合参数",()=>{_seed=last.Seed;Configure(last);});
        Button(R(x+w-260,y+619,88,41),"cancelFormation","取消",Dismiss);
        var apply=R(x+w-160,y+619,160,41);
        if(_arranged==null)Mid("请先调整参数",apply,14,Dim);
        else Button(apply,"applyFormation",Multi?"加入 "+W.Name+" 组":"加入当前宇宙",CommitFormation,primary:true);
    }
    private void DrawArrangement(Rect2 box,AssemblyPreview layout)
    {
        var p=box.Position+new Vector2(21,0);float w=box.Size.X-42;
        Txt("初始位置预览",p.X,p.Y+28,15,TextInk,-1,HorizontalAlignment.Left,_bold);
        Right("俯视  ·  图标已放大",p.X+w,p.Y+28,13,Dim,185);
        var c=box.GetCenter()-new Vector2(0,19);
        var origin=W.Bodies.Find(b=>b.Id==_hostId)?.R??V.Zero;
        double zoom=115/Math.Max(layout.OuterExtent,1e-28);
        Vector2 PointOf(Body b){var v=(b.R-origin)*zoom;return c+new Vector2((float)v.X,-(float)v.Y);}
        for(int i=1;i<=4;i++)DrawCircle(c,i*30,Alpha(Sky,.13f),false,1,true);
        Stroke(c.X-152,c.Y,c.X+152,c.Y,Alpha(Sky,.15f));Stroke(c.X,c.Y-132,c.X,c.Y+132,Alpha(Sky,.15f));
        foreach(var b in layout.Members){
            var pt=PointOf(b);
            if(layout.Members.Length>24)DrawCircle(pt,2.2f,b.Ink(),true,-1,true);
            else Disc(b,pt,b.Kind==Kind.Star?11:6);
        }
        Disc(layout.Primary,PointOf(layout.Primary),12);
        Stroke(p.X,p.Y+330,p.X+w,p.Y+330,Line);
        Txt("最短估算周期    "+Clock(layout.ShortestPeriod),p.X,p.Y+355,14,TextInk,w);
        var resolution=layout.ShortestPeriod/W.Dt;
        Txt(resolution<128?"每圈不足 128 步，建议先减小步长。":
            (layout.Recipe.Passive?"仅受力 · 不参与碰撞":"双向引力 · 计入质心")+"     /     "+Num(resolution,4)+" 步每圈",p.X,p.Y+384,13,resolution<128?Gold:Soft,w);
    }
    private void CommitFormation()
    {
        _sim.Compose(_hostId,_recipe);_seed=_recipe.Seed;_lesson=Lesson.None;_welcome=false;
        AfterChange("已加入"+_recipe.Label+"，种子 "+_seed);
        Dismiss(false);Pause();CancelPlacement();View.Split=false;
        _page=Multi?Page.Compare:Page.Universe;SelectBody(View.Selected,true);
        if(W.Bodies.Count>20){View.ShowLabels=false;View.ShowPrediction=false;}
        Fit();
        if(_arranged is {OuterExtent:>0} preview){
            View.Follow=preview.Primary.Id;
            double span=Math.Clamp(preview.OuterExtent*3.65,1e-9,1e14);
            View.Span=View.PlaneSpan=span;
        }
    }
}
