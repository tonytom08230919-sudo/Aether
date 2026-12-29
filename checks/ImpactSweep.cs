using Aether.Physics;
using System.Security.Cryptography;
using System.Text.Json;
using static HistoryChecks;

// Construct the state *at* contact, then drift backwards to a known starting
// point. This oracle does not use the production quadratic root finder or
// copy diagnostic values from the impact record into its expectations.
internal static class ImpactSweep
{
    private const int Seed=30419;
    private const int Repeats=128;
    private const double Limit=2e-11;
    private static V Angular(World w)=>w.Bodies.Aggregate(V.Zero,(sum,b)=>
        sum+b.R.Cross(b.U)*b.Mass+b.Axis*(.4*b.Mass*b.Radius*b.Radius*b.Spin));
    private static double Volume(World w)=>w.Bodies.Sum(b=>4*Math.PI/3*b.Radius*b.Radius*b.Radius);

    public static void Register(Action<string,Action> test)
    {
        test("closed-form contact, endpoint and conserved quantities in 1024 moving two-body frames",Sweep);
        test("an intervening impulse can re-enable the same contact pair during one drift",Recollision);
        test("zero restitution in a moving frame leaves head-on bodies at rest relative to each other",Resting);
        test("four heterogeneous reactions, saved together, rewind and replay without sharing state",Mixed);
    }

    private static void Recollision()
    {
        var w=new World{Dt=.25,Contact=Contact.Bounce};w.Law.G=0;
        foreach(var (x,speed) in new[]{(-.4,2d),(0d,0d),(.4,-1d)})
            w.Add(new Body{Name="质点",R=new V(x,0),U=new V(speed,0),Mass=1,Radius=.125});
        var e=Experiment.Create(w,"连续冲量");e.Advance();
        var impacts=w.Events.Where(p=>p.Impact!=null).ToArray();
        Require(impacts.Select(p=>(p.A,p.B)).SequenceEqual([(1,2),(2,3),(1,2)]));
        Require(impacts.Zip(new[]{.075,.10,.15},(p,t)=>Math.Abs(p.Time-t)<2e-14).All(ok=>ok));
        Require(w.Bodies.Select(b=>b.U.X).SequenceEqual([-1d,0d,2d]));
    }

    private static void Resting()
    {
        foreach(double mass in new[]{.03,.17,1.1,11.73}){
            var w=new World{Dt=.125,Contact=Contact.Inelastic,Elasticity=0};w.Law.G=0;
            w.Add(new Body{Name="甲",R=new V(-.31,1),U=new V(2.73,-.3),Mass=mass,Radius=.1});
            w.Add(new Body{Name="乙",R=new V(.17,1),U=new V(-1.23,-.3),Mass=.23,Radius=.1});
            var e=Experiment.Create(w,"零恢复系数");
            Go(e,64);
            Require(w.Events.Count(p=>p.Impact!=null)==1);
            Require(w.Bodies[0].U==w.Bodies[1].U);
            Require(Math.Abs((w.Bodies[0].R-w.Bodies[1].R).Length-.2)<1e-13);
        }
        // Oblique impact exactly on a step boundary. The next drift starts
        // at contact with purely tangential relative velocity.
        for(int i=0;i<180;i++){
            var w=new World{Dt=.125,Planar=true,Contact=Contact.Inelastic,Elasticity=0};w.Law.G=0;
            double a=i*Math.PI/180;
            var n=new V(Math.Cos(a),Math.Sin(a));
            var relative=-n*2+V.K.Cross(n)*.7;
            w.Add(new Body{Name="甲",Mass=.7,Radius=.125});
            w.Add(new Body{Name="乙",Mass=1.2,Radius=.125,R=n*.25-relative*w.Dt,U=relative});
            var e=Experiment.Create(w,"步端切向滑动");
            Go(e,4);
            var impacts=w.Events.Where(p=>p.Impact!=null).ToList();
            Require(impacts.Count==1,$"angle={i}, extra contacts "+string.Join(",",impacts.Select(p=>$"{p.Time:R}/{p.Impact!.NormalSpeed:R}")));
            Require(Math.Abs(impacts[0].Time-.125)<1e-13);
        }
    }

