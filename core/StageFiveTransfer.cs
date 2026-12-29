using System.Text.Json;
namespace Aether.Physics;

public static partial class Portability
{
    public const string StartPuzzle="穿过光环 · 空白题目.aether",WonPuzzle="穿过光环 · 两次尝试.aether";
    public const string ClusterSample="自引力星团 · 2048 颗.aether",BloomSample="日冕花 · 进动长曝光.aether";
    public static void PrepareStageFive(string folder)
    {
        Directory.CreateDirectory(folder);
        var puzzle=Presets.Puzzle(2);
        // Stable identifier for this bundled exercise, so it can be regenerated
        // from source and compared byte-for-byte with the shipped examples.
        puzzle.Challenge!.Series="a5746c5f733548b691ba9000dac1c5b6";
        ProjectFile.Save(Path.Combine(folder,StartPuzzle),puzzle);
        foreach(double vy in new[]{.91,.9954451150103322}){
            if(puzzle.Challenge!.Closed)puzzle.RetryChallenge();
            puzzle.Edit(w=>w.Bodies[1].U=new V(0,vy),"调整沧澜的速度");
            for(int n=0;n<2500&&!puzzle.Challenge!.Closed;n++)puzzle.Advance();
        }
        puzzle.Title="穿过光环 · 两次尝试";
        if(!puzzle.Challenge!.Won||puzzle.Challenge.EndStep!=2217||puzzle.Branches[0].Trial!.Won)
            throw new SimulationFault("挑战示例的两次尝试不完整。");
        ProjectFile.Save(Path.Combine(folder,WonPuzzle),puzzle);
        var cluster=Presets.Cluster(2048,42);
        for(int n=0;n<64;n++)cluster.Advance();
        cluster.Title="自引力星团 · 2048 颗";
        ProjectFile.Save(Path.Combine(folder,ClusterSample),cluster);
        var bloom=Presets.Art("bloom");
        bloom.Title="日冕花 · 进动长曝光";
        ProjectFile.Save(Path.Combine(folder,BloomSample),bloom);
    }
    public static bool VerifyStageFive(string folder,string results)
    {
        string error="";
        var rows=new List<object>();
        try{
            foreach(string name in new[]{StartPuzzle,WonPuzzle,ClusterSample,BloomSample}){
                string path=Path.Combine(folder,name);
                var e=ProjectFile.Read(path);var w=e.Main;
                if(!Equals(ProjectFile.Peek(path),e.Card))throw new InvalidDataException("收藏馆摘要不一致。");
                bool ok;double residual=0;
                if(name==StartPuzzle){
                    ok=e.Branches.Count==0&&w.Steps==0&&e.Challenge is {Tries:0,Won:false,Type:4}&&e.Now.BeforeEdits.Count==0;
                }else if(name==WonPuzzle){
                    var replay=e.Reproduce();
                    var diff=ScaleStudy.Compare(w,replay.Main);
                    residual=Math.Max(diff.PositionMax,diff.SpeedMax);
                    ok=e.Branches.Count==1&&e.Branches[0].Trial is {Won:false,Tries:1}&&e.Challenge is {Won:true,EndStep:2217}&&residual<1e-10;
                    e.BranchAt(1,"回放");
                    ok&=e.Challenge is {Tries:1,Won:false};
                    for(int i=0;i<1800&&!e.Challenge!.Closed;i++)e.Advance();
                    ok&=e.Challenge is {Won:true,EndStep:2217};
                }else if(name==ClusterSample){
                    var audit=w.Audit(.55,2048);residual=audit.RelativeRms;
                    ok=w is {Steps:64,Quadrupole:true,Tree:true,Bodies.Count:2048}&&audit.Targets==2048&&residual is >0 and <.003;
                }else{
                    ok=e.Scenario=="art-bloom"&&e.View is {Art.Enabled:true,Art.Palette:1,ColorBy:5}&&
                        w.Law.P==2.09&&w.Steps==110541&&w.Tracks.Count==6&&w.Tracks.Min(t=>t.Points.Count)>10000;
                }
                long before=e.Main.Steps;
                for(int i=0;i<16;i++)e.Advance();
                ok&=e.Main.Steps==before+16;
                e.Validate();
                rows.Add(new{file=name,before,after=e.Main.Steps,digest=Digest(path),residual,ok});
                if(!ok)throw new InvalidDataException("第五阶段演化或复算不符   "+name);
            }
        }catch(Exception e){error=e.Message;}
        bool passed=error==""&&rows.Count==4;
        File.WriteAllText(Path.Combine(results,"studio.json"),JsonSerializer.Serialize(new{passed,error,platform=Platform,rows},Json));
        return passed;
    }
}
