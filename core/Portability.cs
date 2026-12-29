using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace Aether.Physics;

// Shared by the headless release and the command line checks. The reference path
// never reads the saved file back: it advances the original, uninterrupted run.
public static partial class Portability
{
    private const int Format=1, SaveAt=3491;
    private static readonly int[] Stops=[0,1,256,7000,24000];
    private static readonly JsonSerializerOptions Json=new(){WriteIndented=true};
    private sealed record State(string Group,double Power,long Step,double Time,V R0,V U0,V R1,V U1,
        V RelativeR,V RelativeU,Periapsis[] Peri,int Events,int Samples);
    private sealed record Fixture(int Version,string Platform,string Sha256,State[][] Stops);
    private static string Platform=>RuntimeInformation.OSDescription+" / "+RuntimeInformation.ProcessArchitecture+
        " / "+RuntimeInformation.FrameworkDescription;
    private static string Digest(string file)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
    private static State Capture(World w)
    {
        var a=w.Bodies[0];var b=w.Bodies[1];
        return new(w.Name,w.Law.P,w.Steps,w.Time,a.R,a.U,b.R,b.U,b.R-a.R,b.U-a.U,
            [..w.Orbit.Peri],w.Events.Count,w.Orbit.Series.Count);
    }
    private static IEnumerable<State[]> Continue(Experiment e)
    {
        int done=0;
        foreach(int stop in Stops){
            for(;done<stop;done++)e.Advance();
            yield return e.Worlds.Select(Capture).ToArray();
        }
    }
    public static void Prepare(string folder)
    {
        Directory.CreateDirectory(folder);
        string file=Path.Combine(folder,"continuation.aether");
        string reference=Path.Combine(folder,"reference.json");
        if(File.Exists(file)||File.Exists(reference))throw new IOException("请选择空的续算样本目录。");
        var e=Presets.Make("precession");
        e.Title="跨设备续算 · 倾斜四宇宙";
        e.Edit(w=>{
            foreach(var b in w.Bodies){
                b.R=b.R.Rotate(V.I,.71)+new V(.15,-.22,.05);
                b.U=b.U.Rotate(V.I,.71)+new V(.007,-.002,.003);
            }
        },"倾斜轨道及质心平移",true);
        e.Active=1;e.View.Frame=3;e.View.Split=true;e.View.Visible[2]=false;
        e.Units.Real=true;
        for(int i=0;i<SaveAt;i++)e.Advance();
        ProjectFile.Save(file,e);
        var fixture=new Fixture(Format,Platform,Digest(file),Continue(e).ToArray());
        File.WriteAllText(reference,JsonSerializer.Serialize(fixture,Json));
    }
    public static bool Verify(string folder,string output)
    {
        if(string.IsNullOrWhiteSpace(folder)||string.IsNullOrWhiteSpace(output))
            throw new ArgumentException("需要样本目录与独立的报告目录。");
        const double vectorTolerance=1e-9,timeTolerance=1e-8,angleTolerance=1e-8;
        Directory.CreateDirectory(output);
        string result=Path.Combine(output,"result.json");
        if(File.Exists(result))throw new IOException("报告已存在，请选择新目录。");
        var observations=new List<object>();
        string origin="",digest="",error="";
        try{
            string file=Path.Combine(folder,"continuation.aether");
            if(new FileInfo(file).Length>8*1024*1024)throw new InvalidDataException("样本过大。");
            var reference=JsonSerializer.Deserialize<Fixture>(File.ReadAllText(Path.Combine(folder,"reference.json")))
                ??throw new InvalidDataException("没有参考轨道。");
            digest=Digest(file);origin=reference.Platform;
            if(reference.Version!=Format||reference.Sha256!=digest||reference.Stops.Length!=Stops.Length)
                throw new InvalidDataException("样本和连续运行参考表不匹配。");
            var e=ProjectFile.Read(file);
            if(!e.Four||e.Main.Steps!=SaveAt||e.Active!=1||!e.View.Split||e.View.Frame!=3||
               e.View.Visible[2]||!e.Units.Real||e.Now.BeforeEdits.Count!=1)
                throw new InvalidDataException("初始分组、编辑历史或观察设置不一致。");
            int index=0;
            foreach(var actual in Continue(e)){
                var target=reference.Stops[index];
                if(target.Length!=actual.Length)throw new InvalidDataException("参考表缺少分组。");
                for(int j=0;j<actual.Length;j++){
                    var a=actual[j];var b=target[j];
                    bool structure=a.Group==b.Group&&a.Step==SaveAt+Stops[index]&&a.Step==b.Step&&a.Time==b.Time&&
                        a.Power==b.Power&&a.Events==b.Events&&a.Samples==b.Samples&&
                        a.Peri.Select(p=>p.N).SequenceEqual(b.Peri.Select(p=>p.N));
                    double r=Math.Max((a.R0-b.R0).Length,(a.R1-b.R1).Length);
                    double u=Math.Max((a.U0-b.U0).Length,(a.U1-b.U1).Length);
                    double dr=(a.RelativeR-b.RelativeR).Length,du=(a.RelativeU-b.RelativeU).Length;
                    double dt=0,da=0;
                    foreach(var (p,q) in a.Peri.Zip(b.Peri)){
                        dt=Math.Max(dt,Math.Abs(p.Time-q.Time));da=Math.Max(da,Math.Abs(p.Angle-q.Angle));
                    }
                    bool ok=structure&&Math.Max(Math.Max(r,u),Math.Max(dr,du))<=vectorTolerance&&
                        dt<=timeTolerance&&da<=angleTolerance;
                    observations.Add(new{a.Group,a.Step,a.Time,structure,r,u,dr,du,periCount=a.Peri.Length,dt,da,ok});
                    if(!ok)error="部分观测超出续算容差或事件记录不一致。";
                }
                index++;
            }
        }catch(Exception ex){error=ex.Message;}
        bool passed=error.Length==0&&observations.Count==Stops.Length*4;
        File.WriteAllText(result,JsonSerializer.Serialize(new{passed,error,origin,platform=Platform,digest,
            vectorTolerance,timeTolerance,angleTolerance,observations},Json));
        return passed;
    }
}
