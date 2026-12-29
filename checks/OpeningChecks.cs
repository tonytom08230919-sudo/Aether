using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Aether.Physics;

// Interleave the full pair solver with all six in-app tree openings.
// Rotating the trial order gives each candidate a different neighbour and slot.
// Only Step(false) is timed, without serialization, rendering or frame limits.
internal static class OpeningChecks
{
    static World Setup(int count,bool flat,double angle)
    {
        var w=Presets.Cluster(count,42,flat).Main;
        if(angle==0)w.Tree=false; // zero is only a label for the direct control
        else w.Opening=angle;
        w.RestartSegment();
        return w;
    }
    public static void Run(string dir)
    {
        Directory.CreateDirectory(dir);
        var angles=new[]{0d}.Concat(OpeningScan.Candidates).ToArray();
        var rows=new List<object>();
        foreach(int count in new[]{2048,6000})foreach(bool flat in new[]{true,false}){
            int dim=flat?2:3;
            var seed=Setup(count,flat,.55);
            var epochs=new[]{0,ScaleStudy.SuggestedSteps(seed),128,256,512,768,1024};
            var known=new Dictionary<double,string>();
            foreach(double a in angles){
                var warm=Setup(count,flat,a);
                for(int t=0;t<24;t++)warm.Step(false);
            }
            for(int pass=0;pass<3;pass++)for(int i=0;i<angles.Length;i++){
                double angle=angles[(i+2*pass)%angles.Length];
                var world=Setup(count,flat,angle);
                if(world.Dt!=1d/512||world.Tree!=(angle>0)||!world.Quadrupole||world.Law.Soft!=.018)
                    throw new InvalidDataException("Unexpected solver configuration.");
                using var stream=new MemoryStream(checked(count*epochs.Length*48));
                using var writer=new BinaryWriter(stream);
                var ticks=new List<long>();
                foreach(int epoch in epochs){
                    long start=Stopwatch.GetTimestamp();
                    while(world.Steps<epoch)world.Step(false);
                    ticks.Add(Stopwatch.GetTimestamp()-start);
                    if(world.Steps!=epoch||world.Time!=epoch*world.Dt)throw new InvalidDataException("Bad sample time.");
                    HorizonChecks.Write(writer,world);
                }
                writer.Flush();
                var bytes=stream.GetBuffer().AsSpan(0,(int)stream.Length);
                var hash=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
                var file=$"angle-{dim}d-{count}-{(int)Math.Round(100*angle)}.bin";
                if(pass==0){
                    known.Add(angle,hash);
                    using var target=File.Open(Path.Combine(dir,file),FileMode.CreateNew);
                    target.Write(bytes);
                }else if(known[angle]!=hash)throw new InvalidDataException("Non-repeatable integration at "+file);
                rows.Add(new{file,dim,count,angle,pass,index=i,hash,epochs,ticks});
                Console.WriteLine($"{file} pass {pass+1}: {ticks.Skip(1).Sum()/(double)Stopwatch.Frequency:F4} s");
            }
        }
        var assembly=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(World).Assembly.Location))).ToLowerInvariant();
        var summary=new{assembly,cores=Environment.ProcessorCount,frequency=Stopwatch.Frequency,rows};
        File.WriteAllText(Path.Combine(dir,"clocks.json"),JsonSerializer.Serialize(summary));
    }
}
