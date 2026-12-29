using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using Wide = System.Runtime.Intrinsics.Vector512<double>;
using Native = System.Numerics.Vector<double>;

namespace Aether.Physics;

public sealed partial class World
{
    private DirectWorkspace? _direct;
    private bool UseRowPotential=>Bodies.Count>=128&&Law.G!=0&&Law.Soft<1e150&&CanTree;
    private bool UseVectorNewton=>Vector.IsHardwareAccelerated&&UseRowPotential;
    private double? _stagedPotential;

    // Reduce the i<j triangle in constant row order with Kahan compensation.
    private static double AddRow(double total,double row,ref double correction)
    {
        double term=row-correction,next=total+term;
        correction=(next-total)-term;
        return next;
    }
    // For fresh or copied states and scalar CPUs, use the same softened radius
    // and sum in exactly the same order without reading the worker's buffers.
    private double? SumPotential(V[]? p)
    {
        double sum=0,error=0,r0=Law.R0,g=Law.G/r0,e=Law.Soft*Law.Soft;
        for(int i=0;i<Bodies.Count;i++){
            var a=Bodies[i];var x=p==null?a.R:p[i];double row=0;
            for(int j=i+1;j<Bodies.Count;j++){
                var b=Bodies[j];var delta=x-(p==null?b.R:p[j]);
                double r=Math.Sqrt(delta.L2+e);
                row+=a.Mass*b.Mass*(g*((r-r0)/r));
            }
            sum=AddRow(sum,row,ref error);
        }
        return double.IsFinite(sum)?sum:null;
    }

    // One arithmetic loop for native SIMD (including ARM64) and wider AVX-512.
    // .NET 10 vector types expose different loads, square roots and comparison masks.
    private interface ILanes<T> where T:struct,ILanes<T>
    {
        static abstract T operator +(T a,T b);
        static abstract T operator -(T a,T b);
        static abstract T operator *(T a,T b);
        static abstract T operator /(T a,T b);
        static abstract int Width {get;}
        static abstract T Broadcast(double value);
        static abstract T Load(double[] array,int i);
        static abstract T Sqrt(T v);
        static abstract T SkipSelf(T r2,int column);
        static abstract T AboveDiagonal(T value,int column);
        static abstract double Lane(T value,int i);
    }
    private readonly struct NativeLanes(Native value):ILanes<NativeLanes>
    {
        private readonly Native v=value;
        public static int Width=>Native.Count;
        public static NativeLanes Broadcast(double d)=>new(new Native(d));
        public static NativeLanes Load(double[] data,int i)=>new(new Native(data,i));
        public static NativeLanes Sqrt(NativeLanes a)=>new(Vector.SquareRoot(a.v));
        public static NativeLanes SkipSelf(NativeLanes r2,int column)=>new(r2.v.WithElement(column,1d));
        public static NativeLanes AboveDiagonal(NativeLanes term,int column)=>new(Vector.ConditionalSelect(
            Vector.GreaterThan(Broadcast(column).v,Native.Indices),term.v,Native.Zero));
        public static double Lane(NativeLanes a,int i)=>a.v[i];
        public static NativeLanes operator +(NativeLanes a,NativeLanes b)=>new(a.v+b.v);
        public static NativeLanes operator -(NativeLanes a,NativeLanes b)=>new(a.v-b.v);
        public static NativeLanes operator *(NativeLanes a,NativeLanes b)=>new(a.v*b.v);
        public static NativeLanes operator /(NativeLanes a,NativeLanes b)=>new(a.v/b.v);
    }
    private readonly struct WideLanes(Wide value):ILanes<WideLanes>
    {
        private readonly Wide v=value;
        public static int Width=>Wide.Count;
        public static WideLanes Broadcast(double d)=>new(Vector512.Create(d));
        public static WideLanes Load(double[] data,int i)=>new(Vector512.Create(data,i));
        public static WideLanes Sqrt(WideLanes a)=>new(Vector512.Sqrt(a.v));
        public static WideLanes SkipSelf(WideLanes r2,int column)=>new(r2.v.WithElement(column,1d));
        public static WideLanes AboveDiagonal(WideLanes term,int column)=>new(Vector512.ConditionalSelect(
            Vector512.GreaterThan(Broadcast(column).v,Wide.Indices),term.v,Wide.Zero));
        public static double Lane(WideLanes a,int i)=>a.v[i];
        public static WideLanes operator +(WideLanes a,WideLanes b)=>new(a.v+b.v);
        public static WideLanes operator -(WideLanes a,WideLanes b)=>new(a.v-b.v);
        public static WideLanes operator *(WideLanes a,WideLanes b)=>new(a.v*b.v);
        public static WideLanes operator /(WideLanes a,WideLanes b)=>new(a.v/b.v);
    }

    // Each lane owns one target, so neither the SIMD width nor task scheduling changes
    // the order of its source additions. Source j always runs from 0 through n-1.
    private sealed class DirectWorkspace
    {
        private readonly double[] x,y,z,m,lower,energy;
        private readonly int[] order;
        private readonly ParallelOptions parallel=new(){MaxDegreeOfParallelism=Math.Clamp(Environment.ProcessorCount-1,1,8)};
        public int Capacity=>order.Length;

