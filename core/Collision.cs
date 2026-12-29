namespace Aether.Physics;

public sealed partial class World
{
    // A fixed kick-drift-kick step. Inside its linear drift, process the
    // earliest sphere intersection, then search the remaining drift anew.
    // No post-impact force can affect the incoming impulse.
    private static double ImpactFraction(V d,V delta,double radius)
    {
        double r2=radius*radius;
        // At a step boundary, roundoff in the retained tangent can leave
        // a minute negative dot product. Use an angular tolerance only
        // on the contact surface, never an absolute minimum impact speed.
        if(d.L2>=r2*(1-1e-12)){
            var projection=d.Dot(delta);
            if(projection>=0||d.L2<=r2*(1+1e-12)&&projection>=-1e-14*d.Length*delta.Length)
                return double.PositiveInfinity;
        }
        return Entry(d,delta,radius);
    }

    private World PrepareImpact(double dt,double damping)
    {
        try{
            var staged=Copy(false);
            staged.Events=[..Events];
            for(int i=0;i<Bodies.Count;i++)staged.Bodies[i].U=_vel[i];
            staged.DriftWithImpacts(dt);
            staged.Time=Time+dt;staged.Steps++;
            staged.Allocate();
            if(staged.Law.ImplicitSpeed)
                staged.SolveFinalKick(staged._x,staged._v,staged._a,staged.Time,dt*.5);
            for(int i=0;i<staged.Bodies.Count;i++){
                var b=staged.Bodies[i];
                b.U=(b.U+staged._a[i]*(dt*.5))*damping;
            }
            if(staged.ForgetMissingPair())
                staged.Event("观测",-1,-1,"接触后观测对象已移除，恢复默认观测。");
            staged.RestartSegment();
            staged.Validate();
            return staged;
        }catch(Exception ex)when(ex is ArgumentException or ArithmeticException){
            throw new SimulationFault("接触后状态不可用，保留上一步。"+ex.Message);
        }
    }

    private void DriftWithImpacts(double dt)
    {
        double elapsed=0;
        var near=new List<(int I,int J,double At)>();
        // Two smooth spheres cannot meet twice in one straight drift unless
        // another impulse changes at least one of them. Remember both links
        // so an unrelated collision cannot re-enable a resting pair. Indexes
        // are stable for the two rules that leave both participants intact.
        int[]? partner=Contact is Contact.Bounce or Contact.Inelastic?new int[Bodies.Count]:null;
        for(int count=0;elapsed<dt;count++){
            double rest=dt-elapsed;
            int left=-1,right=-1;
            double first=double.PositiveInfinity;
            near.Clear();
            for(int i=0;i<Bodies.Count;i++){
                var a=Bodies[i];if(a.Mode!=Gravity.Mutual)continue;
                for(int j=i+1;j<Bodies.Count;j++){
                    var b=Bodies[j];if(b.Mode!=Gravity.Mutual)continue;
                    if(partner!=null&&partner[i]==j+1&&partner[j]==i+1)continue;
                    var d=b.R-a.R;var delta=(b.U-a.U)*rest;
                    double radii=a.Radius+b.Radius;
                    double at=ImpactFraction(d,delta,radii);
                    if(at<=1&&at<first){first=at;left=i;right=j;}
                    double approach=Entry(d,delta,3*radii);
                    if(approach<=1&&(approach>0||count==0&&Time==Orbit.StartTime&&(Steps==0||d.Dot(delta)<0))&&near.Count<256)
                        near.Add((i,j,approach));
                }
            }
            foreach(var (i,j,at) in near){
                if(at>first)continue;
                var a=Bodies[i];var b=Bodies[j];
                DuringStep("近遇",a.Id,b.Id,$"{a.Name} 与 {b.Name} 相距不超过物理半径和的 3 倍",
                    Time+Math.Min(dt,elapsed+at*rest),dt);
            }
            if(left<0){
                foreach(var b in Bodies)b.R+=b.U*rest;
                return;
            }
            if(Contact==Contact.Stop){
                var a=Bodies[left];var b=Bodies[right];
                throw new SimulationFault($"「{a.Name}」与「{b.Name}」接触，停在接触前。可更改碰撞规则。",
                    kind:"接触暂停",a:a.Id,b:b.Id);
            }
            if(count>=64)throw new SimulationFault("一个步长内连续接触超过 64 次，请减小步长或排除天体重叠。");
            double travel=first*rest;
            if(travel>0)foreach(var b in Bodies)b.R+=b.U*travel;
            elapsed=Math.Min(dt,elapsed+travel);
            ResolvePair(left,right,Time+elapsed,dt);
            if(partner!=null){partner[left]=right+1;partner[right]=left+1;}
        }
    }

