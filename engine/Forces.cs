using Godot;
using Aether.Physics;
namespace Aether;
public partial class Main
{
    private Law _rules=null!;
    private Contact _contact;
    private double _bounce;
    private int _ruleTab;
    private int _curveLast=-1;
    private static readonly string[] RuleSections=["引力与距离","实体碰撞","自定义公式","手绘曲线","调制与外场","配对与单体","核对"];
    private int _impactSeed;
    private void OpenContacts(){Modal("rules");_ruleTab=1;}
    private void CollisionSettings(float x,float y,float w,float col,float right)
    {
        string[] labels=["允许穿过","停在相撞前，等待你处理","沿接触法线完全回弹","只恢复部分法向速度","成为一颗天体","分成六块等质量碎片"];
        for(int i=0;i<CollisionModes.Length;i++){
            int n=i;var row=R(x,y-8+54*i,col,48);bool on=(int)_contact==i;
            if(on||Hover(row))Box(row,on?Highlight:Surface,10,on?Alpha(Blue,.24f):default);
            var pt=new Vector2(x+20,row.GetCenter().Y);
            DrawCircle(pt,7,on?Blue:Dim,false,1.4f,true);
            if(on)DrawCircle(pt,4,Blue,true,-1,true);
            Txt(CollisionModes[i],x+41,pt.Y,15,on?Blue:TextInk,79);
            Txt(labels[i],x+126,pt.Y,13,Soft,col-134);
            Hit(row,"contact"+i,()=>_contact=(Contact)n);
        }
        var panel=R(right-16,y-8,col+16,318);
        Box(panel,Sheet,14,Edge);
        MiniOrbit(panel.GetCenter()-new Vector2(0,101),1.45f,2,Gold);
        var text=ParameterHint("contact"+(int)_contact);
        ShowFacts(right+6,y+115,col-34,CollisionModes[(int)_contact],text);
        if(_contact==Contact.Inelastic)
            Row(right+7,y+272,col-37,"法向恢复系数",Num(_bounce),"bounce",()=>Numeric("碰撞恢复系数",_bounce,v=>_bounce=v,0,1,ParameterHint("bounce")));
        else if(_contact==Contact.Fragment)
            Row(right+7,y+272,col-37,"破碎种子",_impactSeed.ToString(),"impactSeed",()=>WholeNumber("破碎种子",_impactSeed,int.MinValue,int.MaxValue,n=>_impactSeed=n,"impactSeed"));
        else Txt("仅双向引力实体参与，使用物理半径。",right+6,y+273,13,Dim,col-26);
    }
    private string _lawError="";
    private bool _lawHelp;
    private LabSession? PendingLab=>_tutor&&_sim.Lab is {Ready:false} lab?lab:null;
    private void OpenRules()
    {
        _rules=W.Law.Copy();_contact=W.Contact;_bounce=W.Elasticity;_impactSeed=W.Seed;
        _ruleTab=0;_lawError="";_lawHelp=false;
        ResetCurve();
        _subject=W.Bodies.FindIndex(b=>b.Id==View.Selected);
        if(_subject<0)_subject=0;
        _source=_subject==0&&W.Bodies.Count>1?1:0;
        ReadInputs();
    }
    private void RuleHelp()
    {
        int section=_ruleTab;
        Modal("help");_guideTab=1;_lawHelp=true;
        FilterGuide(section switch{2 or 3=>7,4=>8,5 or 6=>6,_=>2});
    }
    private void ApplyRules()
    {
        try{
            var q=_rules;
            q.Validate();
            if(W.Tree&&(!q.Standard||q.P!=2||q.SignedPairs||_contact!=Contact.Ignore))
                throw new SimulationFault("此规则需要逐对计算，请退出定律编辑器后按 K 切换算力模式。");
            if(PendingLab!=null){
                if(_contact!=W.Contact||_bounce!=W.Elasticity||_impactSeed!=W.Seed)
                    throw new SimulationFault("练习期间请保留原碰撞规则。点「填入示例」可恢复。");
                Laboratory.Apply(_sim,q);
                AfterChange("B 组定律已设置");Dismiss(false);_toast="";return;
            }
            // The active group is replaced only after a complete dry step.
            // For large direct systems, leave the first step to the normal
            // background worker instead of holding up the modal for seconds.
            if(!W.Tree&&W.Bodies.Count*(long)Math.Max(1,W.SourceCount)<=200000&&
                (q.Formula!=""||q.Driven||q.Curve.Length>0||q.Wave!=0)){
                var probe=W.Copy(false);probe.Contact=_contact;probe.Elasticity=_bounce;probe.Seed=_impactSeed;
                try{probe.Preflight(q);}catch(SimulationFault ex)when(ex.Kind=="接触暂停"){}
            }
            Change(world=>{world.Law=q.Copy();world.Contact=_contact;world.Elasticity=_bounce;world.Seed=_impactSeed;},
                "更新定律 · "+ShortLaw(q)+" · "+CollisionModes[(int)_contact]);
            Dismiss();
        }catch(Exception ex)when(ex is not SimulationFault{Kind:"改写确认"}&&ex is ArgumentException or SimulationFault or ArithmeticException){
            _lawError=ex.Message;
        }
    }
    private void FillRuleExample()
    {
        if(PendingLab is not {} lab)return;
        OpenRules();_ruleTab=lab.Card.Tab;
        Laboratory.SetExample(_rules,lab.Card,lab.Value);
        if(lab.Id=="brush")_node=64;
    }
    private static string LawLabel(Law q)
    {
        var label=q.Drag>0?"γ "+Num(q.Drag,4):q.Curve.Length>0?"手绘曲线":
            q.Formula!=""?"公式":q.Extras.Length>0?"单体加速":q.Field!=V.Zero?"外场":
            q.Pairs.Length>0||q.SignedPairs?"配对":q.Wave!=0?"周期调制":
            q.RepelRadius!=0?"近距反转":q.Range!=0?"距离截断":q.Soft>0?"软化":
            q.G<=0?"G "+Num(q.G,4):"p "+Num(q.P,7);
        int changes=(q.Drag>0?1:0)+(q.Curve.Length>0?1:0)+(q.Formula!=""?1:0)+
            (q.Extras.Length>0?1:0)+(q.Field!=V.Zero?1:0)+(q.Pairs.Length>0||q.SignedPairs?1:0)+
            (q.Wave!=0?1:0)+(q.RepelRadius!=0?1:0)+(q.Range!=0?1:0)+(q.Soft>0?1:0);
        return changes>1?label+" +":label;
    }
    private static string ShortLaw(Law q)
    {
        var text=$"G {Num(q.G)}   ·   p {Num(q.P)}   ·   r₀ {Num(q.R0)}";
        if(q.Soft!=0)text+="   ·   软化";
        if(q.Range!=0)text+="   ·   截断";
        if(q.RepelRadius!=0)text+="   ·   反转";
        if(q.SignedPairs||q.Pairs.Length>0)text+="   ·   配对";
        if(q.Formula!="")text+="   ·   公式";
        if(q.Curve.Length>1)text+="   ·   手绘";
        if(q.Wave!=0)text+="   ·   调制";
        if(q.Drag!=0)text+="   ·   γ "+Num(q.Drag);
        if(q.Field!=V.Zero)text+="   ·   外场";
        if(q.Extras.Length>0)text+="   ·   单体加速";
        return text;
    }
    private static string Conservation(Law q,bool tree=false)
    {
        if(tree)return "树近似没有逐对抵消保证。请用直接计算核对守恒量。";
        if(q.Driven){
            if(!q.StaticPower)return "外力可以改变动量和角动量。叠加了非标准径向项，未计算完整的机械能收支。";
            if(q.Drag>0&&q.Field==V.Zero&&q.Extras.Length==0)
                return "阻力耗散机械能，动量和轨道角动量按 exp(−γt) 衰减。按 I 查看功与守恒。";
            return "外场或单体加速度会做功，并可能产生合力和力矩。按 I 查看功与守恒。";
        }
        if(q.UsesTime||q.UsesSpeed)return "内力沿连线成对抵消，线动量和角动量守恒。时变或速度项下机械能未必守恒。";
        if(!q.HasPotential)return "静态中心内力保持线动量和角动量。未对这条径向规则求势能，能量栏留空。";
        return "机械能、线动量和轨道角动量可核对。统计仅含双向天体，接触或编辑后重新起算。";
    }
    private void RuleDialog()
    {
        var (x,y,w)=Dialog("定律编辑器"+(Multi?"    /    宇宙 "+W.Name:""),1030,742,
            "本页使用内部单位 L、M、T。应用前只修改草稿，应用后可用 Ctrl+Z 回到修改前。");
        Button(R(x+w-211,y+19,167,37),"lawReference","参数手册   F1",RuleHelp,icon:"book");
        Segments(R(x,y+101,w,44),"ruleTab",RuleSections,_ruleTab,n=>{_ruleTab=n;_lawError="";});
        var q=_rules;
        float col=w/2-26,a=x+col+52,t=y+176;
        void Parameter(float left,float yy,string name,string key,double current,Action<double> fn,double min=0,double max=1e25)=>
            Row(left,yy,col,name,Num(current,8),"law"+key,()=>Numeric(name,current,fn,min,max));
        switch(_ruleTab){
            case 0:
                Section(x,t,"基础幂律","galaxy",Blue);
                Parameter(x,t+47,"G   引力常数    ·   L³/(M T²)","G",q.G,v=>q.G=v,-1e24,1e24);
                Parameter(x,t+87,"p   衰减指数","P",q.P,v=>q.P=v,-100,100);
                Parameter(x,t+127,"r₀   参考距离    ·   L","R0",q.R0,v=>q.R0=v,1e-20);
                Stroke(x,t+156,x+col,t+156,Line);
                Section(x,t+186,"近远距离","tune",Gold);
                Parameter(x,t+231,"ε   软化长度    ·   L","Soft",q.Soft,v=>q.Soft=v);
                Parameter(x,t+271,"最大作用距离    ·   L","Range",q.Range,v=>q.Range=v);
                Parameter(x,t+311,"近距离反转半径    ·   L","Repel",q.RepelRadius,v=>q.RepelRadius=v);
                Box(R(a-12,t-12,col+12,348),Sheet,14,Edge);
                Section(a+10,t+19,"径向力模型","orbits",Blue);
                Txt("ρ = √(r² + ε²)",a+11,t+67,18,TextInk,col-24);
                Txt("F = G(t) m₁m₂ (r₀ / ρ)ᵖ × r / (ρ r₀²)",a+11,t+104,18,TextInk,col-24);
                TextBlock("正值沿连线指向对方。保持 G 为正、p 为 2、其他修正关闭，就得到牛顿平方反比引力。",a+11,t+151,col-36,15,Soft,24,3);
                TextBlock("距离限制用真实间距 r。正好到达上限仍施力，小于反转半径才变号。两个距离都设为 0 可关闭。",a+11,t+223,col-36,14,Soft,22,3);
                Button(R(a+11,t+282,198,37),"goPairs","指定一对天体",()=>_ruleTab=5,true,"compare");
                Button(R(a+223,t+282,200,37),"goProbe","试算当前作用力",()=>_ruleTab=6,icon:"chart");break;
            case 1:CollisionSettings(x,t+13,w,col,a);break;
            case 2:FormulaEditor(x,t,w);break;
            case 3:CurveEditor(x,t,w);break;
            case 4:
                Section(x,t,"周期调制","clock",Sky);
                Parameter(x,t+44,"调制幅度 A","Wave",q.Wave,v=>q.Wave=v,-1e8,1e8);
                Parameter(x,t+82,"调制周期 P   ·   T","Period",q.Period,v=>q.Period=v,1e-20);
                Stroke(x,t+111,x+col,t+111,Line);
                Section(x,t+141,"惯性系外力","tune",Blue);
                Parameter(x,t+185,"线性阻力 γ   ·   1/T","Drag",q.Drag,v=>q.Drag=v);
                for(int i=0;i<(W.Planar?2:3);i++){
                    int n=i;Parameter(x,t+225+40*i,"均匀外场  a"+Axes[i]+"   ·   L/T²","Force"+i,Component(q.Field,i),v=>q.Field=Component(q.Field,n,v),-1e24);
                }
                ShowFacts(a,t+4,col,"G(t) = G × [1 + A sin(2πt / P)]","A 为 0 时不调制。先试 A = 0.1，P = 4 T。引力强度每 4 T 重复一次。幅度绝对值大于 1 时还可能反向。",Sky);
                ShowFacts(a,t+135,col,"外加速度 = 均匀外场 − γv + 单体加速度","阻力朝惯性速度的反方向。正阻力会耗散机械能，沿收缩轨道运动的天体仍可能变快。均匀外场同时推动所有天体，单体加速度只作用于指定编号。",Gold);
                Button(R(a,t+284,214,39),"extraPage","指定单体加速度",()=>_ruleTab=5,true,"arrow");
                Button(R(a+232,t+284,174,39),"clearDrives","清除外场与阻力",()=>{q.Field=default;q.Drag=0;},hint:"保留周期调制和单体加速度");
                break;
            case 5:PairEditor(x,t,w);break;
            case 6:ProbeEditor(x,t,w);break;
        }
        Stroke(x,y+540,x+w,y+540,Line);
        Txt(ShortLaw(q),x,y+567,14,Blue,w);
        if(_lawError!="")TextBlock(_lawError,x,y+601,w,14,Rose,22,2);
        else if(PendingLab is {} practice){
            var caption=practice.Id switch{
                "formula"=>"在公式页点「重建牛顿力」，再核对 p 已变成 0。",
                "brush"=>$"在手绘页把第 64 号节点设为 {practice.Value:G4}，核对距离 1 L 的乘子。",
                _=>$"在调制与外场页把 γ 设为 {practice.Value:G4}，保留其他参数。"};
            Txt("练习   /   "+caption,x,y+606,15,Gold,w);
        }else{
            Txt(Conservation(q),x,y+598,14,Gold,w);
            string note=q.LegacyVelocity?"旧档沿用原速度积分。重新编辑公式可切换到步末迭代。":
                q.UsesSpeed?"速度相关公式在步末迭代求解。不收敛时所有组停在上一步。":
                q.Wave!=0&&q.Period<=W.Dt*20?"当前调制周期内最多只有 20 步。建议减小步长，并以半步长复算。":
                q.Range!=0||q.RepelRadius!=0?"截断或反转会让力突变。穿越边界时请对照更小步长。":"守恒判断针对无接触、无编辑的直接积分段。";
            Txt(note,x,y+628,13,Dim,w);
        }
        Button(R(x,y+675,168,41),"lawDefault","恢复牛顿引力",()=>{_rules=new();ResetCurve();_lawError="";},icon:"reset",hint:"清除所有引力修正和外加速度，保留碰撞设置。");
        if(PendingLab!=null)Button(R(x+184,y+675,141,41),"labExample","填入示例",FillRuleExample,true,"book");
        Button(R(x+w-260,y+675,104,41),"lawCancel","取消",Dismiss);
        Button(R(x+w-142,y+675,142,41),"lawApply","应用定律",ApplyRules,primary:true);
    }
}
