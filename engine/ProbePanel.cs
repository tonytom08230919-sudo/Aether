using Aether.Physics;
using Godot;
namespace Aether;

public partial class Main
{
    private void ProbeEditor(float x,float t,float w)
    {
        float col=w/2-27,right=x+w-col;
        RuleSelector(x,t+10,col,true);RuleSelector(right,t+10,col,false);
        Stroke(x,t+51,x+w,t+51,Line);
        if(W.Bodies.Count<2){
            Txt("需要两颗天体才能核对成对作用。请先在画布上添加天体。",x,t+100,16,Soft);return;
        }
        var a=W.Bodies[_subject];var b=W.Bodies[_source];
        Row(x,t+80,col,"假想距离   r   ·   L",Num(_probeR,10),"probeR",
            ()=>Numeric("核对距离",_probeR,r=>_probeR=r,0));
        Row(x,t+119,col,"相对速率   v   ·   L/T",Num(_probeV,10),"probeV",
            ()=>Numeric("核对速率",_probeV,v=>_probeV=v,0));
        Row(x,t+158,col,"模拟时刻   t   ·   T",Num(_probeT,10),"probeT",
            ()=>Numeric("核对时刻",_probeT,v=>_probeT=v));
        Button(R(x,t+187,141,36),"probeCurrent","读当前值",ReadInputs,true,"reset");
        Button(R(x+155,t+187,141,36),"probeDouble","距离加倍",()=>_probeR=Math.Min(_probeR*2,1e32));
        Button(R(x+310,t+187,col-310,36),"probeHalf","距离减半",()=>_probeR*=.5);
        var q=_rules;
        double low=_probeR*.5,high=_probeR==0?1:_probeR*1.5;
        try{
            var f=q.Probe(a,b,_probeR,_probeV,_probeT);
            double force=f.RadialForce;
            string direction=force>0?"吸引":force<0?"排斥":"无成对力";
            Txt($"{direction}     F = {Num(force,10)}   ML/T²",x,t+257,18,force<0?Rose:Blue,col,HorizontalAlignment.Left,_bold);
            string info=a.Mode==Gravity.None?"受力对象已关闭引力。":b.Mode!=Gravity.Mutual?"所选引力源不施加引力。":
                !f.InRange?"超过最大作用距离。":f.PairSign==0?"此配对已屏蔽。":
                $"G(t) = {Num(f.EffectiveG,6)}    符号 {f.PairSign}    距离反转 {(f.Reversed?"开":"关")}";
            Txt(info,x,t+292,14,Soft,col);
            Txt(f.Expression is {} e?$"公式 f = {Num(e,8)}      手绘 k = {Num(f.Curve,8)}":"未调用公式",x,t+320,14,Soft,col);
        }catch(Exception ex)when(ex is SimulationFault or ArgumentException or ArithmeticException){
            TextBlock(ex.Message,x,t+249,col,14,Rose,22,4);
        }
        Txt("径向力 F  /  ML/T²",right,t+80,15,TextInk,col);
        Right($"#{a.Id}  受  #{b.Id}  作用",right+col,t+80,14,Gold,232);
        var graph=R(right+10,t+118,col-20,140);
        Box(graph.Grow(9),Sheet,9,Edge);
        const int count=96;
        Span<double> values=stackalloc double[count+1];
        bool gaps=false;double scale=0;
        for(int i=0;i<=count;i++){
            double r=i==count/2&&_probeR>0?_probeR:low+(high-low)*i/count;
            try{
                values[i]=q.Probe(a,b,r,_probeV,_probeT).RadialForce;
                scale=Math.Max(scale,Math.Abs(values[i]));
            }catch(Exception ex)when(ex is ArgumentException or SimulationFault or ArithmeticException){
                values[i]=double.NaN;gaps=true;
            }
        }
        var c=graph.GetCenter();
        Stroke(graph.Position.X,c.Y,graph.End.X,c.Y,Dim);
        for(int i=1;i<=3;i++)Stroke(graph.Position.X+graph.Size.X*i/4,graph.Position.Y,graph.Position.X+graph.Size.X*i/4,graph.End.Y,Line);
        float Y(double v)=>scale==0?c.Y:c.Y-(float)(v/scale)*graph.Size.Y*.46f;
        float X(int i)=>graph.Position.X+graph.Size.X*i/count;
        for(int i=1;i<=count;i++){
            if(!double.IsFinite(values[i])||!double.IsFinite(values[i-1]))continue;
            Stroke(X(i-1),Y(values[i-1]),X(i),Y(values[i]),values[i]<0?Rose:Blue,2);
        }
        int pick=_probeR==0?0:count/2;
        Stroke(X(pick),graph.Position.Y,X(pick),graph.End.Y,Alpha(Gold,.7f));
        if(double.IsFinite(values[pick]))DrawCircle(new(X(pick),Y(values[pick])),5,Gold,true,-1,true);
        Txt(Num(low)+" L",right,t+285,13,Soft,128);
        Mid("纵轴 ±"+Num(scale),R(c.X-104,t+272,208,26),13,Dim);
        Right(Num(high)+" L",right+col,t+285,13,Soft);
        Txt(gaps?"有无法求值的距离，曲线留空。请检查公式定义域。":"正值相吸，负值相斥。仅含成对力，不含外加速度。",right,t+320,14,gaps?Gold:Soft,col);
    }
}
