using Aether.Physics;
using Godot;
namespace Aether;

public partial class Main
{
    private int _property;
    private static readonly string[] PropertyNames=["物理属性","位置与速度","自转","外观"];
    private static readonly string[] Materials=["恒星","海洋","气态","岩石","月壤","冰层","彗核","金属","碎岩"];
    private void BodyEditor(Body body,bool fresh=false,int tab=0)
    {
        _newBody=fresh;_draft=body.Copy();_property=tab;Modal("body");
    }
    private void BodyDialog()
    {
        var d=_draft;
        var (x,y,w)=Dialog(_newBody?"设置待放置天体":"编辑天体",904,646);
        Txt($"当前时刻   {Clock(W.Time)}   ·   "+(W.Planar?"二维运动":"三维运动")+"   ·   应用前可随时取消",x,y+72,14,Dim,w-275);
        var name=R(x+w-266,y+44,242,41);
        Box(name,Hover(name)?Highlight:Surface,10,Edge);
        Disc(d,new(name.Position.X+24,name.GetCenter().Y),10);
        Txt(d.Name,name.Position.X+48,name.GetCenter().Y,15,TextInk,150);
        Icon("edit",new(name.End.X-21,name.GetCenter().Y),15,Dim);
        Hit(name,"bodyName",()=>EditText("天体名称",d.Name,s=>{
            if(s=="")throw new ArgumentException("名称不能为空。");d.Name=s;
        },"名称方便在列表中查找。保存和回溯时用固定编号识别同一颗天体。",40));
        Segments(R(x,y+105,w,46),"property",PropertyNames,_property,n=>_property=n);
        float left=x+4,t=y+180,col=480,rx=x+517;
        var info=R(rx,y+172,w-517,370);
        Box(info,Sheet,15,Edge);
        switch(_property){
            case 0:PhysicalProperties(left,t,col,info);break;
            case 1:Kinematics(left,t,col,info);break;
            case 2:SpinProperties(left,t,col,info);break;
            case 3:Appearance(left,t,col,info);break;
        }
        Stroke(x,y+564,x+w,y+564,Line);
        if(!_newBody){
            Button(R(x,y+584,110,40),"deleteBody","移除天体",()=>{
                Change(g=>{g.Bodies.RemoveAll(z=>z.Id==d.Id);g.Law.Forget(d.Id);},"移除 "+d.Name);
                Dismiss(false);
            },hint:"可通过时间线回到移除前");
            Button(R(x+124,y+584,146,40),"cloneBody","复制并放置",()=>{
                if(_lesson!=Lesson.None)LeaveLesson();
                Dismiss(false);Pause();d.Id=0;d.Name=d.Name[..Math.Min(35,d.Name.Length)]+" 副本";
                _creating=d;_snapCircle=false;_pinned=false;_dragScale=Span*.12;
            },icon:"plus");
        }
        Button(R(x+w-260,y+584,102,40),"cancelBody","取消",Dismiss);
        Button(R(x+w-146,y+584,146,40),"applyBody",_newBody?"返回预览":"应用修改",ApplyBody,primary:true);
    }
    private void ApplyBody()
    {
        var d=_draft;d.Validate();
        if(_newBody){_creating=d;_pinned=true;Dismiss(false);Predict();return;}
        {
            var orig=W.Bodies.First(b=>b.Id==d.Id);
            if(orig.R==d.R&&orig.U==d.U&&orig.Mass==d.Mass&&orig.Radius==d.Radius&&orig.Size==d.Size&&
                orig.Name==d.Name&&orig.Color==d.Color&&orig.Mode==d.Mode&&orig.Charge==d.Charge&&
                orig.Tilt==d.Tilt&&orig.Spin==d.Spin&&orig.AxisAzimuth==d.AxisAzimuth&&orig.Phase==d.Phase&&
                orig.Rings==d.Rings&&orig.Surface==d.Surface){Dismiss(false);return;}
            string label=orig.U!=d.U?"调整 "+d.Name+" 的速度":"编辑 "+d.Name;
            _sim.UpdateBody(d,label);
            if(_lesson==Lesson.Impact&&(_sim.Now.Line==_impactLine||d.Id!=3||d.U.X==orig.U.X))LeaveLesson();
            AfterChange(label);
        }
        Dismiss(false);
    }