        public DirectWorkspace(int n)
        {
            x=new double[n+Wide.Count];y=new double[n+Wide.Count];z=new double[n+Wide.Count];m=new double[n+Wide.Count];
            energy=new double[n];lower=new double[n];order=new int[n];
        }
        public bool Load(List<Body> bodies,V[] p)
        {
            for(int i=0;i<bodies.Count;i++){
                var b=bodies[i];var r=p[i];
                // Let the scalar path diagnose extreme distances and singular pairs.
                if(!(r.L2<=1e300))return false;
                x[i]=r.X;y[i]=r.Y;z[i]=r.Z;m[i]=b.Mass;
            }
            return true;
        }
        public bool Kick(int n,Law law,V[] acc)=>Vector512.IsHardwareAccelerated
            ?Kick<WideLanes>(n,law,acc):Kick<NativeLanes>(n,law,acc);
        private bool Kick<T>(int n,Law law,V[] acc) where T:struct,ILanes<T>
        {
            var e=T.Broadcast(law.Soft*law.Soft);var g=T.Broadcast(law.G);
            var r0=T.Broadcast(law.R0);var strength=T.Broadcast(law.G/law.R0);
            [MethodImpl(MethodImplOptions.AggressiveOptimization)]
            void Run(int block){
                int stop=Math.Min(n,(block+1)*64);
                for(int i=block*64;i<stop;i+=T.Width){
                    var a=default(T);var b=default(T);var c=default(T);
                    var rows=default(T);var mi=T.Load(m,i);
                    var xi=T.Load(x,i);var yi=T.Load(y,i);var zi=T.Load(z,i);
                    for(int j=0;j<n;j++){
                        var u=T.Broadcast(x[j])-xi;var v=T.Broadcast(y[j])-yi;var w=T.Broadcast(z[j])-zi;
                        var r2=u*u+v*v+w*w+e;
                        // Only the target's own lane is masked. Coincident distinct bodies
                        // with zero softening still fault through the scalar fallback.
                        if((uint)(j-i)<(uint)T.Width)r2=T.SkipSelf(r2,j-i);
                        var r=T.Sqrt(r2);var mj=T.Broadcast(m[j]);
                        var f=mj*(g/(r2*r));
                        a+=u*f;b+=v*f;c+=w*f;
                        if(j>i){
                            var term=mi*mj*(strength*((r-r0)/r));
                            if(j<i+T.Width)term=T.AboveDiagonal(term,j-i);
                            rows+=term;
                        }
                    }
                    for(int k=0;k<T.Width&&i+k<n;k++){
                        acc[i+k]=new(T.Lane(a,k),T.Lane(b,k),T.Lane(c,k));energy[i+k]=T.Lane(rows,k);
                    }
                }
            }
            int blocks=(n+63)/64;
            if(n<640||Environment.ProcessorCount<4){for(int b=0;b<blocks;b++)Run(b);}
            else Parallel.For(0,blocks,parallel,Run);
            for(int i=0;i<n;i++)if(!acc[i].Finite)return false;
            return true;
        }
        public double? Potential(int n)
        {
            double sum=0,error=0;
            for(int i=0;i<n;i++)sum=AddRow(sum,energy[i],ref error);
            return double.IsFinite(sum)?sum:null;
        }
        // A complete drift outside the 3R slab cannot enter the encounter sphere.
        // This pruning is never used for the gravitational field.
        public bool Encounters(World w,V[] p)
        {
            int n=w.Bodies.Count;
            double maxRadius=0;
            for(int a=0;a<n;a++){
                lower[a]=Math.Min(w._x[a].X,p[a].X);
                order[a]=a;
                maxRadius=Math.Max(maxRadius,w.Bodies[a].Radius);
            }
            Array.Sort(lower,order,0,n);
            for(int a=0;a<n;a++){
                int l=order[a];
                double end=Math.Max(w._x[l].X,p[l].X);
                double limit=3*(w.Bodies[l].Radius+maxRadius);
                for(int b=a+1;b<n&&lower[b]-end<=limit;b++){
                    int i=Math.Min(l,order[b]),j=Math.Max(l,order[b]);
                    w.CheckApproach(i,j,p[j]-p[i]);
                    if(w._approaches.Count>=256)return false;
                }
            }
            w._approaches.Sort();
            return true;
        }
    }
    private DirectWorkspace NewtonBuffer()
    {
        int n=Bodies.Count;
        if(_direct==null||_direct.Capacity<n)_direct=new(n);
        return _direct;
    }
    private void CheckApproach(int i,int j,V d)
    {
        double r=3*(Bodies[i].Radius+Bodies[j].Radius),oldX=_x[j].X-_x[i].X;
        if(oldX>r&&d.X>r||oldX< -r&&d.X< -r)return;
        var old=_x[j]-_x[i];var delta=d-old;
        var near=Entry(old,delta,r);
        if(near<=1&&(near>0||Time==Orbit.StartTime&&(Steps==0||old.Dot(delta)<0)))_approaches.Add((i,j,near));
    }
    private bool TryVectorNewton(V[] x,V[] acc,bool contact)
    {
        var t=NewtonBuffer();
        if(!t.Load(Bodies,x)||!t.Kick(Bodies.Count,Law,acc))return false;
        if(contact)_stagedPotential=t.Potential(Bodies.Count);
        if(contact&&!t.Encounters(this,x)){
            // Dense pass. Preserve the original lexicographic 256-event limit.
            _approaches.Clear();
            for(int i=0;i<Bodies.Count&&_approaches.Count<256;i++)
                for(int j=i+1;j<Bodies.Count&&_approaches.Count<256;j++)CheckApproach(i,j,x[j]-x[i]);
        }
        return true;
    }
}
