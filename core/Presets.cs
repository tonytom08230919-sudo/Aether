namespace Aether.Physics;

public static partial class Presets
{
    public static Body NewBody(Kind kind,string? name=null)
    {
        var (label,mass,radius,size,color)=kind switch{
            Kind.Star=>("恒星",1.0,0.008,12.0,"ffbd70"),
            Kind.Ocean=>("海洋行星",0.000003,0.00009,720.0,"469dec"),
            Kind.Gas=>("气态巨行星",0.001,0.001,112.0,"e0b384"),
            Kind.Rock=>("岩石行星",0.0000004,0.000044,850.0,"d18657"),
            Kind.Moon=>("卫星",0.00000001,0.00001,1800.0,"aeb9ca"),
            Kind.Ice=>("冰行星",0.00005,0.0003,220.0,"71d5e7"),
            Kind.Comet=>("彗星",1e-12,0.000004,2400.0,"88ffff"),
            Kind.Asteroid=>("小行星",1e-10,0.00001,1500.0,"c8ad94"),
            _=>("探测器",1e-15,0.000001,5000.0,"e7d9ac")
        };
        return new(){Name=name??label,Kind=kind,Mass=mass,Radius=radius,Size=size,Color=color,Rings=kind==Kind.Gas,
                     Mode=kind==Kind.Probe?Gravity.Passive:Gravity.Mutual};
    }
    public static World Binary(double p=2,bool planar=false)
    {
        var w=new World{Planar=planar}; w.Law.P=p;
        var sun=NewBody(Kind.Star,"曦光");var pl=NewBody(Kind.Ocean,"沧澜");
        sun.Mass=0.9;pl.Mass=0.1;
        var speed=Math.Sqrt(1.05);
        sun.R=new(-0.1,0);pl.R=new(0.9,0);
        sun.U=new(0,-0.1*speed);pl.U=new(0,0.9*speed);
        w.Add(sun);w.Add(pl);
        w.RestartSegment();return w;
    }
}
