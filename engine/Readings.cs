using Aether.Physics;
using Godot;
namespace Aether;
public partial class Main
{
    private int _observed,_station,_detailPage,_causePage;
    private static readonly string[] DetailPages=["运动状态","力与分量","轨道几何","全系统","参考系","功与守恒"];
    private void Readings()
    {
        if(W.Bodies.Count==0){Notice("请先添加一颗天体。");return;}
        if(W.Bodies.Count==1){_detailPage=5;Modal("observe");return;}
        _observed=_sim.Selected?.Id??W.PairTarget!.Id;
        _station=W.Watch is {} pair&&pair.Target==_observed?pair.Origin:
            W.Bodies.Find(x=>x.Id==View.ReferenceId&&x.Id!=_observed)?.Id??W.Bodies.First(x=>x.Id!=_observed).Id;
        _detailPage=_causePage=0;Modal("observe");
    }
    private void ShowBudget()
    {
        if(W.Bodies.Count==0){Notice("请先添加一颗天体。");return;}
        Readings();_detailPage=5;
    }
    private void Budget(float x,float y,float w)
    {
        var world=W;var m=world.Measure();var log=world.Orbit;var q=world.Law;
        var z=world.Balance();
        bool available=world.SourceCount!=0;
        bool stored=available&&world.HasEnergy&&double.IsFinite(m.Energy);
        bool known=stored||z.HasValue;
        string N(double v,bool can=true)=>can&&available&&double.IsFinite(v)?Num(v,10):"不适用";
        double e=z?.Energy??m.Energy,de=z?.Change??(e-log.Energy0);
        double loss=z?.Dissipated??0,work=z?.Work??0;
        double drive=0;
        foreach(var b in world.Bodies)if(b.Mode==Gravity.Mutual)
            drive+=b.Mass*(q.Field+q.Extra(b.Id)).Dot(b.U);
        float half=(w-44)*.5f;
        void Metric(int k,string name,string value,bool right=false,Color? color=null)=>
            Row(x+(right?half+44:0),y+242+k*37,half,name,value,"",ink:color,plain:true);
        Metric(0,"本段起点    T",N(log.StartTime));
        Metric(1,"动能    K",N(m.Kinetic));
        Metric(2,"内部势能    U",N(e-m.Kinetic,known));
        Metric(3,"机械能    E = K + U",N(e,known));
        Metric(4,"本段变化    ΔE",N(de,known),color:Sky);
        Metric(5,"外加速度做功    W",N(work,known),color:Sky);
        Metric(6,"阻力耗散    D",N(loss,known),color:Gold);
        Metric(0,"阻力功率    −2γK",N(-2*q.Drag*m.Kinetic),true);
        Metric(1,"外加速度功率",N(drive),true);
        Metric(2,"线动量变化    |ΔP|",N((m.Momentum-log.Momentum0).Length),true);
        Metric(3,"轨道角动量变化    |ΔH|",N((m.Angular-log.Angular0).Length),true);
        Metric(4,"预期变化    W − D",N(work-loss,known),true,Sky);
        Metric(5,"收支残差    ΔE − W + D",N(z?.Residual??de,known),true,Blue);
        Metric(6,"预期瞬时变化率    dE/dt",N(drive-2*q.Drag*m.Kinetic,known),true,Blue);
        Stroke(x+half+22,y+226,x+half+22,y+482,Line);
        var why=!available?"本组没有双向引力天体，系统收支不适用。":
            !known&&q.StaticPower&&q.Driven?"这段记录缺少历史收支。重新应用定律，可从当前时刻开始记录。":
            Conservation(q,world.Tree).Replace("按 I 查看功与守恒。","");
        Txt(why,x,y+515,14,Gold,w);
        TextBlock("只统计双向天体的平动。功与能量的单位为 ML²/T²，功率为 ML²/T³。W 来自均匀外场和单体加速度。"+(known?"残差反映数值误差，请再用半步长比较。":"未求出内部势能时不估算整段能量收支。"),x,y+545,w,13,Dim,19,2);
        Button(R(x,y+590,170,40),"budgetExport","区间复算与导出",()=>Modal("export"),icon:"download");
        Button(R(x+w-108,y+590,108,40),"readDone","完成",Dismiss,primary:true);
    }
    private void PairDialog()
    {
        var (x,y,w)=Dialog("天体观测台",866,661,"双精度观测值。除「参考系」外矢量均使用惯性基底。质量、距离和时间使用 M、L、T。");
        float half=(w-36)/2;
        void Selector(float left,string label,bool target){
            int index=W.Bodies.FindIndex(b=>b.Id==(target?_observed:_station));
            var b=W.Bodies[index];
            Txt(label,left,y+117,14,Soft);
            void Next(int direction){
                int k=(index+direction+W.Bodies.Count)%W.Bodies.Count;
                SelectPairBody(target,W.Bodies[k].Id);
            }
            Symbol(R(left+80,y+98,34,38),label+"Left","left","上一个",()=>Next(-1));
            var r=R(left+120,y+98,half-165,38);Box(r,Hover(r)?Highlight:Surface,9,Edge);
            Disc(b,r.Position+new Vector2(20,19),9);
            Txt(b.Name,left+159,y+117,14,TextInk,r.Size.X-49);
            Hit(r,label+"pick",()=>PickFromList("选择"+label,id=>SelectPairBody(target,id)),"#"+b.Id+"   ·   按名称或编号查找");
            Symbol(R(left+half-36,y+98,34,38),label+"Right","right","下一个",()=>Next(1));
        }
        if(_detailPage==5){
            Section(x,y+117,"全系统    /    宇宙 "+W.Name,"chart",Blue);
            Right(ShortLaw(W.Law),x+w,y+117,13,Soft,w-218);
            if(W.Bodies.Count==1){Txt("加入第二颗天体后可比较相对量。",x,y+181,14,Dim,w);Budget(x,y,w);return;}
        }else{Selector(x,"观测对象",true);Selector(x+half+36,"参照天体",false);}
        for(int i=0;i<DetailPages.Length;i++){
            int n=i;float cell=(w+10)/DetailPages.Length;
            Button(R(x+cell*i,y+163,cell-10,37),"read"+i,DetailPages[i],()=>_detailPage=n,_detailPage==i);
        }
        if(_detailPage==5){Budget(x,y,w);return;}
        Observation z;
        try{z=W.Observe(_observed,_station);}catch(Exception ex){TextBlock(ex.Message,x,y+255,w,15,Rose);return;}
        double? pe=z.Potential;
        var target=W.Bodies.First(b=>b.Id==_observed);
        void Metric(int k,string label,string value,bool right=false,string units=""){
            int row=k%7;float pos=x+(right?half+36:0);
            Row(pos,y+237+row*38,half,label,value+(units==""?"":" "+units),"",plain:true);
        }
        string notes="";
        switch(_detailPage){
            case 0:
                Metric(0,"位置  [L]",target.R.Format("G6"));
                Metric(1,"速度  [L/T]",target.U.Format("G6"));
                Metric(2,"加速度  [L/T²]",z.Acceleration.Format("G5"));
                Metric(3,"动量  [ML/T]",z.Momentum.Format("G4"));
                Metric(4,"角动量  [ML²/T]",z.Angular.Format("G4"));
                Metric(5,"动能",Num(z.Kinetic,11));
                Metric(6,"相互作用势能",pe.HasValue?Num(pe.Value,11):"不适用");
                Metric(0,"相对位置",z.RelativePosition.Format("G6"),true);
                Metric(1,"相对速度",z.RelativeVelocity.Format("G6"),true);
                Metric(2,"距离",Num(z.RelativePosition.Length,11),true,"L");
                Metric(3,"相对速率",Num(z.RelativeVelocity.Length,10),true,"L/T");
                Metric(4,"径向速度",Num(z.RadialSpeed,10),true,"L/T");
                Metric(5,"面积速度",Num(z.ArealSpeed,10),true,"L²/T");
                Metric(6,"动能 + 势能",pe.HasValue?Num(z.Kinetic+pe.Value,11):"不适用",true);
                notes="动能、动量和角动量相对惯性原点。势能零点取软化后距离等于 r₀，逐体求和会重复计算配对势能。";
                break;
            case 1:
                Txt("加速度来源",x,y+238,13,Dim);Txt("加速度矢量  /  (L/T²)",x+199,y+238,13,Dim);
                Right("力的大小  /  (ML/T²)",x+w,y+238,13,Dim,200);
                Stroke(x,y+260,x+w,y+260,Line);
                for(int i=0;i<5&&i+_causePage*5<z.Causes.Length;i++){
                    var source=z.Causes[i+_causePage*5];
                    float t=y+283+i*35;
                    Txt(source.Name,x,t,14,Soft,168);Mono(source.Acceleration.Format("G7"),x+199,t,14,Sky,421);
                    Right(Num(target.Mass*source.Acceleration.Length,9),x+w,t,14,Soft,154,_mono);
                }
                if(z.Causes.Length==0)Txt("该时刻合力为零，未记录非零分量。",x,y+293,14,Soft);
                Stroke(x,y+451,x+w,y+451,Line);
                Txt("合计",x,y+477,15,Blue);Mono(z.Acceleration.Format("G7"),x+199,y+477,14,Blue,421);
                Right(Num(z.Force.Length,10),x+w,y+477,14,Blue,154,_mono);
                Pages(x,y+498,_causePage,(z.Causes.Length+4)/5,k=>_causePage=k);
                Txt(W.Tree?"观测台在当前快照逐对复算，积分使用树近似。":"合力由矢量相加。测试粒子的力按指定质量显示，不提供反作用力。",x+154,y+514,12,Dim,w-154);
                break;
            case 2:
                var el=z.Kepler;
                Metric(0,"瞬时轨道类型",z.OrbitType);
                Metric(1,"半长轴 a",Num(el?.A??double.NaN,10),units:"L");
                Metric(2,"半短轴 b",Num(z.SemiMinor,10),units:"L");
                Metric(3,"偏心率 e",Num(el?.E??double.NaN,10));
                Metric(4,"近心距",Num(el?.Peri??double.NaN,10),units:"L");
                Metric(5,"远心距",Num(el?.Apo??double.NaN,10),units:"L");
                Metric(6,"周期",Num(el?.Period??double.NaN,10),units:"T");
                Metric(0,"轨道倾角",Num((el?.Inclination??double.NaN)*Precision.Degrees,8),true,"°");
                Metric(1,"轨道比能",Num(el?.Energy??double.NaN,8),true,"L²/T²");
                Metric(2,"偏心率矢量",el?.Eccentricity.Format("G5")??"—",true);
                Metric(3,"径向单位矢量",z.Radial.Format(),true);
                Metric(4,"单位切向",z.Tangent.Format(),true);
                Metric(5,"单位法向",z.Normal.Format(),true);
                Metric(6,"曲率半径",Num(z.CurvatureRadius,10),true,"L");
                notes=el==null?"当前力场或相对运动不符合牛顿二体轨道要素的适用条件。切线与法线仍按当前相对运动计算。":
                    "密切轨道是此刻的二体近似。额外引力源会改变要素。这里的轨道比能以无穷远为零，与系统势能基准不同。";
                break;
            case 3:
                var m=z.System;var o=W.Orbit;
                Metric(0,"参与双向引力",W.SourceCount.ToString());
                Metric(1,"测试粒子",W.Bodies.Count(b=>b.Mode==Gravity.Passive).ToString());
                Metric(2,"总质量",Num(m.Mass,10),units:"M");
                Metric(3,"质心位置",m.Mass>0?m.Center.Format():"不适用");
                Metric(4,"质心速度",m.Mass>0?m.Drift.Format():"不适用");
                Metric(5,"总动量",m.Momentum.Format("G4"));
                Metric(6,"轨道角动量",m.Angular.Format("G4"));
                Metric(0,"总动能",Num(m.Kinetic,12),true);
                Metric(1,"总势能",Num(m.Potential,12),true);
                Metric(2,"机械能",Num(m.Energy,12),true);
                Metric(3,"归一能量差",Num(o.RelativeError(m),8),true);
                Metric(4,"|ΔP|",Num((m.Momentum-o.Momentum0).Length,8),true);
                Metric(5,"|ΔH|",Num((m.Angular-o.Angular0).Length,8),true);
                Metric(6,"统计起点",Clock(o.StartTime,9),true);
                notes="系统合计仅含双向施力天体。"+Conservation(W.Law,W.Tree);
                break;
            case 4:
                var f=_q.Basis;
                var station=W.Bodies.First(b=>b.Id==_station);
                var rel=f.Turn(z.RelativePosition);
                var vel=f.RelativeVelocity(z.RelativePosition,z.RelativeVelocity);
                Metric(0,"观察系",FrameLabel);
                Metric(1,"对象坐标",f.Point(target.R).Format("G6"));
                Metric(2,"对象速度",f.Velocity(target.R,target.U).Format("G6"));
                Metric(3,"参照坐标",f.Point(station.R).Format("G6"));
                Metric(4,"参照速度",f.Velocity(station.R,station.U).Format("G6"));
                Metric(5,"坐标差",rel.Format("G6"));
                Metric(6,"坐标差的导数",vel.Format("G6"));
                Metric(0,"惯性系距离",Num(z.RelativePosition.Length,11),true,"L");
                Metric(1,"观察系距离",Num(rel.Length,11),true,"L");
                Metric(2,"距离差绝对值",Num(Math.Abs(rel.Length-z.RelativePosition.Length),5),true,"L");
                Metric(3,"惯性径向速度",Num(z.RadialSpeed,10),true,"L/T");
                Metric(4,"观察系径向速度",Num(rel.L2>0?rel.Unit().Dot(vel):double.NaN,10),true,"L/T");
                Metric(5,"惯性相对速率",Num(z.RelativeVelocity.Length,10),true,"L/T");
                Metric(6,"观察系相对速率",Num(vel.Length,10),true,"L/T");
                notes="平移或旋转保持距离和径向速度。共转系还扣除轴的转动，因此相对速率可以变化。分析曲线与 CSV 始终用惯性相对量。";
                break;
        }
        if(_detailPage!=1)Stroke(x+half+18,y+227,x+half+18,y+479,Line);
        TextBlock(notes,x,y+517,w,13,Dim,20,2);
        Button(R(x,y+582,153,40),"geom","显示相对运动几何",()=>{
            View.ReferenceId=_station;View.ShowGeometry=true;
            if(W.Tracks.Any(t=>t.BodyId==_station)){
                View.Frame=4;View.Center=View.PlaneCenter=default;View.Follow=-1;
            }
            SelectBody(_observed,false);_page=Page.Universe;Dismiss();
        });
        Button(R(x+163,y+582,155,40),"reference","使用参照天体系",()=>{
            if(!W.Tracks.Any(t=>t.BodyId==_station))throw new ArgumentException("该天体没有保留历史采样。请先在观测台跟踪这对天体。");
            View.ReferenceId=_station;View.Frame=4;View.Center=View.PlaneCenter=default;View.Follow=-1;SelectBody(_observed,false);_page=Page.Universe;Dismiss();
        });
        Button(R(x+w-108,y+582,108,40),"readDone","完成",Dismiss,primary:true);
        Button(R(x+328,y+582,127,40),"readFrame","切换参考系",()=>Modal("units"),icon:"target");
        bool watching=W.Watch is {} watch&&watch.Origin==_station&&watch.Target==_observed;
        Button(R(x+465,y+582,w-583,40),"trackPair",watching?"管理跟踪":"跟踪这对",ReviewPair,true,"pin",
            "从当前时刻记录两者的相对曲线、近远心与公转");
    }
    private void PairGeometry()
    {
        if(_sim.Selected is not { } body||W.Bodies.Count<2)return;
        var source=W.Bodies.FirstOrDefault(b=>b.Id==View.ReferenceId&&b!=body)??W.Bodies.First(b=>b!=body);
        if(!_q.Project(body.R,out var point,out var scale)||!_q.Project(source.R,out var anchor,out _))return;
        Observation data;
        try{data=W.Observe(body.Id,source.Id);}catch(SimulationFault){return;}
        if((point-anchor).Length()<_width*3)DrawDashedLine(anchor,point,Alpha(LightBlue,.74f),1.2f,5);
        if((point-anchor).Length()>96){
            var tag=R((point.X+anchor.X)*.5f-78,(point.Y+anchor.Y)*.5f-24,156,25);
            Box(tag,Panel,7,Edge);Mid(Dist(data.RelativePosition.Length),tag,12,Sky);
        }
        void Axis(V u,string label,Color col){
            double length=Math.Min(160/scale,_q.Span*.29);
            if(u.L2==0||!_q.Project(body.R+length*u,out var tip,out _)||(tip-point).Length()<_height*.03)return;
            Arrow(point,tip,col,2);Txt(label,tip.X+9,tip.Y-8,13,col);
        }
        Axis(data.Tangent,"切向",LightBlue);Axis(data.Normal,"法向",LightGold);
        if(data.Kepler is {E:>1e-6 and <1} el){
            var second=source.R-2*el.A*el.Eccentricity;
            if(_q.Project(second,out var focus,out _)){
                DrawCircle(focus,5,LightViolet,false,1.6f,true);Txt("另一焦点",focus.X+10,focus.Y+6,12,LightViolet);
                if((point-focus).Length()<_width*3)DrawDashedLine(focus,point,Alpha(LightViolet,.64f),1,4);
            }
        }
    }
}
