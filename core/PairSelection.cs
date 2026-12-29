using System.Text.Json.Serialization;

namespace Aether.Physics;

// The solver's order is part of the numerical experiment. The observer follows
// two stable IDs instead of moving the objects to positions 0 and 1.
public sealed record OrbitPair(int Origin,int Target);

public sealed partial class World
{
    [JsonInclude,JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public OrbitPair? Watch {get;internal set;}
    private int _originIndex=-1,_targetIndex=-1;
    private int ResolveIndex(ref int index,int id)
    {
        if((uint)index<(uint)Bodies.Count&&Bodies[index].Id==id)return index;
        return index=Bodies.FindIndex(body=>body.Id==id);
    }
    [JsonIgnore] public int OriginIndex=>Watch==null?Bodies.Count==0?-1:0:ResolveIndex(ref _originIndex,Watch.Origin);
    [JsonIgnore] public int TargetIndex=>Watch==null?Bodies.Count<2?-1:1:ResolveIndex(ref _targetIndex,Watch.Target);
    [JsonIgnore] public Body? PairOrigin=>Bodies.ElementAtOrDefault(OriginIndex);
    [JsonIgnore] public Body? PairTarget=>Bodies.ElementAtOrDefault(TargetIndex);
    public bool SamePair(World other)=>PairOrigin is {} a&&PairTarget is {} b&&a.Id==other.PairOrigin?.Id&&b.Id==other.PairTarget?.Id;
    public bool HasPair(int origin,int target)=>origin!=target&&Bodies.Exists(b=>b.Id==origin)&&Bodies.Exists(b=>b.Id==target);

    internal IEnumerable<Body> TracedBodies()
    {
        for(int i=0;i<Math.Min(Bodies.Count,128);i++)yield return Bodies[i];
        if(Watch==null)yield break;
        if(OriginIndex>=128)yield return Bodies[OriginIndex];
        if(TargetIndex>=128)yield return Bodies[TargetIndex];
    }
    internal bool ForgetMissingPair()
    {
        if(Watch==null||OriginIndex>=0&&TargetIndex>=0)return false;
        Watch=null;return true;
    }
}

public sealed partial class Experiment
{
    public void TrackPair(int origin,int target,bool all=false)
    {
        if(Challenge!=null)throw new SimulationFault("挑战使用题目指定的两颗天体。请先结束挑战。");
        if(Lab!=null)throw new SimulationFault("课堂正在记录指定对象。请先结束课堂或创建自由探索分支。");
        if(origin==target)throw new SimulationFault("参照和目标须为不同天体。");
        foreach(var w in Worlds){
            if((all||w==Main)&&!w.HasPair(origin,target))
                throw new SimulationFault($"{w.Name} 组缺少编号 #{origin} 或 #{target}，请选择共同存在的天体。");
        }
        // A synchronized choice starts a fresh common sampling interval even
        // if some of the other groups were already observing the requested pair.
        Edit(w=>w.Watch=new(origin,target),$"观测 · #{target} 相对 #{origin}",all);
    }
    public void DefaultPair(bool all=false)
    {
        if(Challenge!=null||Lab!=null)throw new SimulationFault("当前任务已指定观测对象。");
        Edit(w=>w.Watch=null,"恢复默认观测对象",all);
    }
}