    private static void Sweep()
    {
        var random=new Random(Seed);
        double Draw(double min,double max)=>min+random.NextDouble()*(max-min);
        var records=new List<object>();
        foreach(bool planar in new[]{true,false})
        foreach(var mode in new[]{Contact.Bounce,Contact.Inelastic,Contact.Merge,Contact.Fragment}){
            var worst=new SortedDictionary<string,double>();
            for(int i=0;i<Repeats;i++){
                void Check(string key,double error,double scale=1){
                    double normalized=Math.Abs(error)/Math.Max(1,scale);
                    Require(normalized<=Limit,$"{mode}, 2D={planar}, case {i}, {key}: {normalized:R}");
                    worst[key]=Math.Max(worst.GetValueOrDefault(key),normalized);
                }
                double restitution=mode==Contact.Bounce?1:i%8==0?0:Draw(.02,.97);
                double h=Draw(.01,.65),time=h*Draw(.01,.99);
                var w=new World{Dt=h,Planar=planar,Contact=mode,Elasticity=restitution,Seed=random.Next()};
                w.Law.G=0;
                double phi=Draw(-Math.PI,Math.PI),tilt=planar?0:Draw(-1.4,1.4);
                var n=V.I.Rotate(V.K,phi).Rotate(V.J,tilt);
                var t=V.J.Rotate(V.K,phi).Rotate(V.J,tilt);
                var center=new V(Draw(-3,3),Draw(-3,3),planar?0:Draw(-3,3));
                var drift=new V(Draw(-4,4),Draw(-4,4),planar?0:Draw(-4,4));
                double normal=Draw(.4,16),tangential=Draw(-8,8);
                var left=new Body{Name="甲",Mass=Draw(.1,5),Radius=Draw(.01,.23),Spin=Draw(-5,5),Tilt=Draw(0,3),AxisAzimuth=phi};
                var right=new Body{Name="乙",Mass=Draw(.1,5),Radius=Draw(.01,.23),Spin=Draw(-5,5),Tilt=Draw(0,3),AxisAzimuth=-phi};
                double mass=left.Mass+right.Mass,f=right.Mass/mass,r=left.Radius+right.Radius;
                var incoming=t*tangential-n*normal;
                left.U=drift-incoming*f;
                right.U=drift+incoming*(1-f);
                left.R=center-n*(r*f)-left.U*time;
                right.R=center+n*(r*(1-f))-right.U*time;
                w.Add(left);w.Add(right);
                var e=Experiment.Create(w,"接触扫查");
                var old=w.Measure();var angular=Angular(w);double volume=Volume(w);
                e.Advance();
                var hits=w.Events.Where(x=>x.Impact!=null).ToList();
                Require(hits.Count==1,$"{mode} planar={planar} case={i} e={restitution:R} h={h:R} expected={time:R} speed={normal:R} tangent={tangential:R} got "+
                    string.Join(", ",hits.Select(x=>$"t={x.Time:R} speed={x.Impact!.NormalSpeed:R}")));
                var entry=hits[0];
                var result=w.Measure();
                Check("time",entry.Time-time);
                Check("normal",(entry.Impact!.Normal-n).Length);
                Check("center",(entry.Impact.Center-center).Length);
                Check("mass",result.Mass-mass,mass);
                Check("volume",Volume(w)-volume,volume);
                Check("momentum",(old.Momentum-result.Momentum).Length,old.Momentum.Length);
                Check("angular",(angular-Angular(w)).Length,angular.Length);
                Check("drift",(result.Center-center-drift*(h-time)).Length);
                if(mode is Contact.Bounce or Contact.Inelastic){
                    var outgoing=t*tangential+n*(normal*restitution);
                    Check("velocity",(w.Bodies[1].U-w.Bodies[0].U-outgoing).Length);
                    Check("position",(w.Bodies[1].R-w.Bodies[0].R-n*r-outgoing*(h-time)).Length);
                    double loss=.5*left.Mass*f*normal*normal*(1-restitution*restitution);
                    Check("energy",result.Kinetic-old.Kinetic+loss,old.Kinetic);
                }else if(mode==Contact.Merge){
                    Require(w.Bodies.Single().Id==(f>.5?right.Id:left.Id));
                    Check("velocity",(w.Bodies.Single().U-drift).Length);
                }else{
                    Require(w.Bodies.Count==6&&w.Bodies.All(b=>b.Id>2)&&!w.Overlap());
                }
                Require(!planar||w.Bodies.All(b=>b.R.Z==0&&b.U.Z==0));
                var restored=e.Now.Visit(0,entry,true)[0];
                restored.Step();Same(w,restored);
                Require(JsonSerializer.Serialize(w.Events)==JsonSerializer.Serialize(restored.Events));
            }
            records.Add(new{planar,mode=mode.ToString(),cases=Repeats,worst});
        }
        using var file=File.OpenRead(typeof(World).Assembly.Location);
        var digest=Convert.ToHexStringLower(SHA256.HashData(file));
        File.WriteAllText("artifacts/evidence/impact-sweep.json",JsonSerializer.Serialize(new{
            passed=true,seed=Seed,digest,count=records.Count*Repeats,tolerance=Limit,records
        },new JsonSerializerOptions{WriteIndented=true}));
    }

    private static void Mixed()
    {
        var e=Presets.Make("impact");e.Compare([2,2,2,2]);
        Contact[] rules=[Contact.Ignore,Contact.Bounce,Contact.Merge,Contact.Fragment];
        for(int k=0;k<rules.Length;k++){
            e.Active=k;e.Edit(w=>w.Contact=rules[k],"碰撞模式");
        }
        Go(e,647);
        Require(e.Worlds.Select(w=>w.Bodies.Count).SequenceEqual([3,3,2,7]));
        Require(e.Worlds.All(w=>w.Steps==647)&&e.Now.BeforeImpacts.Count==1);
        Require(e.Worlds.Skip(1).Select(w=>w.Events.Single(s=>s.Impact!=null).Time).Distinct().Count()==1);
        const string path="artifacts/check-files/mixed.aether";
        ProjectFile.Save(path,e);
        var saved=ProjectFile.Read(path);
        for(int k=1;k<4;k++){
            var item=saved.Worlds[k].Events.Single(s=>s.Impact!=null);
            var group=saved.Now.Visit(k,item,true);
            Require(group.All(w=>w.Bodies.Count==3&&w.Steps==646));
            Timeline.Advance(group);
            for(int j=0;j<4;j++){
                Same(e.Worlds[j],group[j]);
                Require(JsonSerializer.Serialize(e.Worlds[j].Events)==JsonSerializer.Serialize(group[j].Events));
            }
            group[k].Bodies[0].Mass*=4;
            for(int j=0;j<4;j++)Same(e.Worlds[j],saved.Worlds[j]);
        }
    }
}
