using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Aether.Physics;

// Longitudinal fixture for the two largest cluster tiers, outside the UI.
// The half-step solver deliberately uses a different data layout and code
// path: target-centric summation, individual x/y/z arrays and explicit kicks.
internal static class HorizonChecks
{
    private sealed class Direct
    {
        private readonly double[] x,y,z,u,v,w,m,ax,ay,az;
        private readonly double soft2,h;
        private readonly int n;
        private readonly ParallelOptions workers=new(){MaxDegreeOfParallelism=Math.Clamp(Environment.ProcessorCount-1,1,4)};
        public long Steps {get;private set;}
        public Direct(World seed)
        {
            if(seed.Time!=0||seed.SourceCount!=seed.Bodies.Count||seed.Law.G!=1||seed.Law.P!=2||
                !seed.Law.Standard||seed.Law.SignedPairs||seed.Contact!=Contact.Ignore||seed.Law.Soft!=.018)
                throw new ArgumentException("Expected the standard isolated cluster.");
            n=seed.Bodies.Count;soft2=seed.Law.Soft*seed.Law.Soft;h=seed.Dt*.5;
            x=new double[n];y=new double[n];z=new double[n];u=new double[n];v=new double[n];w=new double[n];
            ax=new double[n];ay=new double[n];az=new double[n];m=new double[n];
            for(int i=0;i<n;i++){
                var b=seed.Bodies[i];
                x[i]=b.R.X;y[i]=b.R.Y;z[i]=b.R.Z;
                u[i]=b.U.X;v[i]=b.U.Y;w[i]=b.U.Z;m[i]=b.Mass;
            }
            Field();
        }
        private void Field()
        {
            Parallel.For(0,(n+63)/64,workers,k=>{
                int stop=Math.Min(n,(k+1)*64);
                for(int i=k*64;i<stop;i++){
                    double X=x[i],Y=y[i],Z=z[i],a=0,b=0,c=0;
                    for(int j=0;j<n;j++){
                        // Self contributes exactly zero for this nonzero epsilon.
                        double dx=x[j]-X,dy=y[j]-Y,dz=z[j]-Z;
                        double rr=dx*dx+dy*dy+dz*dz+soft2;
                        double s=m[j]/(rr*Math.Sqrt(rr));
                        a+=dx*s;b+=dy*s;c+=dz*s;
                    }
                    ax[i]=a;ay[i]=b;az[i]=c;
                }
            });
        }
        public void Step()
        {
            for(int i=0;i<n;i++){
                u[i]+=.5*h*ax[i];v[i]+=.5*h*ay[i];w[i]+=.5*h*az[i];
                x[i]+=h*u[i];y[i]+=h*v[i];z[i]+=h*w[i];
            }
            Field();
            for(int i=0;i<n;i++){
                u[i]+=.5*h*ax[i];v[i]+=.5*h*ay[i];w[i]+=.5*h*az[i];
            }
            Steps++;
        }
        public void Write(BinaryWriter file)
        {
            for(int i=0;i<n;i++){
                file.Write(x[i]);file.Write(y[i]);file.Write(z[i]);
                file.Write(u[i]);file.Write(v[i]);file.Write(w[i]);
            }
        }
    }

    internal static void Write(BinaryWriter file,World world)
    {
        foreach(var b in world.Bodies){
            file.Write(b.R.X);file.Write(b.R.Y);file.Write(b.R.Z);
            file.Write(b.U.X);file.Write(b.U.Y);file.Write(b.U.Z);
        }
    }
    public static void Run(string dir)
    {
        Directory.CreateDirectory(dir);
        var logs=new List<object>();
        foreach(int count in new[]{2048,6000})foreach(bool planar in new[]{true,false}){
            int dim=planar?2:3;
            var tree=Presets.Cluster(count,42,planar).Main;
            var pair=tree.Copy(false);pair.Tree=false;pair.RestartSegment();
            var half=new Direct(pair);
            var name=$"track-{dim}d-{count}.bin";
            using var output=new BinaryWriter(File.Open(Path.Combine(dir,name),FileMode.CreateNew));
            var marks=new[]{0,ScaleStudy.SuggestedSteps(tree),128,256,512,768,1024};
            var times=new List<object>();
            foreach(int mark in marks){
                var clock=Stopwatch.StartNew();
                while(tree.Steps<mark)tree.Step(false);
                double treeSeconds=clock.Elapsed.TotalSeconds;
                clock.Restart();
                while(pair.Steps<mark)pair.Step(false);
                double pairSeconds=clock.Elapsed.TotalSeconds;
                clock.Restart();
                while(half.Steps<2*mark)half.Step();
                double halfSeconds=clock.Elapsed.TotalSeconds;
                if(pair.Steps!=mark||tree.Steps!=mark||half.Steps!=2*mark||pair.Time!=tree.Time||pair.Time!=mark/512d)
                    throw new InvalidDataException("Clock mismatch");
                Write(output,tree);Write(output,pair);half.Write(output);output.Flush();
                times.Add(new{step=mark,time=pair.Time,treeSeconds,pairSeconds,halfSeconds});
                Console.WriteLine($"{name} step {mark}: {treeSeconds+pairSeconds+halfSeconds:F2} s");
            }
            logs.Add(new{name,count,dim,seed=tree.Seed,h=tree.Dt,epsilon=tree.Law.Soft,theta=tree.Opening,times});
        }
        var assembly=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(World).Assembly.Location))).ToLowerInvariant();
        File.WriteAllText(Path.Combine(dir,"clocks.json"),JsonSerializer.Serialize(new{assembly,logs}));
    }
}
