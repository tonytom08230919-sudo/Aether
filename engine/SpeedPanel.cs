using Aether.Physics;
using Godot;
namespace Aether;

public partial class Main
{
    private void TimeSolvers()
    {
        var snapshot=W.Copy(false);var theta=_angle;bool higher=_higher;
        _studyStop=new();var token=_studyStop.Token;
        SolverStudy? result=null;
        AsyncFile("正在交替测量逐对计算与树近似    ·    Esc 取消",
            ()=>result=SolverStudy.Run(snapshot,theta,higher,token),
            ()=>{_timedStudy=result;_modal="compute";_reviewPage=4;});
    }
    private void SpeedPanel(float x,float y,float width)
    {
        if(_timedStudy is {} result){
            Txt($"目标 {Num(_sim.Speed,4)} T/s   ·   先试跑，再取三轮中位数，每轮计 {result.Steps} 步",x,y+187,14,Soft,width);
            float right=x+width;
            Right("每步耗时",right-149,y+225,13,Dim,122);
            Right("物理推进速度",right,y+225,13,Dim,143);
            double ceiling=Math.Max(result.Direct.SimulatedPerSecond,result.Tree.SimulatedPerSecond);
            void Entry(string title,StepTiming data,Color color,float top){
                Txt(title,x,top,15,TextInk,width-279,HorizontalAlignment.Left,_bold);
                Right(Num(data.Median,4)+" ms",right-149,top,14,Soft,126,_mono);
                Right(Num(data.SimulatedPerSecond,4)+" T/s",right,top,14,color,143,_mono);
                Box(R(x,top+16,width,4),Edge,2);
                Box(R(x,top+16,Math.Max(2,width*(float)(data.SimulatedPerSecond/ceiling)),4),color,2);
            }
            Entry("逐对计算",result.Direct,Blue,y+253);
            Entry("树近似   θ "+Num(result.Theta),result.Tree,Sky,y+307);
            Txt($"计入预热共 {result.Steps+result.Warmup} 步   ·   位置均方根差 {Num(result.Gap.PositionRms,4)} L",x,y+361,14,TextInk,width);
            double spread=Math.Max(result.Direct.Spread,result.Tree.Spread);
            string tip=spread>.30?"三轮耗时相差较大，建议关闭其他重负载任务后重测。":
                result.Direct.SimulatedPerSecond>=_sim.Speed?"逐对计算达到目标，可先用它核对轨道。":
                result.Tree.SimulatedPerSecond>=_sim.Speed?"树近似达到目标。请先确认开角和步长误差能接受。":
                "两种算法都跟不上。可降低播放速度或减少双向源。";
            TextBlock(tip+"这里只计物理，未计绘制和历史归档。播放后再检查实际 T/s。",x,y+397,width,14,Soft,21,3);
            Button(R(x,y+473,138,39),"saveReview","导出结果",SaveReview,icon:"download");
        }else{
            Section(x,y+204,"在这台电脑上，哪种算法更快？","chart",Blue);
            TextBlock("用相同初态、软化和步长比较逐对计算与候选树近似，均忽略接触。先各试跑一次，再交替测三轮。每轮跳过开头两步，取三轮每步平均耗时的中位数。",x,y+245,width,15,Soft,24,5);
            TextBlock("这里测量完整的物理步。快照只测单线程加速度，无法直接推算播放速度。测速在独立副本上运行，按 Esc 可取消。",x,y+371,width,14,Dim,22,4);
        }
        Button(R(x+width-168,y+473,168,39),"timeSolvers",_timedStudy==null?"开始测速":"重新测速",TimeSolvers,primary:true);
    }
}
