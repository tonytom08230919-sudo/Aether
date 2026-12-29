namespace Aether.Physics;

public static class Precision
{
    public const double Degrees=180/Math.PI;
    // 100 radial periods, radians. Independent, tightened DOP853 run from bench/reference.py.
    private static readonly Dictionary<double,double> RadialReference=new(){
        [2]=-1.8189894035458565e-12,[2.001]=.3145922484285393,
        [2.01]=3.167376795650398,[2.1]=34.01399596446652
    };
    public static double Threshold=>.01*Math.Abs(RadialReference[2.001]-RadialReference[2])*Degrees;
    public sealed record Row(string Name,double P,double Coarse,double Middle,double Fine,double Error,double Order,double? Reference,bool Pass);
    public sealed record Study(Row[] Rows,bool Standard,double Dt,double Duration);
    public static bool Standard(Experiment e)
    {
        if(!e.Four||e.Now.Frames.Count==0||e.Now.BeforeEdits.Any(x=>x.Time>0)||e.Now.Frames[0].Time!=0)return false;
        int i=0;
        foreach(var g in e.Now.Frames[0].Worlds){
            if(g.OriginIndex!=0||g.TargetIndex!=1||g.Tree||g.Bodies.Count!=2||!g.Law.Standard||g.Law.Soft!=0||g.Law.G!=1||g.Law.R0!=1||g.Law.SignedPairs||
                g.Law.P!=RadialReference.Keys.ElementAt(i++)||g.Contact is not (Contact.Stop or Contact.Ignore))return false;
            var a=g.Bodies[0];var b=g.Bodies[1];
            if(a.Mode!=Gravity.Mutual||b.Mode!=Gravity.Mutual||a.Mass!=.9||b.Mass!=.1||
                (b.R-a.R-V.I).Length>1e-14||(b.U-a.U-V.J*Math.Sqrt(1.05)).Length>1e-14)return false;
        }
        return true;
    }
    public static double? Reference(double power)=>RadialReference.TryGetValue(power,out var angle)?angle*Degrees:null;
    public static Study Refine(World[] initial,bool standard,CancellationToken token=default)
    {
        var rows=new List<Row>();
        double dt=initial[0].Dt;
        long work=initial.Max(g=>(long)g.Bodies.Count*Math.Max(1,g.SourceCount));
        if(work>220000)throw new SimulationFault("请用小规模子系统执行步长复核。");
        if(standard&&(dt<1d/8192||dt>1d/32))
            throw new SimulationFault("百周期复核建议使用 1/32 至 1/8192 的步长。");
        int sample=(int)Math.Clamp(48000/Math.Max(1,work),8,1024);
        foreach(var src in initial){
            if(src.Bodies.Count<2)throw new SimulationFault("至少需要两个天体。");
            var values=new double[3];V[] relative=new V[3];
            for(int j=0;j<3;j++){
                var g=src.Copy(false);g.Dt=standard?dt*(4>>j):dt/(1<<j);
                g.RestartSegment();
                int n=standard?(int)Math.Ceiling(800/g.Dt):sample*(1<<j);
                for(int k=0;k<n;k++){
                    if(k%512==0)token.ThrowIfCancellationRequested();
                    g.Step(false);
                    if(standard&&g.Orbit.Peri.Count>100)break;
                }
                if(g.Bodies.Count<2||g.Bodies.Count!=src.Bodies.Count)
                    throw new SimulationFault("复算区间内天体数量发生变化，请改用无碰撞区间。");
                relative[j]=g.PairTarget!.R-g.PairOrigin!.R;
                values[j]=standard?(g.Orbit.Peri.FirstOrDefault(p=>p.N==100)?.Angle??throw new SimulationFault("未找到第 100 次近心事件。"))*Degrees:relative[j].Length;
            }
            double d1=standard?Math.Abs(values[0]-values[1]):(relative[0]-relative[1]).Length;
            double d2=standard?Math.Abs(values[1]-values[2]):(relative[1]-relative[2]).Length;
            double order=d2>0&&d1>0?Math.Log2(d1/d2):double.NaN;
            double? reference=standard?Reference(src.Law.P):null;
            bool pass=standard&&reference.HasValue&&Math.Abs(values[2]-reference.Value)<Threshold&&d2<Threshold&&
                (src.Law.P!=2||Math.Abs(values[2])<Threshold)&&order>1.7;
            rows.Add(new(src.Name,src.Law.P,values[0],values[1],values[2],d2,order,reference,pass));
        }
        return new Study(rows.ToArray(),standard,dt,standard?0:dt*sample);
    }
}
