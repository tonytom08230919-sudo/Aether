using System.Text.Json;
using System.Text.Json.Serialization;

namespace Aether.Physics;

// Record only the actual intervention. Unchanged bodies remain the result of
// integrating the initial conditions. Neither a label nor a final snapshot can
// substitute for running the dynamics again.
public sealed record Intervention(long Step,double Time,long Serial,string Description,
    V? Velocity=null,double? Power=null,Adjustment? Changes=null)
{
    internal void Apply(World w)
    {
        if(w.Steps!=Step||w.Time!=Time)throw new SimulationFault("干预时刻与复算时钟不一致。");
        if(Velocity is {} v)w.Bodies[1].U=v;
        else if(Power is {} p)w.Law.P=p;
        else if(Changes is {} changes)changes.Apply(w);
        else throw new SimulationFault("干预缺少参数。");
    }
    public string Summary()=>Velocity is {} u?"次星速度   "+u.Format("G6")+" L/T":
        Power is {} p?"p = "+p.ToString("G9"):Description;
}

public sealed record Adjustment(Body[] Changed,int[] Removed,int NextId,Law? Physics,
    Contact Contact,double Elasticity,bool Tree,double Opening,bool Quadrupole,Arrangement? Recipe)
{
    internal void Apply(World w)
    {
        if(Removed.Length!=0){var remove=Removed.ToHashSet();w.Bodies.RemoveAll(b=>remove.Contains(b.Id));}
        var index=w.Bodies.Select((b,i)=>(b.Id,i)).ToDictionary(t=>t.Id,t=>t.i);
        foreach(var b in Changed){
            if(index.TryGetValue(b.Id,out int i))w.Bodies[i]=b.Copy();else w.Bodies.Add(b.Copy());
        }
        if(Physics!=null)w.Law=Physics.Copy();
        w.NextId=NextId;w.Contact=Contact;w.Elasticity=Elasticity;w.Tree=Tree;
        w.Opening=Opening;w.Quadrupole=Quadrupole;w.LatestArrangement=Recipe;
    }
    internal void Validate(World origin)
    {
        if(Changed.Length>100000||Removed.Length>100000||!(Opening is >=.05 and <=1)||!Enum.IsDefined(Contact)||
           !(Elasticity is >=0 and <=1)||NextId<1||Changed.Select(b=>b.Id).Distinct().Count()!=Changed.Length||
           Removed.Distinct().Count()!=Removed.Length||Removed.Any(i=>i<1||i>=NextId)||
           Removed.Contains(origin.Bodies[0].Id)||Removed.Contains(origin.Bodies[1].Id))
            throw new ArgumentException("挑战干预记录无效。");
        Physics?.Validate();Recipe?.Validate();
        foreach(var b in Changed){
            b.Validate();
            if(b.Id<1||b.Id>=NextId||origin.Planar&&(b.R.Z!=0||b.U.Z!=0))throw new ArgumentException("干预天体的编号或维度无效。");
        }
    }
}