    private void PhysicalProperties(float x,float y,float w,Rect2 r)
    {
        var d=_draft;
        double density=Units.Real?Units.Kilograms/Math.Pow(Units.Meters,3):1;
        string unit=Units.Real?"kg/m³":"M/L³";
        ParameterRow(x,y,w,"质量",Mass(d.Mass),"质量越大，对其他天体的吸引通常越强。","mass",
            ()=>Numeric("质量  ·  "+Units.Mass,d.Mass*Units.MassFactor,v=>d.Mass=v/Units.MassFactor,1e-35,1e72,ParameterHint("mass")));
        ParameterRow(x,y+66,w,"物理半径",Dist(d.Radius),"两颗实体相距不超过半径之和时接触。","radius",
            ()=>Numeric("物理半径  ·  "+Units.Distance,d.Radius*Units.DistanceFactor,v=>d.Radius=v/Units.DistanceFactor,1e-32,1e60,ParameterHint("radius")));
        ParameterRow(x,y+132,w,"平均密度",Num(d.Density*density)+" "+unit,"修改密度时，保持半径不变并重新计算质量。","density",
            ()=>Numeric("平均密度  ·  "+unit,d.Density*density,v=>d.Mass=4*Math.PI*Math.Pow(d.Radius,3)/3*v/density,1e-40,1e60,ParameterHint("density")));
        Stroke(x,y+202,x+w,y+202,Line);
        Txt("引力参与方式",x+4,y+230,15,TextInk,-1,HorizontalAlignment.Left,_bold);
        Segments(R(x,y+253,w,43),"mode",Modes,(int)d.Mode,n=>d.Mode=(Gravity)n);
        Row(x+4,y+333,w-10,"引力符号",d.Charge==1?"+1":"−1","charge",()=>d.Charge=-d.Charge,
            "只有在全部定律中启用异号相斥时才影响引力方向。");
        var p=r.Position+new Vector2(22,0);float width=r.Size.X-44;
        var center=p+new Vector2(width/2,80);
        Disc(d,center,37);
        DrawCircle(center,51,Alpha(Sky,.4f),false,1,true);
        DrawLine(center,center+new Vector2(37,0),TextInk,1.4f,true);
        Txt("r",center.X+15,center.Y-11,14,TextInk);
        ShowFacts(p.X,p.Y+165,width,Modes[(int)d.Mode],d.Mode switch{
            Gravity.Mutual=>"既吸引其他天体，也受它们吸引。参与质心、守恒量统计和实体碰撞。建立恒星和行星时优先使用。",
            Gravity.Passive=>"受到双向引力天体的作用，自身不施加反作用。适合尘埃或探测器。它不会参与实体碰撞。",
            _=>"不接受也不产生天体引力，不参与实体碰撞。外场与阻力仍可能改变运动。"});
        Stroke(p.X,p.Y+304,p.X+width,p.Y+304,Line);
        Txt("均匀球体    质量 = 密度 × 4πr³ / 3",p.X,p.Y+335,14,Sky,width);
    }
    private void Kinematics(float x,float y,float w,Rect2 r)
    {
        var d=_draft;
        for(int i=0;i<6;i++){
            int a=i%3;bool pos=i<3;bool locked=W.Planar&&a==2;
            double factor=pos?Units.DistanceFactor:Units.SpeedFactor;
            string label=(pos?"位置  ":"速度  v")+Axes[a];
            string key=(pos?"pos":"vel")+a;
            double value=Component(pos?d.R:d.U,a)*factor;
            string unit=pos?Units.Distance:Units.Speed;
            string hint=locked?"二维物理固定为零。可先创建三维副本。":
                pos?a==2?"与 XY 平面的垂直距离。":"沿 "+Axes[a]+" 轴的坐标，负值位于原点另一侧。":
                "沿 "+Axes[a]+" 轴的速度分量，正负号决定运动方向。";
            ParameterRow(x,y+60*i,w,label,Num(value,10)+" "+unit,hint,key,locked?null:()=>{
                Numeric(label+"  ·  "+unit,value,v=>{
                    if(pos)d.R=Component(d.R,a,v/factor);else d.U=Component(d.U,a,v/factor);
                },help:ParameterHint(key));
            },pos?Sky:Blue);
        }
        var p=r.Position+new Vector2(22,0);float width=r.Size.X-44;
        var c=p+new Vector2(width/2,87);
        Stroke(c.X-87,c.Y,c.X+87,c.Y,Line);Stroke(c.X,c.Y-62,c.X,c.Y+62,Line);
        Txt("X",c.X+99,c.Y,13,Dim);Txt("Y",c.X+10,c.Y-61,13,Dim);
        var v=new Vector2((float)(d.U.X/Math.Max(d.U.Length,1e-30)),(float)(-d.U.Y/Math.Max(d.U.Length,1e-30)));
        if(v.Length()>.1f)Arrow(c,c+v*62,Blue,2);
        Disc(d,c,11);
        Mid("速率    "+Vel(d.U.Length),R(p.X,p.Y+158,width,34),16,Blue);
        if(_lesson==Lesson.Impact&&d.Id==3&&_sim.Now.Line!=_impactLine){
            ShowFacts(p.X,p.Y+220,width,"只改变一个分量",$"将 vX 设为 {PracticeVelocity}。位置和其他速度保持原值。",Gold);
            Button(R(p.X,p.Y+311,width,39),"suggestVx","填入建议速度",()=>d.U=d.U with{X=-.95},true);
        }else ShowFacts(p.X,p.Y+226,width,"沿哪个方向运动","读数采用惯性坐标，图示为 XY 投影。想让行星绕行，先让速度大致垂直于它到恒星的连线。");
    }
    private void SpinProperties(float x,float y,float w,Rect2 r)
    {
        var d=_draft;
        ParameterRow(x,y,w,"角速度",Num(d.Spin,8)+" rad/T","绝对值越大转得越快。改为负数可以反转。","spin",
            ()=>Numeric("自转角速度  ·  rad/T",d.Spin,v=>d.Spin=v,-1e12,1e12,ParameterHint("spin")));
        void Angle(int i,string key,string label,string hint,double value,Action<double> set)
        {
            double deg=value*180/Math.PI;
            ParameterRow(x,y+76*i,w,label,Num(deg,8)+"°",hint,key,()=>
                Numeric(label+"  ·  度",deg,v=>set(v*Math.PI/180),-360,360,ParameterHint(key)));
        }
        Angle(1,"tilt","轴倾角","旋转轴与世界 Z 轴的夹角。设为 0° 时竖直。",d.Tilt,v=>d.Tilt=v);
        Angle(2,"axis","轴方位","从正 X 轴向正 Y 轴量取倾斜方向。",d.AxisAzimuth,v=>d.AxisAzimuth=v);
        Angle(3,"phase","初始相位","在零时刻绕自转轴转过的角度。",d.Phase,v=>d.Phase=v);
        var c=r.Position+new Vector2(r.Size.X/2,94);
        var axis=new Vector2(Mathf.Sin((float)d.Tilt),-Mathf.Cos((float)d.Tilt));
        DrawLine(c+new Vector2(0,-72),c+new Vector2(0,72),Alpha(Sky,.36f),1,true);
        Disc(d,c,43);
        OrbitCurve(c,60,13,(float)d.Tilt,Alpha(Blue,.8f));
        Arrow(c-axis*73,c+axis*73,TextInk,1.6f);
        var p=r.Position+new Vector2(22,0);
        Mid(d.Spin==0?"不自转":"自转一周   "+Clock(Math.Tau/Math.Abs(d.Spin)),R(p.X,p.Y+180,r.Size.X-44,32),16,Blue);
        ShowFacts(p.X,p.Y+245,r.Size.X-44,"自转与公转","自转决定表面与行星环的朝向。改变绕恒星的路径，请调整位置与速度。");
    }
    private void Appearance(float x,float y,float w,Rect2 r)
    {
        var d=_draft;
        Txt("表面材质",x,y+10,15,TextInk,-1,HorizontalAlignment.Left,_bold);
        for(int i=0;i<Materials.Length;i++){
            int ix=i;float cell=(w+7)/5;
            Button(R(x+cell*(i%5),y+36+43*(i/5),cell-7,36),"material"+i,Materials[i],
                ()=>d.Surface=(Kind)ix==d.Kind?null:(Kind)ix,d.Look==(Kind)i,hint:ParameterHint("material"));
        }
        for(int i=0;i<Palette.Length;i++){
            var color=Palette[i];var pt=new Vector2(x+17+i*(w-34)/9,y+158);
            DrawCircle(pt,12,new Color(color),true,-1,true);
            var q=R(pt.X-18,pt.Y-18,36,36);
            if(Hover(q)||d.Color==color)DrawCircle(pt,16,Blue,false,1.8f,true);
            Hit(q,"hue"+i,()=>d.Color=color,"基础颜色   #"+color);
        }
        Row(x,y+207,w,"颜色","#"+d.Color,"hex",()=>EditText("六位颜色代码",d.Color,s=>{
            s=s.TrimStart('#');
            if(s.Length!=6||!s.All(Uri.IsHexDigit))throw new ArgumentException("请输入六位十六进制颜色。");
            d.Color=s.ToLowerInvariant();
        },ParameterHint("hex"),7));
        Switch(x,y+251,"rings","显示行星环",d.Rings,()=>d.Rings=!d.Rings,w);
        ParameterRow(x,y+293,w,"视觉放大",Num(d.Size)+" ×","仅改变显示半径。启用真实半径时暂不生效。","size",
            ()=>Numeric("视觉放大倍数",d.Size,v=>d.Size=v,.0001,1e10,ParameterHint("size")));
        var c=r.Position+new Vector2(r.Size.X/2,103);
        var p=r.Position+new Vector2(22,0);
        Disc(d,c,52);
        Mid(KindName(d.Kind)+"   /   "+Materials[(int)d.Look]+"材质",R(p.X,p.Y+177,r.Size.X-44,32),16,Blue);
        ShowFacts(p.X,p.Y+244,r.Size.X-44,"这会改变碰撞吗","材质和视觉放大只改变画面。碰撞仍使用物理半径 "+Dist(d.Radius)+"。");
    }
}
