using Aether.Physics;
using Godot;
namespace Aether;
public partial class Main
{
    private void ScanPanel(float x,float y,float w)
    {
        Row(x,y+189,w*.51f,"均方根上限",Num(_rmsBudget)+" %","rmsBudget",()=>Numeric("加速度相对均方根上限   ·   %",_rmsBudget,v=>_rmsBudget=v,0,1000));
        Row(x+w*.56f,y+189,w*.44f,"P95 上限",Num(_pctBudget)+" %","p95Budget",()=>Numeric("单体相对差 P95 上限   ·   %",_pctBudget,v=>_pctBudget=v,0,1000));
        if(_scan==null){
            Section(x,y+247,"用当前快照挑选开角","chart",Blue);
            TextBlock("逐对求和一次，再对同一批天体试六个开角。会标出同时满足两项上限的最大开角，通常更省时。",x,y+288,w,15,Soft,26,4);
            TextBlock("结果只适用于当前快照。请再试短程轨道，并在演化后重新检查。计时含建树，按单线程比较，不代表实际播放帧率。",x,y+385,w,14,Dim,22,4);
        }else{
            var suggest=OpeningScan.Suggest(_scan,_rmsBudget/100,_pctBudget/100);
            string FormatPct(double value)=>value<0?"—":(100*value).ToString("G4")+" %";
            Txt("开角 θ",x+9,y+228,13,Dim);
            Right("相对均方根",x+203,y+228,13,Dim,132);
            Right("单体 P95",x+342,y+228,13,Dim,129);
            Right("单线程 ms",x+w-9,y+228,13,Dim,122);
            for(int i=0;i<_scan.Length;i++){
                var m=_scan[i];float t=y+259+28*i;
                var rect=R(x,t-13,w,26);
                bool pass=m.RelativeRms>=0&&m.P95Relative>=0&&m.RelativeRms<=_rmsBudget/100&&m.P95Relative<=_pctBudget/100;
                var ink=pass?Blue:Soft;
                if(Hover(rect)||m.Opening==_angle||m==suggest)Box(rect,m==suggest?Highlight:Highlight,6);
                Txt(m.Opening.ToString("0.00"),x+9,t,14,ink,60,HorizontalAlignment.Left,_mono);
                if(m==suggest)Icon("check",new(x+64,t),14,Blue);
                Right(FormatPct(m.RelativeRms),x+203,t,14,ink,132,_mono);
                Right(FormatPct(m.P95Relative),x+342,t,14,ink,129,_mono);
                Right(m.TreeMs.ToString("0.00"),x+w-9,t,14,Sky,122,_mono);
                Hit(rect,"scanRow"+i,()=>{Opening(m.Opening);_reviewPage=0;},"将这一行填入左侧候选并查看快照详情，尚不应用。");
            }
            Txt(suggest==null?"没有可用档位。建议改用逐对计算或减小开角。":
                $"建议 θ = {suggest.Opening:0.00}    ·   本次 {suggest.Targets} 颗，点击任意一行可查看详情。",x,y+439,14,suggest==null?Gold:Blue,w);
            Button(R(x,y+473,126,39),"saveReview","导出结果",SaveReview,icon:"download");
            if(suggest!=null)Button(R(x+138,y+473,156,39),"useSuggested","填入建议开角",()=>{
                Opening(suggest.Opening);_reviewPage=0;
            },true,hint:"只设置左侧候选，按「应用树近似」生效。");
        }
        Button(R(x+w-161,y+473,161,39),"scanForce",_scan==null?"扫描六档开角":"重新扫描",()=>ReviewForces(false,true),primary:true);
    }
}
