using Aether.Physics;
using Godot;
using System.Text.Json;

namespace Aether;
public partial class Main
{
    private ForceAudit? _audit;
    private ScaleStudy? _study;
    private SolverStudy? _timedStudy;
    private ForceAudit[]? _scan;
    private double _rmsBudget=.20,_pctBudget=1;
    private bool _higher;
    private int _reviewPage;
    private double _angle=.55;
    private int _members=768;
    private CancellationTokenSource? _studyStop;
    private void Processing()
    {
        _angle=W.Opening;_higher=W.Quadrupole||!W.Tree;_audit=null;_study=null;_timedStudy=null;_scan=null;_reviewPage=0;
        _libPlanar=W.Planar;Modal("compute");
    }
    private void Opening(double theta){_angle=theta;_audit=_scan?.FirstOrDefault(a=>a.Opening==theta);_study=null;_timedStudy=null;}
    private void ReviewForces(bool evolve,bool scan=false)
    {
        if(!W.Law.Standard||W.Law.P!=2||W.Law.SignedPairs)throw new SimulationFault("复核需要纯平方反比引力，允许软化。");
        if(W.Bodies.Count<2||W.SourceCount==0)throw new SimulationFault("请先添加两颗天体，其中至少一颗是双向引力源。");
        var snapshot=W.Copy(false);var theta=_angle;bool higher=_higher;
        ForceAudit? audit=null;ScaleStudy? study=null;ForceAudit[]? rows=null;
        _studyStop=new();
        var token=_studyStop.Token;
        AsyncFile(scan?"正在比较六档树开角    ·    Esc 取消":evolve?"正在用三个副本复算轨道    ·    Esc 取消":"正在逐对复核加速度    ·    Esc 取消",()=>{
            if(scan)rows=snapshot.Scan(OpeningScan.Candidates,snapshot.SourceCount<=6000?100000:2048,higher,token);
            else if(evolve)study=ScaleStudy.Run(snapshot,theta,higher,token);
            else audit=snapshot.Audit(theta,snapshot.SourceCount<=6000?100000:2048,higher,stop:token);
            token.ThrowIfCancellationRequested();
        },()=>{
            if(scan)_scan=rows;else if(evolve)_study=study;else _audit=audit;
            _modal="compute";_reviewPage=scan?3:evolve?1:0;
        });
    }
    private void SaveReview()
    {
        string path=Path.Combine(Exports,"计算复核 "+Stamp+".json");
        var data=new{group=W.Name,time=W.Time,step=W.Steps,h=W.Dt,planar=W.Planar,seed=W.Seed,
            count=W.Bodies.Count,sources=W.SourceCount,g=W.Law.G,epsilon=W.Law.Soft,theta=_angle,quadrupole=_higher,
            units="L M T",undefinedRatio=-1,contactInReplay="Ignore",snapshot=_audit,replay=_study,scan=_scan,
            benchmark=_timedStudy,requestedSpeed=_sim.Speed,
            rmsCeiling=_rmsBudget/100,p95Ceiling=_pctBudget/100,suggested=_scan==null?null:OpeningScan.Suggest(_scan,_rmsBudget/100,_pctBudget/100)?.Opening};
        AsyncFile("正在保存复核结果…",()=>File.WriteAllText(path,JsonSerializer.Serialize(data,Indented)),()=>{
            _modal="compute";Notice("已导出   "+path,6);
        });
    }
    private void ComputeDialog()
    {
        var (x,y,w)=Dialog("算力与精度",972,715,"双精度固定步长。先用右侧复核候选设置，应用后才改变求解方式。按 F1 查看建议。");
        int sources=W.SourceCount,probes=W.Bodies.Count(b=>b.Mode==Gravity.Passive);
        float col=365,rx=x+col+32,rw=w-col-32;
        Section(x,y+113,"当前宇宙   "+W.Name,"galaxy",Blue);
        Right(W.Planar?"二维运动":"三维运动",x+col,y+113,14,Sky,92);
        Row(x,y+151,col,"计算方式",W.Tree?(W.Quadrupole?"树近似 · 四极矩":"树近似 · 质心")+"   θ "+Num(W.Opening):"逐对直接计算","",ink:W.Tree?Gold:Blue,plain:true);
        Row(x,y+185,col,"双向引力源  /  测试粒子",sources+"  /  "+probes,"");
        Row(x,y+219,col,"步长 h  /  软化 ε",Num(W.Dt,5)+" T  /  "+Num(W.Law.Soft,4)+" L","");
        Stroke(x,y+248,x+col,y+248,Line);
        Row(x,y+281,col,"候选开角 θ",Num(_angle),"opening",()=>Numeric("开角参数 θ",_angle,Opening,.05,1));
        Slider(R(x+4,y+302,col-8,26),"treeSlide",_angle,.05,1,v=>Opening(Math.Round(.05+.95*v,2)),Sky);
        for(int i=0;i<3;i++){
            var n=i;double theta=new[]{.30,.55,.8}[i];
            Button(R(x+i*(col+8)/3,y+337,(col+8)/3-8,33),"angle"+n,new[]{"精细  0.30","均衡  0.55","快速  0.80"}[i],()=>Opening(theta),_angle==theta,sz:13);
        }
        Switch(x,y+400,"quadCorrection","远处星团的四极矩修正",_higher,()=>{_higher=!_higher;_scan=null;Opening(_angle);},col,ParameterHint("quadCorrection"));
        TextBlock(_higher?"保留远处质量分布的形状。较小的 θ 通常更精确，也会花更多时间。":"远处只保留总质量与质心。树近似只支持纯平方反比，可保留软化。",x,y+438,col,14,Soft,21,2);
        Button(R(x,y+491,135,40),"directSolve","逐对计算",()=>{
            if(W.Tree)Change(g=>g.Tree=false,"逐对直接计算");
            Dismiss();
        },!W.Tree);
        Button(R(x+146,y+491,col-146,40),"treeSolve",W.Contact==Contact.Ignore?"应用树近似":"忽略接触并应用树近似",()=>{
            if(!W.Law.Standard||W.Law.P!=2||W.Law.SignedPairs)throw new SimulationFault("请先恢复纯平方反比引力。");
            if(!W.Tree||W.Opening!=_angle||W.Quadrupole!=_higher)
                Change(g=>{g.Contact=Contact.Ignore;g.Tree=true;g.Opening=_angle;g.Quadrupole=_higher;},
                    "树近似   θ = "+Num(_angle)+(_higher?" · 四极矩":" · 质心"));
            Dismiss();
        },W.Tree,primary:!W.Tree);
        Box(R(rx,y+96,rw,436),Sheet,14,Edge);
        float a=rx+20,width=rw-40;
        Segments(R(a,y+113,width,43),"reviewPage",["加速度快照","短程轨道","如何选择","开角扫描","本机测速"],_reviewPage,n=>_reviewPage=n);
        if(_reviewPage==4)SpeedPanel(a,y,width);
        else if(_reviewPage==3)ScanPanel(a,y,width);
        else if(_reviewPage==2){
            string[] titles=["逐对计算   ·   先用它做对照","树近似   ·   大量双向天体","测试粒子   ·   星环和流线"];
            string[] texts=["逐个相加所有引力源的贡献，支持扩展定律与接触。用「短程轨道」比较步长减半后的变化。",
                "按开角合并远处的引力源，可能有动量漂移，不提供完整能量。先扫开角，再用「本机测速」看能否提速。",
                "只受引力，不对母星或彼此施力。粒子数与引力源数分别计数。播放时看实际 T/s 能否跟上设定值。"];
            for(int i=0;i<3;i++){
                Txt(titles[i],a,y+193+i*108,16,new[]{Blue,Gold,Sky}[i],width,HorizontalAlignment.Left,_bold);
                TextBlock(texts[i],a,y+226+i*108,width,14,Soft,22,3);
            }
        }else{
            if(_reviewPage==0&&_audit is {} b){
                static string Pct(double v)=>v<0?"—":(100*v).ToString("G4")+" %";
                Row(a,y+189,width,"加速度相对均方根",Pct(b.RelativeRms),"",ink:Blue);
                Row(a,y+223,width,"单体相对差   P95  /  最大",Pct(b.P95Relative)+"  /  "+Pct(b.PeakRelative),"");
                Row(a,y+257,width,"最大绝对差",Num(b.PeakAbsolute,5)+" L/T²","");
                Row(a,y+291,width,"双向源合力残差占比",Pct(b.NetResidual),"");
                Row(a,y+325,width,"逐对  /  树近似（单线程）",$"{b.DirectMs:0.00} / {b.TreeMs:0.00} ms","");
                if(b.Quadrupole)Row(a,y+359,width,"弱合力细算  /  细算前最大差",$"{b.Refined} 颗  /  "+Pct(b.InitialPeakRelative),"");
                TextBlock($"复核 {b.Targets} / {b.Count} 颗，单体相对差排除零参考值。抽样或分母为零时相应比值留空。耗时含建树，单次快照不能界定长期误差。",a,y+393,width,14,Dim,22,3);
            }else if(_reviewPage==1&&_study is {} s){
                Txt($"各 {s.Targets} 颗   ·   推进 {s.Steps} × {Num(s.H,6)} T   ·   均方根差",a,y+192,14,TextInk,width);
                Right("位置  L",a+width-156,y+232,13,Dim,125);
                Right("速度  L/T",a+width,y+232,13,Dim,146);
                void Diff(string label,StateGap gap,int i){
                    var yy=y+267+i*40;
                    Txt(label,a,yy,14,Soft,width-245);Right(Num(gap.PositionRms,5),a+width-156,yy,14,Sky,126,_mono);
                    Right(Num(gap.SpeedRms,5),a+width,yy,14,Blue,148,_mono);
                }
                Diff("树 h 与逐对 h",s.OpeningGap,0);Diff("逐对 h 与逐对 h/2",s.StepGap,1);Diff("树 h 与逐对 h/2",s.CombinedGap,2);
                TextBlock($"树近似的总动量变化为 {Num(s.MomentumDrift)} ML/T。前两行分别比较算法与步长。三组均忽略接触，半步长解仍有积分误差。",a,y+390,width,14,Dim,22,3);
            }else{
                bool force=_reviewPage==0;
                Section(a,y+201,force?"逐对复核当前加速度":"分清近似误差和步长误差","chart",Sky);
                TextBlock(force?"同一时刻、同一软化长度下，把树近似结果与逐对求和进行比较。引力源不超过 6,000 颗时，复核所有受力目标。更大系统均匀抽取至多 2,048 颗。":
                    "在三个独立副本中，从此刻开始分别用树近似、逐对计算和半步长逐对计算，比较同一时长内的位置和速度。三组都忽略接触，不改变原实验。",a,y+247,width,15,Soft,26,5);
                TextBlock(force?"先用 θ = 0.55，再用 0.30。注意弱引力处的相对差可能较大，请同时看绝对差。":
                    $"当前规模建议复算 {ScaleStudy.SuggestedSteps(W)} 步。短程差异不能外推到长期，近距离相遇尤其要缩小步长。",a,y+380,width,14,Dim,23,3);
            }
            if(_audit!=null||_study!=null)Button(R(a,y+473,140,39),"saveReview","导出结果",SaveReview,icon:"download");
            Button(R(a+width-169,y+473,169,39),_reviewPage==0?"audit":"shortStudy",_reviewPage==0?"逐对复核":"复算三个副本",()=>ReviewForces(_reviewPage==1),primary:true);
        }
        Stroke(x,y+558,x+w,y+558,Line);
        Section(x,y+590,"按规模新建","plus",Sky);
        Row(x+218,y+590,183,"种子",_seed.ToString(),"cseed",()=>WholeNumber("生成种子",_seed,0,int.MaxValue,n=>_seed=n,"cseed"));
        Right("沿用当前维度，未保存的修改会先存入收藏",x+w,y+590,13,Dim,w-420);
        Row(x,y+650,195,"双向成员",_members.ToString(),"members",()=>WholeNumber("自引力星团 · 成员数",_members,8,6000,n=>_members=n,"members"));
        Button(R(x+216,y+630,188,40),"cluster","新建自引力星团",()=>NewScene("cluster"),icon:"galaxy");
        Row(x+463,y+650,201,"测试粒子",_particleCount.ToString(),"particles",()=>WholeNumber("星尘环 · 测试粒子数",_particleCount,1,60000,n=>_particleCount=n,"particles"));
        Button(R(x+w-217,y+630,217,40),"makeBelt","新建双引力源星尘环",()=>NewScene("belt"),icon:"orbits");
    }
}
