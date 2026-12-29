namespace Aether.Physics;

// Coordinates expressed in a moving orthonormal basis. Its derivative is
// essential for velocities: rotating inertial velocities alone is insufficient.
public readonly record struct ReferenceFrame(int Kind,int Index,V Origin,V Drift,V X,V Y,V Z,V DX,V DY,V DZ)
{
    public static ReferenceFrame Translation(int kind,int index,V origin,V drift)=>
        new(kind,index,origin,drift,V.I,V.J,V.K,default,default,default);
    public static ReferenceFrame Inertial=>Translation(5,-1,default,default);
    public V Turn(V direction)=>Kind==3?direction.InBasis(X,Y,Z):direction;
    public V Untwist(V direction)=>Kind==3?X*direction.X+Y*direction.Y+Z*direction.Z:direction;
    public V Point(V r)=>Turn(r-Origin);
    public V ToWorld(V p)=>Origin+Untwist(p);
    public V Velocity(V r,V u)=>RelativeVelocity(r-Origin,u-Drift);
    // Subtract the pair before applying the rotation. A remote reference
    // origin or its drift must not erase the difference between nearby bodies.
    public V RelativeVelocity(V gap,V relative)=>Kind==3?Turn(relative)+gap.InBasis(DX,DY,DZ):relative;
    public static ReferenceFrame Resolve(World w,ViewSettings view)
    {
        int kind=view.Frame;
        if(kind==5||w.Bodies.Count==0)return Inertial;
        if(kind==0){
            var m=w.Measure(false);
            return m.Mass>0?Translation(0,-1,m.Center,m.Drift):Inertial;
        }
        int index=kind switch{4=>w.Bodies.FindIndex(b=>b.Id==view.ReferenceId),2=>1,3=>w.OriginIndex,_=>0};
        if(index<0||index>=w.Bodies.Count)return Inertial;
        var a=w.Bodies[index];
        if(kind!=3)return Translation(kind,index,a.R,a.U);
        if(w.Bodies.Count<2)return Inertial;
        var b=w.PairTarget!;
        var frame=CoRotating(a.R,a.U,b.R,b.U,w.Orbit.Normal);
        return frame.Kind==3?frame with {Index=index}:frame;
    }
    // X follows the instantaneous line of centres. The fixed initial orbital
    // normal determines roll, also for trajectories tilted out of the XY plane.
    public static ReferenceFrame CoRotating(V origin,V drift,V target,V speed,V pole)
    {
        var r=target-origin;var u=speed-drift;
        if(r.L2<=1e-60)return Inertial;
        var x=r.Unit();var n=pole.Unit(V.K);
        var side=n.Cross(x);
        if(side.L2<1e-20)return Inertial;
        var y=side.Unit();var z=x.Cross(y);
        var dx=(u-x*x.Dot(u))/r.Length;
        var dv=n.Cross(dx);
        var dy=(dv-y*y.Dot(dv))/side.Length;
        var dz=dx.Cross(y)+x.Cross(dy);
        return new(3,0,origin,drift,x,y,z,dx,dy,dz);
    }
}