public sealed partial class Challenge
{
    // Compare serialized law data only on edits, including per-body fields,
    // pair overrides, sampled curves and velocity-convention flags.
    private static bool EqualLaw(Law a,Law b)=>JsonSerializer.SerializeToUtf8Bytes(a).AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(b));
    private static bool EqualBody(Body a,Body b,bool velocity=true)=>
        a.Id==b.Id&&a.Name==b.Name&&a.Kind==b.Kind&&a.Surface==b.Surface&&a.R==b.R&&(!velocity||a.U==b.U)&&
        a.Mass==b.Mass&&a.Radius==b.Radius&&a.Size==b.Size&&a.Color==b.Color&&a.Tilt==b.Tilt&&a.Spin==b.Spin&&
        a.Phase==b.Phase&&a.AxisAzimuth==b.AxisAzimuth&&a.Rings==b.Rings&&a.Mode==b.Mode&&a.Charge==b.Charge;
    public string? LockReason(World w)
    {
        if(Legacy)return "旧版只保存了成绩。请以当前状态新建挑战，或先退出挑战。";
        if(Closed)return "本次判定已结束。可在挑战面板重试，或结束后自由编辑。";
        if(Limit>0&&Tries>=Limit)return "本次干预次数已用完。可回溯，或在挑战面板重新尝试。";
        if(Allowed==3&&w.Steps!=Origin!.Steps)return "只允许在挑战起点调整初速度。请点「重新尝试」。";
        return null;
    }
    internal Intervention Inspect(World before,World after,string label)
    {
        if(LockReason(before) is {} reason)throw new SimulationFault(reason);
        if(!PairIntact(after)||!PairIntact(before))throw new SimulationFault("请保留挑战所用的前两颗天体。");
        if(before.Dt!=after.Dt||before.Steps!=after.Steps||before.Time!=after.Time||before.Planar!=after.Planar||
           before.Name!=after.Name||before.Seed!=after.Seed||before.SampleEvery!=after.SampleEvery||before.Limit!=after.Limit||
           after.EventNumber!=before.EventNumber+1)
            throw new SimulationFault("挑战中不能改变步长、维度或时钟。");
        if(Moves.Count>=65536)throw new SimulationFault("此方案已达到存档的干预记录上限。请另存并开始新的挑战。");
        bool settings=before.Contact!=after.Contact||before.Elasticity!=after.Elasticity||before.NextId!=after.NextId||
            before.Tree!=after.Tree||before.Opening!=after.Opening||before.Quadrupole!=after.Quadrupole||
            before.LatestArrangement!=after.LatestArrangement;
        if(label.Length>160)label=label[..160];
        var move=new Intervention(after.Steps,after.Time,after.EventNumber,label);
        if(Allowed!=0){
            bool velocity=Allowed is 1 or 3;
            string warning=velocity?"本次挑战只允许修改次星速度。":"本次挑战只允许修改引力指数 p。";
            if(settings||after.Bodies.Count!=before.Bodies.Count)throw new SimulationFault(warning);
            for(int i=0;i<before.Bodies.Count;i++)
                if(!EqualBody(before.Bodies[i],after.Bodies[i],!velocity||i!=1))throw new SimulationFault(warning);
            var law=before.Law.Copy();
            if(!velocity)law.P=after.Law.P;
            if(!EqualLaw(law,after.Law))throw new SimulationFault(warning);
            if(velocity&&after.Bodies[1].U!=before.Bodies[1].U)return move with {Velocity=after.Bodies[1].U};
            if(!velocity&&before.Law.P!=after.Law.P)return move with {Power=after.Law.P};
        }else{
            var old=before.Bodies.ToDictionary(b=>b.Id);
            var changed=new List<Body>();
            foreach(var body in after.Bodies)
                if(!old.Remove(body.Id,out var prev)||!EqualBody(body,prev))changed.Add(body.Copy());
            var law=EqualLaw(before.Law,after.Law)?null:after.Law.Copy();
            if(law!=null||settings||old.Count+changed.Count!=0){
                var patch=new Adjustment(changed.ToArray(),old.Keys.Order().ToArray(),after.NextId,law,after.Contact,after.Elasticity,
                    after.Tree,after.Opening,after.Quadrupole,after.LatestArrangement);
                // The editor can add and remove bodies, but cannot reorder the
                // remaining ids: evaluation and summation both depend on it.
                var control=before.Copy(false);patch.Apply(control);
                if(!control.Bodies.Select(b=>b.Id).SequenceEqual(after.Bodies.Select(b=>b.Id)))
                    throw new SimulationFault("挑战中不能改变天体顺序。");
                return move with {Changes=patch};
            }
        }
        throw new SimulationFault("数值没有改变，未消耗干预次数。");
    }
    internal void Record(Intervention move){Moves.Add(move);Tries=Moves.Count;}
}
