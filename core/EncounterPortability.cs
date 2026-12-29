using System.Text.Json;
namespace Aether.Physics;

public static partial class Portability
{
    // This benchmark targets the short, non-chaotic two-line release example.
    // Every endpoint is recomputed from earlier input, not read back as a result.
    public static bool VerifyEncounter(string file,string output)
    {
        Directory.CreateDirectory(output);
        string result=Path.Combine(output,"encounter.json");
        if(File.Exists(result))throw new IOException("已有双时间线报告，请选择新的目录。");
        const double tolerance=2e-11;
        var comparisons=new List<object>();
        string error="",digest="";
        static void Check(bool ok,string message)
        {
            if(!ok)throw new InvalidDataException(message);
        }
        static World Forward(World start,int until)
        {
            var copy=start.Copy();
            Check(start.Steps>=0&&start.Steps<=until,"回放起点超出范围。");
            while(copy.Steps<until)copy.Step();
            return copy;
        }
        void Compare(string test,World actual,World expected)
        {
            var left=actual.Bodies;var right=expected.Bodies;
            Check(left.Count==right.Count&&left.Count>0&&actual.Steps==expected.Steps&&
                actual.Time==expected.Time&&actual.Dt==expected.Dt&&actual.Seed==expected.Seed&&
                actual.NextId==expected.NextId&&actual.Events.Count==expected.Events.Count,test+" 数量或时钟不匹配。");
            double position=0,velocity=0,spin=0,time=0;
            foreach(var (a,b) in left.Zip(right)){
                Check(a.Id==b.Id&&a.Kind==b.Kind&&a.Mode==b.Mode&&a.Charge==b.Charge&&
                    Math.Abs(a.Mass-b.Mass)<=tolerance&&Math.Abs(a.Radius-b.Radius)<=tolerance,
                    test+" 天体、质量或半径不一致。");
                position=Math.Max(position,(a.R-b.R).Length);velocity=Math.Max(velocity,(a.U-b.U).Length);
                spin=Math.Max(spin,(a.SpinMomentum-b.SpinMomentum).Length);
            }
            foreach(var (a,b) in actual.Events.Zip(expected.Events)){
                Check(a.Kind==b.Kind&&a.A==b.A&&a.B==b.B&&a.Step==b.Step&&a.Serial==b.Serial&&
                    a.Before==b.Before&&a.After==b.After&&a.Impact?.Rule==b.Impact?.Rule&&
                    (a.Impact==null||a.Impact.Products.SequenceEqual(b.Impact!.Products)),test+" 事件或产物不一致。");
                time=Math.Max(time,Math.Abs(a.Time-b.Time));
            }
            bool exactBodies=JsonSerializer.Serialize(left)==JsonSerializer.Serialize(right);
            bool exactEvents=JsonSerializer.Serialize(actual.Events)==JsonSerializer.Serialize(expected.Events);
            bool ok=Math.Max(Math.Max(position,velocity),Math.Max(spin,time))<=tolerance;
            comparisons.Add(new{test,step=actual.Steps,count=left.Count,position,velocity,spin,time,exactBodies,exactEvents,ok});
            Check(ok,test+" 误差超过容限。");
        }
        try{
            Check(new FileInfo(file).Length<=8*1024*1024,"样本过大。");
            digest=Digest(file);
            var e=ProjectFile.Read(file);
            Check(e.Scenario=="impact"&&e.Branches.Count==1&&e.Main.Steps==1280&&e.Main.Time==1.25&&
                e.Now.BeforeImpacts.Count==1&&e.Now.BeforeEdits.Count==0&&e.Main.Bodies.Count==2,
                "需要随附的双时间线样本。");
            var original=e.Now;var alternative=e.Branches.Single();
            var hit=e.Main.Events.Single(item=>item.Kind=="合并");
            Check(hit.Step==647&&hit.A==2&&hit.B==3&&hit.Impact?.Rule==Contact.Merge&&
                alternative.ParentLine==original.Line&&alternative.BeforeEdits.Count==1&&
                alternative.Time==original.Time&&alternative.Worlds[0].Bodies.Count==3&&
                !alternative.Worlds[0].Events.Any(item=>item.ContactEvent),"合并事件或分支结构不一致。");
            var start=original.Frames[0].Worlds.Single();
            Check(start.Steps==0&&start.Bodies.Count==3&&start.Dt==1d/1024&&start.Contact==Contact.Merge&&
                start.Law.Standard&&start.Law.G==1&&!start.Tree,"初值不一致。");
            var before=alternative.BeforeEdits.Single().Worlds.Single();
            var after=alternative.Frames[0].Worlds.Single();
            Check(after.Steps==287&&before.Steps==287&&after.Bodies[2].U.X==-.95&&
                before.Bodies[2].U.X!=-.95,"没有指定的速度修改。");
            var changed=before.Copy();changed.Bodies[2].U=changed.Bodies[2].U with{X=-.95};
            Check(JsonSerializer.Serialize(changed.Bodies)==JsonSerializer.Serialize(after.Bodies),"分支还改变了其他初态。");
            Compare("fork",Forward(start,287),before);
            var anchor=original.Visit(0,hit,true)[0];
            Compare("before",Forward(start,646),anchor);
            Compare("after",Forward(start,647),original.Visit(0,hit,false)[0]);
            Compare("merged",Forward(anchor,1280),e.Main);
            Compare("diverted",Forward(after,1280),alternative.Worlds[0]);
        }catch(Exception ex){error=ex.Message;}
        bool passed=error.Length==0&&comparisons.Count==5;
        File.WriteAllText(result,JsonSerializer.Serialize(new{passed,error,platform=Platform,digest,tolerance,comparisons},Json));
        return passed;
    }
}
