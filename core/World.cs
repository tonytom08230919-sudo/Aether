using System.Text.Json.Serialization;

namespace Aether.Physics;

public sealed partial class World
{
    public string Name {get;set;}="A";
    public double Time {get;set;}
    public long Steps {get;set;}
    public double Dt {get;set;}=1.0/512;
    public bool Planar {get;set;}
    public Contact Contact {get;set;}=Contact.Stop;
    public double Elasticity {get;set;}=0.5;
    public Law Law {get;set;}=new();
    public List<Body> Bodies {get;set;}=[];
    public OrbitLog Orbit {get;set;}=new();
    public List<Track> Tracks {get;set;}=[];
    public List<SimEvent> Events {get;set;}=[];
    public long EventNumber {get;set;}
    public long Samples {get;set;}
    public int NextId {get;set;}=1;
    public int SampleEvery {get;set;}=12;
    public int Limit {get;set;}=32768;
    public int Seed {get;set;}=42;
    private V[] _x=[],_v=[],_a=[],_next=[],_pos=[],_vel=[];
    private int[] _sources=[];
    private bool _ready;
    private int _sourceCount;
    private World? _impactResult;
    private bool _intercept;
    [JsonIgnore] internal bool PreparedImpact=>_impactResult!=null;
    [JsonIgnore] internal IEnumerable<SimEvent> PreparedImpacts=>
        _impactResult?.Events.Where(e=>e.Impact!=null&&e.Step==Steps+1)??Enumerable.Empty<SimEvent>();
    private double _dt;
    private Measures? _totals,_preparedTotals;
    [JsonIgnore] public int SourceCount=>Bodies.Count(x=>x.Mode==Gravity.Mutual);
    [JsonIgnore] public Body? First=>Bodies.FirstOrDefault();
    public World Copy(bool history=true)
    {
        var w=new World{Name=Name,Watch=Watch,Time=Time,Steps=Steps,Dt=Dt,Planar=Planar,Contact=Contact,Elasticity=Elasticity,Tree=Tree,Opening=Opening,Quadrupole=Quadrupole,
            Law=Law.Copy(),Bodies=Bodies.Select(x=>x.Copy()).ToList(),NextId=NextId,Seed=Seed,SampleEvery=SampleEvery,Limit=Limit,
            Samples=history?Samples:0,Orbit=Orbit.Copy(history),EventNumber=EventNumber};
        w.Bindings=Bindings.Select(b=>b.Copy()).ToList();w.LatestArrangement=LatestArrangement;
        if(history){w.Events=[..Events];w.Tracks=Tracks.Select(t=>t.Copy()).ToList();}
        return w;
    }
    public Body Add(Body b)
    {
        if(Bodies.Count>=100000)throw new ArgumentException("已到达单组天体数量上限。");
        if(b.Id==0)b.Id=NextId++;
        NextId=Math.Max(NextId,b.Id+1);
        if(Planar){b.R=b.R.Flat();b.U=b.U.Flat();}
        b.Validate();
        Bodies.Add(b);Invalidate();return b;
    }
    public void Event(string kind,int a,int b,string message,double? time=null,double? before=null,double? after=null,
        ImpactRecord? impact=null)
    {
        if(Events.Count>=4096){
            // Preserve the latest irreversible outcomes even amid dense orbital events.
            int contacts=Events.Count(e=>e.ContactEvent);
            int removed=0;
            Events.RemoveAll(e=>{
                if(removed>=512||e.ContactEvent&&contacts--<=256)return false;
                removed++;return true;
            });
        }
        if(time==null){before??=Time;after??=Time;}
        Events.Add(new(time??Time,kind,a,b,message,Steps+(after>Time?1:0),before,after,++EventNumber,impact));
    }
    internal void DuringStep(string kind,int a,int b,string message,double time,double dt,ImpactRecord? impact=null)
        =>Event(kind,a,b,message,time,Time,Time+dt,impact);
    public void Validate()
    {
        if(LatestArrangement!=null){
            try{LatestArrangement.Validate();}
            catch(SimulationFault ex){throw new ArgumentException("存档中的组合参数无效。",ex);}
        }
        if(Tree&&!CanTree||!(Opening is >=.05 and <=1))throw new ArgumentException("树近似的物理模型或开角无效。请先使用直接计算。");
        if(!double.IsFinite(Time)||!(Dt is >0 and <=1e10)||Steps<0||Samples<0||!Enum.IsDefined(Contact)||
           Limit is <16 or >200000||SampleEvery<1||Bodies.Count>100000||Tracks.Count>2048||
           Events.Count>4096||Orbit.Peri.Count>4096||Orbit.Series.Count>8192||Orbit.SeriesStride<1||
           !(Elasticity is >=0 and <=1)||Name.Length!=1||Name[0] is <'A' or >'D')throw new ArgumentException("模拟状态超出有效范围。");
        if(NextId<=0||NextId>=int.MaxValue-100000)throw new ArgumentException("天体编号超出有效范围。");
        long last=0;
        foreach(var e in Events){
            if(e.Serial>0&&(e.Serial<=last||e.Step<0||e.Before==null||e.After==null))
                throw new ArgumentException("事件记录缺少时间边界或顺序不一致。");
            last=e.Serial;
        }
        if(EventNumber<0||Events.Any(e=>!double.IsFinite(e.Time)||e.Time>Time||e.Step>Steps||e.Serial<0||e.Serial>EventNumber||
           e.Before>e.Time||e.After<e.Time||e.After>Time||e.Kind.Length>32||e.Note.Length>1024||
           e.Impact is {} p&&!ValidImpact(e,p)))
            throw new ArgumentException("事件时间、序号或碰撞记录无效。");
        if(Orbit.Peri.Any(e=>e.N<0||e.Time>Time||e.Distance<0)||
           Orbit.Series.Any(s=>s.Time>Time||s.Step<0||!double.IsFinite(s.R.L2+s.U.L2)))throw new ArgumentException("观测记录无效。");
        if(Bindings.Count>129||Bindings.Any(s=>s.State is <-1 or >1||s.Consecutive is <0 or >2||s.Distance<=0))
            throw new ArgumentException("相对束缚状态无效。");
        var ids=new HashSet<int>();
        foreach(var b in Bodies){
            b.Validate();
            if(!ids.Add(b.Id)||b.Id>=NextId||b.Id<=0||Planar&&(b.R.Z!=0||b.U.Z!=0))throw new ArgumentException("快照中的天体编号或物理维度不一致。");
        }
        if(Watch is {} pair&&(!HasPair(pair.Origin,pair.Target)||
           (Orbit.Source!=0||Orbit.Target!=0)&&(Orbit.Source!=pair.Origin||Orbit.Target!=pair.Target)))
            throw new ArgumentException("观测对象与轨道记录不一致。");
        if(Tracks.Any(t=>t.Stride<1||t.Points.Count>200000)||Tracks.Sum(t=>(long)t.Points.Count)>2000000)
            throw new ArgumentException("轨迹缓存异常。");
        Law.Validate();
        Law.CheckTargets(ids,Planar);
        Orbit.Work?.Validate(this);
    }
    private static bool ValidImpact(SimEvent e,ImpactRecord p)
    {
        int count=p.Rule switch{
            Contact.Merge when e.Kind=="合并"=>1,
            Contact.Fragment when e.Kind=="破碎"=>6,
            Contact.Bounce or Contact.Inelastic when e.Kind=="碰撞"=>2,
            _=>0
        };
        return e.Before<e.After&&e.A>0&&e.B>0&&e.A!=e.B&&count>0&&p.Products.Length==count&&
            p.Products.All(id=>id>0)&&p.Products.Distinct().Count()==count&&p.Mass>0&&p.NormalSpeed>=0&&
            p.MomentumChange>=0&&p.AngularChange>=0&&p.Restitution is >=0 and <=1&&p.Center.Finite&&
            p.Velocity.Finite&&Math.Abs(p.Normal.L2-1)<1e-8;
    }
    public void RestartSegment(bool clearTracks=true)
    {
        if(Planar)foreach(var b in Bodies){b.R=b.R.Flat();b.U=b.U.Flat();}
        Law.Validate();Invalidate();
        if(clearTracks){Tracks.Clear();Samples=0;}
        Orbit=new();
        StartBindings();
        bool singular=Law.Soft==0&&Bodies.Count>1&&Bodies.Where(b=>b.Mode==Gravity.Mutual).GroupBy(b=>b.R).Any(s=>s.Skip(1).Any());
        if(!singular){
            Orbit.Begin(this);
            if(!Tree&&Law.Driven&&Law.StaticPower&&SourceCount>0)
                Orbit.Work=WorkLog.Start(this);
        }
        if(clearTracks){
            foreach(var b in TracedBodies())Tracks.Add(new(){BodyId=b.Id});
            Sample();
        }
    }
    public void ShiftToCenter()
    {
        var m=Measure(false);
        foreach(var b in Bodies){b.R-=m.Center;b.U-=m.Drift;}
        Invalidate();
    }
    public Measures Measure(bool potential=true)
    {
        var m=_totals;
        if(m!=null)return !potential&&HasEnergy?m.Value with { Potential=0 }:m.Value;
        return MeasureAt(null,null,potential);
    }
    private Measures MeasureAt(V[]? positions,V[]? velocities,bool potential,double? prepared=null)
    {
        double mass=0,energy=0,pot=0;int sources=0;
        V center=default,mom=default,ang=default;
        for(int i=0;i<Bodies.Count;i++){
            var b=Bodies[i];
            if(b.Mode!=Gravity.Mutual)continue;
            var x=positions==null?b.R:positions[i];var u=velocities==null?b.U:velocities[i];
            sources++;mass+=b.Mass;center+=x*b.Mass;mom+=u*b.Mass;
            ang+=x.Cross(u)*b.Mass; energy+=b.Mass*u.L2*0.5;
        }
        if(!HasEnergy)pot=double.NaN;
        else if(potential&&prepared is double cached)pot=cached;
        else if(potential&&sources==Bodies.Count&&UseRowPotential&&SumPotential(positions) is double rows)pot=rows;
        else if(potential){
            for(int i=0;i<Bodies.Count;i++){
                var a=Bodies[i];if(a.Mode!=Gravity.Mutual)continue;
                for(int j=i+1;j<Bodies.Count;j++){
                    var b=Bodies[j];if(b.Mode!=Gravity.Mutual)continue;
                    var d=positions==null?a.R-b.R:positions[i]-positions[j];
                    int sign=Law.Sign(a,b);
                    if(sign!=0)pot+=a.Mass*b.Mass*Law.Potential(d.Length)*sign;
                }
            }
        }
        return new(mass>0?center/mass:default,mass>0?mom/mass:default,mom,ang,energy,pot,mass);
    }
    public V PairAcceleration(int target,int source)
    {
        Body a=Bodies[target], b=Bodies[source];
        if(a.Mode==Gravity.None||b.Mode!=Gravity.Mutual||target==source)return default;
        var d=b.R-a.R;
        return d*(b.Mass*Law.Coefficient(d.L2,a,b,(b.U-a.U).Length,Time,Law.Constant(Time)));
    }
    public V Acceleration(int index)
    {
        V result=Law.Field+Law.Extra(Bodies[index].Id)-Law.Drag*Bodies[index].U;
        for(int i=0;i<Bodies.Count;i++)result+=PairAcceleration(index,i);
        return Planar?result.Flat():result;
    }
    public void Sample()
    {
        if(Tracks.Count>0){
            int cap=Math.Max(384,Math.Min(Limit,100000/Tracks.Count));
            var first=PairOrigin;
            for(int i=0;i<Tracks.Count&&first!=null;i++){
                var track=Tracks[i];
                int index=i<Bodies.Count&&Bodies[i].Id==track.BodyId?i:Bodies.FindIndex(z=>z.Id==track.BodyId);
                if(index<0)continue;
                var b=Bodies[index];var d=(b.R-first.R).Length;
                var accel=_ready&&index<_a.Length?(_a[index]-Law.Drag*b.U).Length:0;
                double spec=(b.U-first.U).L2*0.5;
                if(b!=first&&d>0&&Law.HasPotential&&b.Mode!=Gravity.None&&first.Mode==Gravity.Mutual)
                    spec+=(first.Mass+(b.Mode==Gravity.Mutual?b.Mass:0))*Law.Potential(d)*Law.Sign(first,b);
                track.Add(new(Time,b.R,b.U.Length,accel,double.IsFinite(spec)?spec:0,d),Samples,cap);
            }
        }
        Orbit.Capture(this,Samples++);
    }
    private void Allocate()
    {
        int n=Bodies.Count;
        if(_x.Length<n){
            int c=Math.Max(8,n*2);
            _x=new V[c];_v=new V[c];_a=new V[c];_next=new V[c];_pos=new V[c];_vel=new V[c];_sources=new int[c];
        }
        _sourceCount=0;
        for(int i=0;i<n;i++){
            var b=Bodies[i]; _x[i]=b.R;_v[i]=b.U;
            if(b.Mode==Gravity.Mutual)_sources[_sourceCount++]=i;
        }
        Forces(_x,_v,_a,Time,false);
        _ready=true;
    }
    private void Forces(V[] x,V[] v,V[] output,double time,bool contact)
    {
        V field=Planar?Law.Field.Flat():Law.Field;
        if(Tree){TreeForces(x,output);return;}
        Array.Fill(output,field,0,Bodies.Count);
        if(Bodies.Count>=64&&_sourceCount==Bodies.Count&&CanTree){
            if(UseVectorNewton){
                if(TryVectorNewton(x,output,contact))return;
                Array.Fill(output,field,0,Bodies.Count);
            }
            DirectNewton(x,output,contact);return;
        }
        if(Law.Extras.Length!=0)
            for(int i=0;i<Bodies.Count;i++){
                var extra=Law.Extra(Bodies[i].Id);
                output[i]+=Planar?extra.Flat():extra;
            }
        double g=Law.Constant(time);
        for(int s=0;s<_sourceCount;s++){
            int i=_sources[s];var a=Bodies[i];
            for(int j=0;j<Bodies.Count;j++){
                if(i==j)continue;
                var b=Bodies[j];
                if(b.Mode==Gravity.None||b.Mode==Gravity.Mutual&&j<i)continue;
                V d=x[j]-x[i];double d2=d.L2;
                if(contact&&b.Mode==Gravity.Mutual){
                    double radii=a.Radius+b.Radius;
                    V old=_x[j]-_x[i],segment=d-old;
                    double near=Entry(old,segment,3*radii);
                    if(near<=1&&(near>0||Time==Orbit.StartTime&&(Steps==0||old.Dot(segment)<0))&&_approaches.Count<256)
                        _approaches.Add((i,j,near));
                    if(Contact!=Contact.Ignore&&ImpactFraction(old,segment,radii)<=1){
                        // An impact invalidates all provisional end-of-step forces.
                        // Recompute them on the resolved state in a private candidate.
                        _intercept=true;return;
                    }
                }
                double f=Law.Coefficient(d2,a,b,Law.Formula.Length==0?0:(v[j]-v[i]).Length,time,g);
                if(b.Mode==Gravity.Mutual)output[i]+=d*(b.Mass*f);
                output[j]-=d*(a.Mass*f);
            }
        }
    }
    // Preserve the same i,j order and equal/opposite pair kicks. Only the
    // encounter root test can be pruned: an entire drift outside a slab of
    // half-width 3R cannot enter the 3R sphere. No force cutoff is applied.
    private void DirectNewton(V[] x,V[] acc,bool contact)
    {
        double eps2=Law.Soft*Law.Soft,g=Law.G;
        for(int i=0;i<Bodies.Count;i++){
            var a=Bodies[i];var xi=x[i];var ai=acc[i];
            for(int j=i+1;j<Bodies.Count;j++){
                var b=Bodies[j];
                var d=x[j]-xi;
                if(contact&&_approaches.Count<256)CheckApproach(i,j,d);
                if(g==0)continue;
                double r2=d.L2+eps2;
                double f=g/(r2*Math.Sqrt(r2));
                if(!double.IsFinite(f)||!double.IsFinite(r2))f=Law.Coefficient(d.L2,a,b,0,Time,g);
                ai+=d*(b.Mass*f);
                acc[j]-=d*(a.Mass*f);
            }
            acc[i]=ai;
        }
    }
    // Phase one computes a complete candidate without mutating the public state.
    // A group of worlds is committed only when every candidate succeeded.
    public void Prepare(double dt)
    {
        _dt=dt;_stagedPotential=null;
        if(!_ready)Allocate();
        _impactResult=null;_intercept=false;_approaches.Clear();
        double damping=Law.Drag==0?1:Math.Exp(-Law.Drag*dt*0.5);
        if(!double.IsFinite(Time+dt)||Time+dt<=Time)throw new SimulationFault("时间步长无法再推进当前时刻。");
        double h=dt*0.5;
        var initial=_a;
        if(Law.ImplicitSpeed&&damping!=1){
            // Strang splitting. The first kick sees the damped velocity.
            for(int i=0;i<Bodies.Count;i++)_vel[i]=_v[i]*damping;
            Forces(_x,_vel,_next,Time,false);
            initial=_next;
        }
        for(int i=0;i<Bodies.Count;i++){
            _vel[i]=_v[i]*damping+initial[i]*h;
            _pos[i]=_x[i]+_vel[i]*dt;
        }
        Forces(_pos,_vel,_next,Time+dt,true);
        if(_intercept){
            _impactResult=PrepareImpact(dt,damping);
            return;
        }
        if(Law.ImplicitSpeed)SolveFinalKick(_pos,_vel,_next,Time+dt,h);
        _workDelta=default;
        for(int i=0;i<Bodies.Count;i++){
            var end=_vel[i]+_next[i]*h;
            if(Orbit.Work!=null&&Bodies[i].Mode==Gravity.Mutual)
                _workDelta.Accumulate(this,Bodies[i],_pos[i]-_x[i],_v[i],end,damping);
            _vel[i]=end*damping;
            if(!double.IsFinite(_pos[i].L2+_vel[i].L2+_next[i].L2))
                throw new SimulationFault("检测到数值发散，请减小步长或检查定律。");
        }
        if(Law.UsesSpeed){
            Forces(_pos,_vel,_next,Time+dt,false);
            for(int i=0;i<Bodies.Count;i++)if(!double.IsFinite(_next[i].L2))
                throw new SimulationFault("速度公式使步末加速度发散，已保留上一步。");
        }
        Orbit.Work?.CheckDelta(_workDelta);
        _preparedTotals=Bodies.Count>80?MeasureAt(_pos,_vel,true,_stagedPotential):null;
    }
    public void Commit(bool sample=true)
    {
        if(_impactResult is {} result){
            Bodies=result.Bodies;Time=result.Time;Steps=result.Steps;NextId=result.NextId;Seed=result.Seed;
            Law=result.Law;Watch=result.Watch;
            Orbit=result.Orbit;Bindings=result.Bindings;Tracks=result.Tracks;Events=result.Events;
            EventNumber=result.EventNumber;Samples=result.Samples;
            _impactResult=null;Invalidate();
            return;
        }
        RecordApproaches();
        Orbit.Work?.Add(_workDelta);
        ObserveBindings();
        if(Bodies.Count>=2&&Orbit.Available){
            int a=OriginIndex,b=TargetIndex;
            Orbit.Observe(this,_x[b]-_x[a],_v[b]-_v[a],_pos[b]-_pos[a],_vel[b]-_vel[a],_dt);
        }
        for(int i=0;i<Bodies.Count;i++){Bodies[i].R=_pos[i]; Bodies[i].U=_vel[i];}
        (_x,_pos)=(_pos,_x);(_a,_next)=(_next,_a);(_v,_vel)=(_vel,_v);
        Time+=_dt;Steps++;
        _totals=_preparedTotals;
        if(sample&&Steps%SampleEvery==0)Sample();
    }
    public void Step(bool sample=true){Prepare(Dt);Commit(sample);}
    public void Invalidate(){_ready=false;_totals=null;}
    public bool Overlap()
    {
        if(Bodies.Count>256){
            var ordered=Bodies.OrderBy(b=>b.R.X-b.Radius).ToArray();
            for(int i=0;i<ordered.Length;i++){
                var b=ordered[i];var end=b.R.X+b.Radius;
                for(int j=i+1;j<ordered.Length;j++){
                    var a=ordered[j];
                    if(a.R.X-a.Radius>end)break;
                    if((b.R-a.R).Length<=b.Radius+a.Radius)return true;
                }
            }
            return false;
        }
        for(int i=0;i<Bodies.Count;i++)for(int j=i+1;j<Bodies.Count;j++)
            if((Bodies[i].R-Bodies[j].R).Length<=Bodies[i].Radius+Bodies[j].Radius)return true;
        return false;
    }
}
