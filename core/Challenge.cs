using System.Text.Json.Serialization;
namespace Aether.Physics;

// Save one prefix minimum at retained checkpoints. Recover values between
// those checkpoints during the same fixed steps used to restore a trajectory.
public sealed record TrialMinimum(long Step,double Time,double Error);
public sealed partial class World
{
    // Only the result of a seek carries this hint. Neither world copies nor
    // world serialization include it. The persistent value lives on Checkpoint.
    internal TrialMinimum? RecoveredMinimum;
}

// One trial belongs to exactly one timeline. Its start is independent of
// Frames[0], which may have been replaced by several edits at the same step.
public sealed partial class Challenge
{
    public string Name {get;set;}="目标轨道";
    public int Type {get;set;}
    public double Goal {get;set;}=.25;
    public double Tolerance {get;set;}=.005;
    public double Until {get;set;}=1;
    public double Deadline {get;set;}
    public int Allowed {get;set;}
    public int Tries {get;set;}
    public bool RequireMove {get;set;}
    public bool Won {get;set;}
    public double Best {get;set;}=double.MaxValue;
    public long BestStep {get;set;}=-1;
    public double BestTime {get;set;}
    public int Limit {get;set;}
    public double Started {get;set;}
    public V Center {get;set;}
    public World? Origin {get;set;}
    public string Series {get;set;}="";
    public List<Intervention> Moves {get;set;}=[];
    public bool Legacy {get;set;}
    public long EndStep {get;set;}=-1;
    public double EndTime {get;set;}
    public double? EndValue {get;set;}
    public string Reason {get;set;}="";
    [JsonIgnore] public bool Closed=>Won||EndStep>=0;
    internal TrialMinimum? Minimum=>BestStep>=0?new(BestStep,BestTime,Best):null;
    public Challenge Rules()=>new(){Name=Name,Type=Type,Goal=Type==4?0:Goal,Tolerance=Tolerance,Until=Until,
        Deadline=Deadline,Allowed=Allowed,Limit=Limit,Center=Center,RequireMove=RequireMove};
    internal Challenge AsLegacy()
    {
        var c=Rules();
        c.Legacy=true;c.RequireMove=false;c.Deadline=0;c.Started=Started;c.Tries=Tries;c.Won=Won;c.Best=Best;
        if(string.IsNullOrWhiteSpace(c.Name))c.Name="旧版挑战";
        return c;
    }
    internal void CheckRules()
    {
        if(string.IsNullOrWhiteSpace(Name)||Name.Length>128||Type is <0 or >4||Allowed is <0 or >3||
           !double.IsFinite(Goal+Tolerance+Until+Deadline+Started)||!double.IsFinite(Center.L2)||
           Tolerance<0||Limit<0||Until<0||Deadline<0||Deadline>0&&Deadline<Until||Type==4&&Goal!=0)
            throw new ArgumentException("请检查挑战名称、容差、起止时限与目标。结束时间为 0 表示不限时。");
        if(!Legacy&&(Type is 0 or 2 or 3&&Goal<0||Type==4&&Tolerance<=0))
            throw new ArgumentException("距离、速度和偏心率须非负，目标区域的半径须为正。");
        if(!Legacy&&Type==0&&Allowed==2)throw new ArgumentException("本软件只在牛顿二体近似适用时报告偏心率。只改 p 请试试每圈进动角。");
    }
    internal bool PairIntact(World w)=>w.Bodies.Count>=2&&(Legacy||Origin is {Bodies.Count:>=2} o&&
        o.Bodies[0].Id==w.Bodies[0].Id&&o.Bodies[1].Id==w.Bodies[1].Id);
    internal void CheckOrigin(World w)
    {
        CheckRules();
        if(w.Bodies.Count<2)throw new SimulationFault("请先添加两颗天体。");
        if(Deadline>0&&Deadline<Math.Max(w.Dt,Until))throw new SimulationFault("判定时限短于一个计算步。");
        if(Deadline>0&&Math.Ceiling(Math.BitDecrement(Until/w.Dt))>Math.BitIncrement(Deadline/w.Dt))
            throw new SimulationFault("判定区间内没有完整计算步。请扩大时间范围或先减小步长。");
        if(Type==4&&w.Planar&&Math.Abs(Center.Z)>Tolerance)throw new SimulationFault("目标球与运动平面没有交集。请检查中心 Z 和半径。");
        if(Allowed==2&&w.Tree)throw new SimulationFault("树近似只支持平方反比。请先在 K 面板里选择逐对计算。");
        if(Type==0&&Allowed!=0&&(w.Law.P!=2||w.Law.Soft!=0||!w.Law.Standard||w.Law.G<=0||
            w.Bodies.Take(2).All(b=>b.Mode!=Gravity.Mutual)||w.Bodies.Take(2).Any(b=>b.Mode==Gravity.None)))
            throw new SimulationFault("当前定律无法测量二体偏心率。请改用距离或速度目标。");
    }
    public void Validate(Timeline line)
    {
        CheckRules();
        if(Tries<0||Best<0||!double.IsFinite(Best)||Moves.Count>65536)throw new ArgumentException("挑战计数无效。");
        if(Legacy){
            if(Origin!=null||Moves.Count!=0||Series!=""||EndStep!=-1)throw new ArgumentException("旧版挑战包含无法识别的步骤。");
            return;
        }
        var w=line.Worlds[0];var o=Origin;
        if(o==null||line.Worlds.Length!=1||!Guid.TryParseExact(Series,"N",out _)||Tries!=Moves.Count||Limit>0&&Tries>Limit||
           Started!=o.Time||Started>w.Time||o.Steps>w.Steps||o.Planar!=w.Planar||o.Dt!=w.Dt||o.Name!=w.Name||
           o.Bodies.Count<2||!Closed&&!PairIntact(w)||Reason.Length>128)
            throw new ArgumentException("挑战起点、身份或干预次数和本分支不符。");
        o.Validate();CheckOrigin(o);
        if(BestStep< -1||BestStep<0&&Best!=double.MaxValue||BestStep>=0&&
           (BestStep<=o.Steps||BestStep>w.Steps||BestTime<=Started||BestTime>w.Time||BestTime-Started<Until||
           Deadline>0&&BestTime-Started>Deadline)||EndStep< -1||EndStep>=0&&
           (EndStep<=o.Steps||EndStep>w.Steps||EndTime<=Started||EndTime>w.Time||Reason.Length==0)||
           Won&&(EndStep<0||EndStep!=BestStep||EndTime!=BestTime||!EndValue.HasValue||
           !double.IsFinite(EndValue.Value)||Math.Abs(Goal-EndValue.Value)!=Best||Best>Tolerance||
           RequireMove&&Moves.Count==0)||!Won&&(EndValue.HasValue||Best<=Tolerance&&BestStep>=0))
            throw new ArgumentException("挑战的达标记录和观测范围不一致。");
        long last=o.Steps,serial=0;double clock=Started;
        foreach(var m in Moves){
            if(m.Step<last||m.Step>w.Steps||m.Time<clock||m.Time>w.Time||!double.IsFinite(m.Time)||
               m.Step==last&&m.Time!=clock||m.Step>last&&m.Time<=clock||m.Serial<=serial||m.Serial>w.EventNumber||
               m.Description.Length>160||EndStep>=0&&m.Step>=EndStep||
               Allowed==3&&m.Step!=o.Steps||m.Velocity.HasValue!=(Allowed is 1 or 3)||
               m.Power.HasValue!=(Allowed==2)||(m.Changes!=null)!=(Allowed==0)||
               m.Velocity is {} u&&(!double.IsFinite(u.L2)||w.Planar&&u.Z!=0)||m.Power is {} p&&!double.IsFinite(p))
                throw new ArgumentException("挑战的干预顺序、时间或修改内容无效。");
            m.Changes?.Validate(o);
            last=m.Step;clock=m.Time;serial=m.Serial;
        }
    }
    public double Value(World w)
    {
        if(!PairIntact(w))return double.NaN;
        var a=w.Bodies[0];var b=w.Bodies[1];
        return Type switch{
            1=>w.Orbit.Peri.Count>=2&&w.Orbit.Peri[^1].N>0?w.Orbit.Peri[^1].Angle*180/Math.PI/w.Orbit.Peri[^1].N:double.NaN,
            2=>(b.R-a.R).Length,3=>(b.U-a.U).Length,4=>(b.R-Center).Length,
            _=>Elements.Kepler(a,b,w.Law)?.E??double.NaN};
    }
    internal void Observe(World w)
    {
        if(Closed||Legacy)return;
        void End(string message){
            EndStep=w.Steps;EndTime=w.Time;Reason=message;
            w.Event("挑战",Origin!.Bodies[0].Id,Origin.Bodies[1].Id,Name+" · "+message);
        }
        if(!PairIntact(w)){End("观测对象已改变");return;}
        if(RequireMove&&Allowed==3&&Tries==0){End("起点尚未调整初速度");return;}
        double elapsed=w.Time-Started;
        if(Deadline>0&&elapsed>Deadline){End("超出时限");return;}
        if(elapsed>=Until&&(!RequireMove||Tries>0)){
            double value=Value(w),error=Math.Abs(Goal-value);
            if(double.IsFinite(error)&&error<Best){
                Best=error;BestStep=w.Steps;BestTime=w.Time;
                if(error<=Tolerance){Won=true;EndValue=value;End("已达标");return;}
            }
        }
        if(Deadline>0&&elapsed>=Deadline)End("已到时限");
    }
    public string Status(World w)
    {
        if(Legacy)return "旧版挑战 · "+(Won?"已达标":"仅有旧记录")+" · 无起点与干预明细";
        if(Closed)return Won?$"已达标   {EndValue:G6}   ·   用时 {EndTime-Started:G5} T":Reason+"   ·   可回溯或重试";
        if(!PairIntact(w))return "观测对象已改变";
        if(RequireMove&&Tries==0)return "等待第一次干预";
        double wait=Until-(w.Time-Started),value=Value(w);
        if(wait>0)return $"还有 {wait:G4} T 开始判定";
        if(!double.IsFinite(value))return Type==1?"等待两次近心点记录":"等待可用观测值";
        return Type==4?$"距目标 {value:G5} L   ·   半径 {Tolerance:G4} L":$"当前 {value:G5}   ·   目标 {Goal:G5} ± {Tolerance:G3}";
    }
    internal Challenge Fork(World w)
    {
        if(Legacy)return AsLegacy();
        var c=Rules();c.Origin=Origin;c.Series=Series;c.Started=Started;
        foreach(var m in Moves){
            if(m.Step>w.Steps||m.Step==w.Steps&&m.Serial>w.EventNumber)break;
            c.Record(m);
        }
        // Exclude discarded future scores. A seek also recovers a previous
        // best when the global minimum was strictly after the branch point.
        if(BestStep>=0&&BestStep<=w.Steps){c.Best=Best;c.BestStep=BestStep;c.BestTime=BestTime;}
        else if(w.RecoveredMinimum is {} m&&m.Step<=w.Steps){
            c.Best=m.Error;c.BestStep=m.Step;c.BestTime=m.Time;
        }
        if(Closed&&EndStep<=w.Steps){
            c.Won=Won;c.EndStep=EndStep;c.EndTime=EndTime;c.EndValue=EndValue;c.Reason=Reason;
        }
        return c;
    }
}
