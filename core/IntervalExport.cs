using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Aether.Physics;

public static class IntervalExport
{
    public static void Write(string directory,IntervalStudy study,CancellationToken token=default)
    {
        string path=Path.GetFullPath(directory);
        if(Directory.Exists(path)||File.Exists(path))throw new IOException("同名实验目录已存在。");
        string parent=Path.GetDirectoryName(path)??throw new ArgumentException("请选择实验目录。");
        Directory.CreateDirectory(parent);
        string tmp=Path.Combine(parent,".interval-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        try{
            using(var json=File.Create(Path.Combine(tmp,"replay.json"))){
                JsonSerializer.Serialize(json,study,new JsonSerializerOptions{WriteIndented=true});
            }
            using(var table=new StreamWriter(Path.Combine(tmp,"observations.csv"),false,new UTF8Encoding(true)))
            using(var work=new StreamWriter(Path.Combine(tmp,"work.csv"),false,new UTF8Encoding(true)))
            using(var peri=new StreamWriter(Path.Combine(tmp,"peri.csv"),false,new UTF8Encoding(true))){
                work.WriteLine("segment,group,step,time_T,mechanical,change,dissipated,work,residual,drag_power,drive_power");
                table.WriteLine("segment,group,step,time_T,h_T,source_id,target_id,x_L,y_L,z_L,vx_L_T,vy_L_T,vz_L_T,r_L,v_L_T,radial_L_T,energy_ML2_T2,angular_ML2_T,momentum_ML_T,energy_error,center_x_L,center_y_L,center_z_L,drift_x_L_T,drift_y_L_T,drift_z_L_T,p,G,r0_L,soft_L,metres_per_L,kg_per_M,seconds_per_T");
                peri.WriteLine("segment,group,peri_number,time_T,peri_L,speed_L_T,drift_degrees");
                var units=study.Units;
                foreach(var s in study.Segments){
                    var byName=s.Seed.ToDictionary(w=>w.Name);
                    foreach(var sample in s.Points){
                        token.ThrowIfCancellationRequested();
                        var w=byName[sample.Group];var law=w.Law;
                        var r=sample.R;var u=sample.U;
                        var m=sample.Totals;
                        if(sample.Balance is {} b)
                            work.WriteLine(FormattableString.Invariant($"{s.Index},{w.Name},{sample.Step},{sample.Time:R},{b.Energy:R},{b.Change:R},{b.Dissipated:R},{b.Work:R},{b.Residual:R},{b.DragPower:R},{b.DrivePower:R}"));
                        V? center=m.Mass>0?m.Center:null,drift=m.Mass>0?m.Drift:null;
                        double? radial=r is {L2:>0} a&&u is V v?a.Unit().Dot(v):null;
                        table.Write(FormattableString.Invariant($"{s.Index},{w.Name},{sample.Step},"));
                        double?[] values=[sample.Time,w.Dt,sample.Origin,sample.Target,r?.X,r?.Y,r?.Z,u?.X,u?.Y,u?.Z,
                            r?.Length,u?.Length,radial,m.Energy,m.Angular.Length,m.Momentum.Length,sample.Error,
                            center?.X,center?.Y,center?.Z,drift?.X,drift?.Y,drift?.Z,law.P,law.G,law.R0,law.Soft,
                            units.Meters,units.Kilograms,units.Seconds];
                        table.WriteLine(string.Join(",",values.Select(v=>v.HasValue&&double.IsFinite(v.Value)?
                            v.Value.ToString("R",CultureInfo.InvariantCulture):"")));
                    }
                    for(int i=0;i<s.Events.Length;i++){
                        foreach(var p in s.Events[i])
                            peri.WriteLine(FormattableString.Invariant($"{s.Index},{s.Seed[i].Name},{p.N},{p.Time:R},{p.Distance:R},{p.Speed:R},{p.Angle*Precision.Degrees:R}"));
                    }
                }
            }
            token.ThrowIfCancellationRequested();
            Directory.Move(tmp,path);
        }finally{
            if(Directory.Exists(tmp))Directory.Delete(tmp,true);
        }
    }
}