    private static double Cubed(double r)=>r*r*r;
    private static V LocalAngular(Body b,V origin,V velocity)=>
        (b.R-origin).Cross(b.U-velocity)*b.Mass+b.SpinMomentum;

    private void ResolvePair(int i,int j,double at,double dt)
    {
        var a=Bodies[i];var b=Bodies[j];
        double mass=a.Mass+b.Mass;
        var center=a.R+(b.R-a.R)*(b.Mass/mass);
        var velocity=a.U+(b.U-a.U)*(b.Mass/mass);
        var momentum=a.U*a.Mass+b.U*b.Mass;
        var angular=LocalAngular(a,center,velocity)+LocalAngular(b,center,velocity);
        double volume=Cubed(a.Radius)+Cubed(b.Radius);
        double kinetic=.5*(a.Mass*(a.U-velocity).L2+b.Mass*(b.U-velocity).L2);
        var relative=b.U-a.U;
        var n=(b.R-a.R).Unit((-relative).Unit(V.I));
        double inward=Math.Max(0,-relative.Dot(n));
        int seed=Seed;
        double restitution=0;
        Body[] products;
        string label,note;
        if(Contact is Contact.Bounce or Contact.Inelastic){
            restitution=Contact==Contact.Bounce?1:Elasticity;
            if(restitution==0&&inward>0){
                // For a head-on stop both bodies must get the same rounded
                // velocity, not a tiny closing speed from two subtractions.
                var tangent=n.Cross(relative.Cross(n));
                if(tangent.L2<=1e-28*relative.L2)tangent=V.Zero;
                a.U=velocity-tangent*(b.Mass/mass);
                b.U=velocity+tangent*(a.Mass/mass);
            }else{
                double impulse=(1+restitution)*inward;
                a.U-=n*(impulse*b.Mass/mass);b.U+=n*(impulse*a.Mass/mass);
            }
            // Only repair actual penetrations. Preserve the pair barycentre.
            if((b.R-a.R).Length<a.Radius+b.Radius){
                double distance=a.Radius+b.Radius;
                a.R=center-n*(distance*b.Mass/mass);b.R=center+n*(distance*a.Mass/mass);
            }
            products=[a,b];
            label="碰撞";note=$"{a.Name} 与 {b.Name}，法向恢复系数 {restitution:G5}";
        }else{
            Bodies.RemoveAt(j);Bodies.RemoveAt(i);
            if(Contact==Contact.Merge){
                var survivor=(a.Mass>=b.Mass?a:b).Copy();
                survivor.Mass=mass;survivor.Radius=Math.Cbrt(volume);
                survivor.R=center;survivor.U=velocity;
                survivor.SetSpin(angular);
                survivor.Name="合并体 "+survivor.Id;
                Bodies.Insert(i,survivor);
                products=[survivor];label="合并";note=$"{a.Name} + {b.Name} → {survivor.Name}";
            }else{
                products=Fragments(a,b,center,velocity,n,volume,mass,angular,inward);
                label="破碎";note=$"{a.Name} 与 {b.Name} → 6 块等质量碎片";
            }
        }
        if(Contact is Contact.Merge or Contact.Fragment){
            // A drive and pair rule follow the surviving ID only. Fragments
            // receive new IDs and no inherited external acceleration.
            if(!products.Any(p=>p.Id==a.Id))Law.Forget(a.Id);
            if(!products.Any(p=>p.Id==b.Id))Law.Forget(b.Id);
        }
        double outMass=0,outVolume=0,outKinetic=0;
        V outMomentum=default,outAngular=default;
        foreach(var p in products){
            p.Validate();
            outMass+=p.Mass;outVolume+=Cubed(p.Radius);
            outKinetic+=.5*p.Mass*(p.U-velocity).L2;
            outMomentum+=p.U*p.Mass;outAngular+=LocalAngular(p,center,velocity);
        }
        var report=new ImpactRecord(Contact,inward,restitution,products.Select(p=>p.Id).ToArray(),mass,
            outMass-mass,(outMomentum-momentum).Length,(outAngular-angular).Length,
            outKinetic-kinetic,(outVolume-volume)*(4*Math.PI/3),seed,center,velocity,n);
        if(!double.IsFinite(report.MassChange+report.VolumeChange+report.MomentumChange+report.AngularChange+report.KineticChange))
            throw new SimulationFault("碰撞守恒量超出数值范围，请缩小单位尺度。");
        DuringStep(label,a.Id,b.Id,note,at,dt,report);
        if(Contact==Contact.Inelastic&&CanObserveBinding){
            // An impulse can bind a previously unbound pair without waiting
            // for a third-body perturbation. Check the two sides at contact.
            double potential=Law.G*mass/(a.Radius+b.Radius);
            if(relative.L2/2>potential*(1+Band)&&(b.U-a.U).L2/2<potential*(1-Band))
                DuringStep("捕获",a.Id,b.Id,$"非弹性碰撞使 {a.Name} 与 {b.Name} 的瞬时二体比能转负",at,dt);
        }
    }

