using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Aether.Physics;

// A file-only round trip. The receiver sees no sender state, control trajectory
// or profile. Each invocation is a fresh process using the shipped physics DLL.
internal static class TransferChecks
{
    const double Tolerance=1e-10;
    static void Need(bool b,string detail)
    {
        if(!b)throw new InvalidDataException(detail);
    }
    static string Hash(string file)
    {
        using var stream=File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }
    static Experiment Read(string path)
    {
        var e=ProjectFile.Read(path);
        Need(Equals(ProjectFile.Peek(path),e.Card),"Incorrect preview card");
        return e;
    }
    static void Advance(Experiment e,int n)
    {
        long start=e.Main.Steps;
        for(int i=0;i<n;i++)e.Advance();
        Need(e.Main.Steps==start+n,"Transfer skipped steps");
        e.Validate();
    }
    static object Compare(World a,World b)
    {
        var gap=ScaleStudy.Compare(a,b);
        Need(a.Time==b.Time&&a.Steps==b.Steps&&a.Dt==b.Dt&&a.Tracks.Count==b.Tracks.Count&&
            gap.PositionMax<Tolerance&&gap.SpeedMax<Tolerance,"Different states after round trip");
        double worst=0;
        int points=0;
        foreach(var (x,y) in a.Tracks.Zip(b.Tracks)){
            Need(x.BodyId==y.BodyId&&x.Stride==y.Stride&&x.Points.Count==y.Points.Count,"Sampling clock");
            for(int i=0;i<x.Points.Count;i++){
                var p=x.Points[i];var q=y.Points[i];
                Need(p.Time==q.Time,"Different trail time");
                worst=Math.Max(worst,(p.Position-q.Position).Length);
                points++;
            }
        }
        Need(worst<Tolerance,"Different trails");
        return new{step=a.Steps,time=a.Time,gap,points,maxTrackGap=worst};
    }
    static void EditQuestion(Experiment e,string dir)
    {
        var seed=e.Question();
        var original=seed.Challenge!;
        var rules=original.Rules();
        rules.Name="穿过光环 · 窄环";rules.Tolerance=.02;rules.Limit=1;
        seed.BeginChallenge(rules);
        var blank=seed.Question();
        Need(blank.Challenge!.Series!=original.Series&&blank.Branches.Count==0,"Edited challenge identity");
        ProjectFile.Save(Path.Combine(dir,"narrow-question.aether"),blank);
        blank.Edit(w=>w.Bodies[1].U=new V(0,.9954451150103322),"调整次星初速度");
        for(int j=0;j<2400&&!blank.Challenge.Closed;j++)blank.Advance();
        Need(blank.Challenge is {Won:true,Tries:1,EndStep:>2217},"Revised challenge did not reach the smaller target");
        ProjectFile.Save(Path.Combine(dir,"narrow-solution.aether"),blank);
    }
    static object CheckEditedQuestion(string dir)
    {
        var blank=Read(Path.Combine(dir,"narrow-question.aether"));
        var solved=Read(Path.Combine(dir,"narrow-solution.aether"));
        Need(blank.Challenge is {Won:false,Tries:0,Tolerance:.02,Limit:1,Moves.Count:0} &&
             blank.Branches.Count==0&&blank.Now.Frames.Count==1&&blank.Main.Events.Count==0&&
             solved.Challenge is {Won:true,Tries:1,Tolerance:.02,Limit:1,EndStep:>2217}&&
             blank.Challenge.Series==solved.Challenge.Series,"New question or attempt modified");
        var replay=solved.Reproduce();
        var verified=Compare(solved.Main,replay.Main);
        long hit=solved.Challenge!.EndStep;
        solved.BranchAt((hit-1)*solved.Main.Dt,"退回到进入光环之前");
        Need(solved.Main.Steps==hit-1&&solved.Challenge is {Closed:false,Tries:1},"Unexpected previous result");
        solved.Advance();
        Need(solved.Challenge is {Won:true}&&solved.Challenge.EndStep==hit,"First hit after rewind");
        var rewound=Compare(replay.Main,solved.Main);
        return new{hit,radius=solved.Challenge!.Tolerance,verified,rewound};
    }
    public static void Run(string role,string incoming,string outgoing)
    {
        bool receiver=role=="receive";
        bool returning=role=="return";
        Need(receiver||returning||role=="send","Unknown role");
        CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo(receiver?"fr-FR":"zh-CN");
        CultureInfo.CurrentUICulture=CultureInfo.CurrentCulture;
        var cores=Environment.ProcessorCount;
        var vector=System.Numerics.Vector.IsHardwareAccelerated;
        Need(receiver?cores==1&&!vector:cores==4,"Runtime profile is not isolated");
        Directory.CreateDirectory(outgoing);
        var rows=new List<object>();
        foreach(var (id,count) in new[]{("bloom",6),("cluster",2048),("shared",2),("belt",60002)}){
            string name=id+".aether";
            var path=Path.Combine(incoming,name);
            var e=Read(path);long start=e.Main.Steps;
            Need(e.Main.Bodies.Count==count&&e.Worlds.Length==1,"Unexpected case "+id);
            if(id=="shared"){
                Need(e.Challenge is {Won:true,EndStep:2217,Tries:1,Tolerance:.04}&&e.Branches.Count==2&&
                    e.Reproduce().Main.Steps==2217,"The original solution is not repeatable");
                if(receiver)EditQuestion(e,outgoing);
            }
            if(id=="belt")Need(e.Main.SourceCount==2&&e.Branches.Count>0,"Missing test particle branch");
            if(id=="cluster")Need(e.Main.Tree&&e.Main.Quadrupole,"Tree settings");
            if(id=="bloom"){
                Need(e.View.Art.Enabled&&e.View.Art.Palette==(returning?3:1),"Lost artwork palette");
                if(receiver){e.View.Art.Palette=3;e.View.Art.Gain=1.5;}
                if(returning)Need(e.View.Art.Gain==1.5,"Changed gain");
            }
            object? before=null,after=null;
            if(returning){
                // The verifier alone can read the original and make an
                // uninterrupted control, using exactly the original step.
                var control=Read(Path.Combine(outgoing,"control",name));
                Advance(control,64);
                Need(e.Branches.Count==control.Branches.Count,"Missing historical versions");
                foreach(var (a,b) in control.Branches.Zip(e.Branches))Compare(a.Worlds[0],b.Worlds[0]);
                before=Compare(control.Main,e.Main);
                Advance(control,32);Advance(e,32);
                after=Compare(control.Main,e.Main);
            }else{
                Advance(e,receiver?48:16);
                ProjectFile.Save(Path.Combine(outgoing,name),e);
            }
            rows.Add(new{id,count,input=Hash(path),start,stop=e.Main.Steps,branches=e.Branches.Count,before,after});
        }
        object? revised=returning?CheckEditedQuestion(incoming):null;
        var data=new{passed=true,role,cores,vector,culture=CultureInfo.CurrentCulture.Name,
            assembly=Hash(typeof(World).Assembly.Location),rows,revised};
        File.WriteAllText(Path.Combine(outgoing,"transfer.json"),JsonSerializer.Serialize(data));
        Console.WriteLine($"PASS {role} [{data.culture} / {cores} / SIMD {vector}] {rows.Count} files");
    }
}
