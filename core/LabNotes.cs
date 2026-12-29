using System.Globalization;
using System.Text;
namespace Aether.Physics;

public static partial class Laboratory
{
    // Use the recorded samples, including hand-drawn variants, for the
    // interpretation. Extrema are sampled values, not interpolated events.
    public static string Interpret(LabSession session)
    {
        var pts=session.Samples;
        LabPoint initial=pts[0],end=pts[^1];
        static string N(double v)=>v.ToString("G5",CultureInfo.InvariantCulture);
        var max=pts.Max(p=>p.A);var min=pts.Min(p=>p.A);
        var spread=pts.Max(p=>p.C)-pts.Min(p=>p.C);
        return session.Id switch{
            "ellipse"=>$"间距从 {N(min)} 增至 {N(max)} L。最近和最远采样点的相对速率分别为 {N(pts.MinBy(p=>p.A).B)} 和 {N(pts.MaxBy(p=>p.A).B)} L/T。面积速度极差为 {N(spread)} L²/T。",
            "launch"=>$"初始比能为 {N(initial.A)} L²/T²，偏心率为 {N(initial.B)}。"+(initial.B<1e-8?"这是圆轨道，距离基本不变。":initial.A<0?"这是束缚椭圆，远离一段时间后还会返回。":"比能为正，双曲轨道上的两体能够分离。"),
            "binary"=>$"末次读数中，两星离质心 {N(end.A)} 和 {N(end.B)} L。两侧质量与距离的乘积之差，最大为 {N(pts.Max(p=>p.C))} M L。",
            "eight"=>$"第一颗星离起点最远 {N(max)} L，周期末相距 {N(end.A)} L。三对天体的最小采样间距为 {N(pts.Min(p=>p.B))} L。",
            "triangle"=>$"三条边中最长与最短的差从 {N(initial.A)} 变为 {N(end.A)} L。"+(session.Value==0?"对称初态的偏离接近舍入误差。":"对比零偏移的曲线，观察三角形何时开始变形。"),
            "lagrange"=>$"在共转系中，L1 和 L4 测试体末次分别偏离 {N(end.A)} 和 {N(end.B)} L。"+(session.Value==0?"零偏移也会留下数值误差。":"L1 对这次扰动更敏感。"),
            "slingshot"=>$"探测器相对主星的速率从 {N(initial.A)} 变为 {N(end.A)} L/T。相对主星的比能"+(end.C>0?"增加":"减少")+$"了 {N(Math.Abs(end.C))} L²/T²。比较另一侧掠过的结果。",
            "resonance"=>$"共振角在 {N(min)}° 到 {N(max)}° 之间。"+(max-min>360?"角度跨过一整圈。接近整数的瞬时周期比仍可能伴随绕转。":"观察角度多次折返的时刻，再换到 2.10 比较。"),
            "precession"=>$"第 {N(end.B)} 次近心时，B 减 A 的累计进动差为 {N(end.A)}°。"+(session.Value==2?"两组定律相同，应始终重合。":"比较相同序号，避免混入周期差带来的相位变化。"),
            "solar"=>$"本轮地球已转过 {N(end.C)}°。末次估算公转周期为 {N(end.A)} 天，木星为 {N(end.B)} 天。只改变地球的起始距离和配套圆速度。",
            "chaos"=>initial.A>0?$"B 与 A 的相对位置差从 {N(initial.A)} 变为 {N(end.A)} L，约是起初的 {N(end.A/initial.A)} 倍。还要与半步长误差比较。":"微扰为零，四组初态相同。B 与 A 的最大相对位置差为 "+N(max)+" L。",
            "formula"=>$"A 与 B 的相对位置差最大为 {N(max)} L，速度差最大为 {N(pts.Max(p=>p.B))} L/T。这里的差异反映同一算法中两种写法的舍入影响。",
            "brush"=>$"初始力为牛顿组的 {N(initial.A*100)}%。运行中乘子在 {N(min)} 到 {N(max)} 之间，末次两组相对位置相差 {N(end.B)} L。",
            "damping"=>$"机械能变化 ΔE = {N(end.A)}，耗散 D = {N(end.B)}。相加得到 {N(end.C)} ML²/T²。残差不等于实际耗散量。",
            _=>session.Card.Watch
        };
    }

    public static void ExportReadings(string path,LabSession current,bool planar,LabSession? previous=null)
    {
        if(!current.Ready||previous!=null&&(!previous.Ready||previous.Id!=current.Id))
            throw new ArgumentException("请选择已开始的同一实验。");
        var card=current.Card;
        // Only fixed catalog labels are used as CSV field names.
        using var file=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None),new UTF8Encoding(true));
        file.Write("实验,维度,记录,参数,参数值,时间_T");
        for(int i=0;i<3;i++)file.Write($",{card.Quantities[i]}_{card.Units[i]}");
        file.WriteLine();
        void Write(LabSession lab,string kind){
            foreach(var p in lab.Samples){
                file.WriteLine(FormattableString.Invariant($"{card.Title},{(planar?"2D":"3D")},{kind},{card.Parameter},{lab.Value:R},{p.Time:R},{p.A:R},{p.B:R},{p.C:R}"));
            }
        }
        Write(current,"本次");
        if(previous!=null)Write(previous,"上次");
    }
}
