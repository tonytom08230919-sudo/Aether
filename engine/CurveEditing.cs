using Aether.Physics;
using Godot;
namespace Aether;
public partial class Main
{
    private int _node;
    private sealed record CurveEdit(double[] Samples,double Domain,int Node);
    private readonly List<CurveEdit> _undoCurve=[],_redoCurve=[];
    private string _curveFile="";
    private int NodeCount=>_rules.Curve.Length>1?_rules.Curve.Length:129;
    private double SampleK(int n)=>_rules.Curve.Length>1?_rules.Curve[n]:1;
    private void ResetCurve()
    {
        _node=NodeCount/2;_curveLast=-1;_undoCurve.Clear();_redoCurve.Clear();_curveFile="";
    }
    private CurveEdit SnapshotCurve()=>new([.._rules.Curve],_rules.CurveDomain,_node);
    private void StartCurveEdit(bool initialize=true)
    {
        _undoCurve.Add(SnapshotCurve());if(_undoCurve.Count>64)_undoCurve.RemoveAt(0);
        _curveFile="";_lawError="";_redoCurve.Clear();
        if(initialize&&_rules.Curve.Length==0)_rules.Curve=Enumerable.Repeat(1d,129).ToArray();
    }
    private void UndoCurve(bool redo)
    {
        var from=redo?_redoCurve:_undoCurve;
        if(from.Count==0||_drag=="drawCurve")return;
        (redo?_undoCurve:_redoCurve).Add(SnapshotCurve());
        var prev=from[^1];from.RemoveAt(from.Count-1);
        _rules.Curve=prev.Samples;_rules.CurveDomain=prev.Domain;_node=prev.Node;
        _curveLast=-1;_curveFile="";_lawError="";
    }
    private void DrawSamples(Rect2 r,float fraction)
    {
        if(_curveLast<0)StartCurveEdit();
        int n=(int)Math.Round(fraction*(NodeCount-1));
        double k=Math.Clamp(2-4d*(_mouse.Y-r.Position.Y)/r.Size.Y,-2,2);
        var a=_rules.Curve;
        if(_curveLast>=0&&_curveLast!=n){
            int start=_curveLast;
            for(int j=start+Math.Sign(n-start);j!=n;j+=Math.Sign(n-start))
                a[j]=a[start]+(k-a[start])*(j-start)/(n-start);
        }
        _curveLast=_node=n;a[n]=k;
    }
    private void SaveSamples()
    {
        var path=Path.Combine(Exports,"curve-"+Stamp+".csv");
        try{
            using var file=new StreamWriter(new FileStream(path,FileMode.CreateNew,System.IO.FileAccess.Write,FileShare.None),new System.Text.UTF8Encoding(false));
            file.WriteLine("node,r_L,k,midpoint_r_L,midpoint_k,target_id,source_id,speed_L_T,time_T,F_ML_T2,midpoint_F_ML_T2,status,midpoint_status");
            string ForceAt(double pos,out string status){
                if(W.Bodies.Count<2){status="no_pair";return "";}
                try{
                    var f=_rules.Probe(W.Bodies[_subject],W.Bodies[_source],pos,_probeV,_probeT);
                    status=f.Expression==null?"inactive":"active";
                    return f.RadialForce.ToString("R",System.Globalization.CultureInfo.InvariantCulture);
                }catch(Exception ex)when(ex is ArgumentException or SimulationFault or ArithmeticException){
                    status="undefined";return "";
                }
            }
            string pair=W.Bodies.Count>=2?$"{W.Bodies[_subject].Id},{W.Bodies[_source].Id}":",";
            int last=NodeCount-1;
            for(int i=0;i<=last;i++){
                double r=_rules.CurveDomain*(i/(double)last);
                file.Write(FormattableString.Invariant($"{i},{r:R},{SampleK(i):R},"));
                string fm="",midStatus="";
                if(i<last){
                    double mid=_rules.CurveDomain*((i+.5)/last);
                    file.Write(FormattableString.Invariant($"{mid:R},{_rules.CurveAt(mid):R}"));
                    fm=ForceAt(mid,out midStatus);
                }else file.Write(",");
                var f=ForceAt(r,out var status);
                file.WriteLine(FormattableString.Invariant($",{pair},{_probeV:R},{_probeT:R},{f},{fm},{status},{midStatus}"));
            }
            _lawError="";_curveFile=path;
        }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){
            _lawError="写入节点表失败。"+ex.Message;
        }
    }
    private void CurveEditor(float x,float t,float w)
    {
        var q=_rules;int last=NodeCount-1;
        Section(x,t,"手绘乘子 k","edit",Blue);
        var r=R(x+45,t+40,516,225);
        Txt(q.Curve.Length==0?"尚未绘制，默认 k = 1":$"{NodeCount} 个等距节点",x+178,t,14,Sky,177);
        Button(R(x+364,t-16,199,32),"drawPower","基础指数 p = "+Num(q.P,5),()=>
            Numeric("曲线所乘的基础指数 p",q.P,v=>q.P=v,-100,100),q.P==0,"edit");
        Box(r.Grow(7),Sheet,10,Edge);
        float X(int i)=>r.Position.X+r.Size.X*i/last;
        float Y(double k)=>r.Position.Y+(float)((2-Math.Clamp(k,-2,2))*.25)*r.Size.Y;
        for(int i=0;i<=8;i++){
            float a=r.Position.X+r.Size.X*i/8;Stroke(a,r.Position.Y,a,r.End.Y,Alpha(Edge,.62f));
            if(i%2==0)Mid(Num(q.CurveDomain*(i/8d),5),R(a-49,r.End.Y+14,98,22),13,Soft);
        }
        for(int i=-2;i<=2;i++){
            Stroke(r.Position.X,Y(i),r.End.X,Y(i),i==0?Dim:Edge);
            Right(i.ToString(),x+28,Y(i),13,i<0?Rose:Soft,28);
        }
        for(int i=1;i<=last;i++)
            Stroke(X(i-1),Y(SampleK(i-1)),X(i),Y(SampleK(i)),SampleK(i)<0?Rose:Blue,2.4f);
        float sx=X(_node),sy=Y(SampleK(_node));Stroke(sx,r.Position.Y,sx,r.End.Y,Alpha(Gold,.75f));
        DrawCircle(new(sx,sy),5.5f,Gold,true,-1,true);DrawCircle(new(sx,sy),2.7f,White,true,-1,true);
        if(Hover(r)&&_drag!="drawCurve"){
            float u=Math.Clamp((_mouse.X-r.Position.X)/r.Size.X,0,1);
            double pos=q.CurveDomain*u,k=q.CurveAt(pos);
            Stroke(_mouse.X,r.Position.Y,_mouse.X,r.End.Y,Soft);
            DrawCircle(new(_mouse.X,Y(k)),4,TextInk,true,-1,true);
            Txt($"光标    r = {Num(pos,7)} L          插值 k = {Num(k,8)}",x+44,t+324,14,TextInk,530);
        }else Txt("距离 r   /   L         按住鼠标左键绘制，向下越过 0 会让力反向。",x+18,t+324,14,Soft,560);
        Hit(r,"drawCurve",slide:f=>DrawSamples(r,f));
        float a2=x+624,col=w-624;
        Row(a2,t+3,col,"距离上限   ·   L",Num(q.CurveDomain,9),"domain",
            ()=>Numeric("最右节点的距离",q.CurveDomain,v=>{StartCurveEdit(false);q.CurveDomain=v;},1e-20,1e25));
        Row(a2,t+46,col,$"节点编号    0 – {last}",_node.ToString(),"nodeIndex",
            ()=>WholeNumber("选择节点编号",_node,0,last,n=>_node=n,"nodeIndex"));
        Row(a2,t+87,col,"节点值 k",Num(SampleK(_node),10),"nodeValue",
            ()=>Numeric($"第 {_node} 号节点的乘子",SampleK(_node),v=>{StartCurveEdit();q.Curve[_node]=v;},-2,2));
        Stroke(a2,t+110,a2+col,t+110,Line);
        var radius=q.CurveDomain*(_node/(double)last);
        Txt($"第 {_node} 号    ·    r = {Num(radius,9)} L",a2,t+133,15,Gold,col);
        double mid=q.CurveDomain*((_node+.5)/last);
        var msg=_node==last?"更远处保持末值 "+Num(SampleK(last),7):$"下一段中点    r = {Num(mid,8)}    k = {Num(q.CurveAt(mid),8)}";
        Txt(msg,a2,t+162,14,Soft,col);
        Button(R(a2,t+190,105,37),"undoCurve","撤销",()=>UndoCurve(false),_undoCurve.Count>0,hint:"撤销笔画或数值编辑   ·   Ctrl+Z");
        Button(R(a2+117,t+190,105,37),"redoCurve","重做",()=>UndoCurve(true),_redoCurve.Count>0,hint:"重做   ·   Ctrl+Y");
        Button(R(a2+234,t+190,col-234,37),"clearCurve","清除曲线",()=>{
            StartCurveEdit(false);q.Curve=[];_node=64;
        });
        Button(R(a2,t+239,158,37),"probeNode","核对节点处的力",()=>{_probeR=radius;_ruleTab=6;},true);
        Button(R(a2+170,t+239,col-170,37),"saveNodes","导出节点表 CSV",SaveSamples,icon:"save",hint:"导出节点、中点与成对力。对象、速率和时刻取自核对页，无法求值时留空。");
        if(_curveFile!="")Button(R(a2,t+291,col,37),"curveFolder","已导出    ·    打开所在文件夹",()=>Reveal(Exports),true);
        else TextBlock(q.Curve.Any(k=>Math.Abs(k)>2)?"旧曲线超出 ±2 的部分按边界显示，保留原数据。":
            q.P==0?"无软化和其他修正时，力直接按 k 变化，单位为 G m₁m₂ / r₀²。上限外保持末值。":"k = 1 保持原力。上限外沿用末值。要直接画力随距离的形状，设 p = 0，关闭其他修正。",a2,t+302,col,14,Dim,21,2);
    }
}