    // Six equal spheres, not a material failure law. Opposite pairs share a
    // seeded orientation. A rigid rotation of the ring carries orbital angular
    // momentum. Assign the balance to intrinsic spin, including off-plane spin.
    private Body[] Fragments(Body a,Body b,V center,V velocity,V n,double volume,double mass,V angular,double inward)
    {
        if(Bodies.Count>99994)throw new SimulationFault("破碎将超过十万颗天体，请更改碰撞规则。");
        V axis=Planar?V.K:n.Cross(b.U-a.U).Unit(n.Cross(Math.Abs(n.Z)<.9?V.K:V.I).Unit(V.K));
        double radius=Math.Cbrt(volume/6),offset=2.25*radius;
        double speed=.7*inward*Math.Sqrt(a.Mass*b.Mass)/mass;
        double omega=angular.Dot(axis)/(mass*(offset*offset+.4*radius*radius));
        Seed=unchecked(Seed*1664525+1013904223);
        double start=(uint)Seed*(Math.Tau/4294967296.0);
        var parts=new Body[6];
        V orbit=default;
        for(int k=0;k<6;k++){
            var direction=n.Rotate(axis,start+Math.Tau*(k%3)/6)*(k<3?1:-1);
            var part=Presets.NewBody(Kind.Asteroid,"碎片 "+NextId);
            part.Size=Math.Max(1,Math.Min(a.Size,b.Size));
            part.Mass=mass/6;part.Radius=radius;part.R=center+direction*offset;
            part.U=velocity+direction*speed+axis.Cross(direction)*(omega*offset);
            part.Color=(k%2==0?a:b).Color;part.Phase=start+k*Math.Tau/6;
            part.Charge=a.Mass>=b.Mass?a.Charge:b.Charge;
            if(Bodies.Any(p=>p.Mode==Gravity.Mutual&&(p.R-part.R).Length<radius+p.Radius))
                throw new SimulationFault("碎片初位与其他实体重叠，请缩小步长、调整布局或改用合并。");
            parts[k]=Add(part);
            orbit+=(part.R-center).Cross(part.U-velocity)*part.Mass;
        }
        foreach(var part in parts)part.SetSpin((angular-orbit)/6);
        return parts;
    }
}
