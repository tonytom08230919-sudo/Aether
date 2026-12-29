using Aether.Physics;
using Godot;
using System.Runtime.CompilerServices;

namespace Aether;

public static class Math3
{
    public static Vector3 Float(this V v)=>new((float)v.X,(float)v.Y,(float)v.Z);
    public static V Double(this Vector3 v)=>new(v.X,v.Y,v.Z);
    public static Color Ink(this Body b)=>new(b.Color);
    public static Vector3 Linear(this Color color){var c=color.SrgbToLinear();return new(c.R,c.G,c.B);}
}

public sealed class ProjectionRig
{
    public V Right, Up, Back, Focus, Camera;
    public V Origin;
    public World Source=null!;
    public ReferenceFrame Basis=ReferenceFrame.Inertial;
    public float Width,Height;
    public Vector2 Middle;
    public double Span,Scale,Distance,Pixels;
    public bool Ortho;
    public int Frame;
    public int RefIndex;
    public const float Fov=41;
    public void Sync(Experiment e,Vector2 screen,World? reference=null,double margin=1,double flatYaw=0)
    {
        var w=e.Main;var view=e.View;
        Width=screen.X;Height=screen.Y;Middle=screen*.5f;
        Ortho=view.Ortho;
        double yaw=Ortho?flatYaw:view.Yaw, altitude=Ortho?Math.PI/2:view.Elevation;
        (var s,var c)=Math.SinCos(yaw);
        Right=new(c,s,0);Back=new(s*Math.Cos(altitude),-c*Math.Cos(altitude),Math.Sin(altitude));
        Up=Back.Cross(Right).Unit();
        Span=(Ortho?view.PlaneSpan:view.Span)*margin;
        Scale=100/Span;
        Distance=Ortho?Span*12:Span*.5/Math.Tan(Fov*Math.PI/360);
        Pixels=Height/Span;
        Source=reference??w;
        Basis=ReferenceFrame.Resolve(Source,view);
        Frame=Basis.Kind;RefIndex=Basis.Index;
        Origin=Basis.Origin;
        var pan=Ortho?view.PlaneCenter:view.Center;
        Focus=pan;
        if(view.Follow>=0&&Source.Bodies.Find(b=>b.Id==view.Follow) is { } target)Focus+=FramePoint(target.R);
        Camera=Focus+Back*Distance;
    }
    public V Turn(V d)=>Basis.Turn(d);
    public V FramePoint(V r)=>Basis.Point(r);
    public V WorldPoint(V r)=>Basis.ToWorld(r);
    public bool Project(V r,out Vector2 xy,out double magnification)=>LocalProject(FramePoint(r),out xy,out magnification);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool LocalProject(V local,out Vector2 xy,out double magnification)
    {
        var diff=local-Focus;
        double depth=Distance-diff.Dot(Back);
        magnification=Ortho?Pixels:Pixels*Distance/depth;
        if(depth<Span*.00005){xy=new(-10000,-10000);return false;}
        xy=Middle+new Vector2((float)(diff.Dot(Right)*magnification),-(float)(diff.Dot(Up)*magnification));
        return xy.IsFinite()&&MathF.Abs(xy.X)<1e6&&MathF.Abs(xy.Y)<1e6;
    }
    public bool PlaneHit(Vector2 xy,double z,out V hit)
    {
        var d=xy-Middle;
        var shift=Right*(d.X/Pixels)-Up*(d.Y/Pixels);
        var o=Ortho?Camera+shift:Camera;
        var ray=Ortho?-Back:(shift-Back*Distance).Unit();
        double dot=Basis.Untwist(ray).Z;
        if(Math.Abs(dot)<1e-6){hit=default;return false;}
        double distance=(z-WorldPoint(o).Z)/dot;
        hit=WorldPoint(o+ray*distance);
        return distance>0&&hit.Finite;
    }
    public void Fit(Experiment e)
    {
        e.View.Center=e.View.PlaneCenter=default;e.View.Follow=-1;
        e.View.Yaw=-.18;e.View.Elevation=.72;
        var a=ReferenceFrame.Resolve(e.Main,e.View).Origin;
        double size=e.Main.Bodies.Select(x=>(x.R-a).Length+x.Radius).DefaultIfEmpty(1.0).Max();
        if(size<=.01)size=1;
        e.View.Span=e.View.PlaneSpan=Math.Clamp(size*2.92,1e-9,1e14);
    }
}
