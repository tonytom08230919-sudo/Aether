using System.Text.Json;
namespace Aether.Physics;

public static partial class Portability
{
    // Recompute every endpoint from step zero, compare it with the saved
    // state, then continue both runs. This checks model dispatch at load and
    // the persistence of dissipated energy independently of camera settings.
    public static bool VerifyLaws(string file,string output)
    {
        Directory.CreateDirectory(output);
        var json=Path.Combine(output,"laws.json");
        if(File.Exists(json))throw new IOException("已有定律报告，请选择新目录。");
        string digest="",error="";
        const double tolerance=1e-9;
        var comparisons=new List<object>();
        static void Require(bool ok,string message){
            if(!ok)throw new InvalidDataException(message);
        }
        try{
            if(new FileInfo(file).Length>8*1024*1024)throw new InvalidDataException("定律样本过大。");
            digest=Digest(file);
            var e=ProjectFile.Read(file);
            Require(e.Four&&e.Scenario=="force-comparison"&&e.Active==3&&e.Main.Time==4&&e.Main.Steps==4096&&
                e.Now.Frames[0].Time==0,"定律对照的初始时刻或分组不一致。");
            var rerun=Timeline.Snapshot(e.Now.Frames[0].Worlds);
            for(int j=0;j<4;j++){
                foreach(var g in new[]{e.Worlds[j],rerun[j]}){
                    var q=g.Law;
                    Require(g.Dt==1d/1024&&g.Bodies.Count==2&&g.Name=="ABCD"[j].ToString()&&
                        q.G==1&&q.R0==1&&q.P==(j==1?0:2)&&q.Formula==(j==1?"(r0/r)^2":"")&&
                        q.Soft==0&&q.RepelRadius==0&&q.Range==0&&q.Wave==0&&q.Field==default&&
                        q.Pairs.Length==0&&!q.SignedPairs&&q.Extras.Length==0&&q.Drag==(j==3?.06:0)&&
                        q.Curve.Length==(j==2?129:0)&&!q.LegacyVelocity,"定律设置不同。");
                    if(j==2)for(int n=0;n<=256;n++){
                        double r=n/128d;
                        Require(Math.Abs(q.CurveAt(r)-(1-.35*Math.Max(0,1-2*Math.Abs(r-1))))<1e-13,"曲线采样不符。");
                    }
                }
                var origin=Presets.Binary();
                Require(rerun[j].Steps==0&&origin.Bodies.Zip(rerun[j].Bodies).All(s=>
                    s.First.Id==s.Second.Id&&s.First.Mass==s.Second.Mass&&s.First.Mode==s.Second.Mode&&
                    (s.First.R-s.Second.R).Length<1e-13&&(s.First.U-s.Second.U).Length<1e-13),"同初态检查失败。");
            }
            for(int n=0;n<4096;n++)Timeline.Advance(rerun,false);
            foreach(int count in new[]{0,512}){
                for(int n=0;n<count;n++){Timeline.Advance(rerun,false);e.Advance();}
                for(int j=0;j<4;j++){
                    var a=rerun[j];var b=e.Worlds[j];
                    double dr=0,dv=0,budget=0;
                    foreach(var (left,right) in a.Bodies.Zip(b.Bodies)){
                        dr=Math.Max(dr,(left.R-right.R).Length);dv=Math.Max(dv,(left.U-right.U).Length);
                        Require(left.Id==right.Id&&left.Mass==right.Mass,"天体身份不同。");
                    }
                    if(j==3){
                        var p=a.Balance()??throw new InvalidDataException("缺少复算收支。");
                        var q=b.Balance()??throw new InvalidDataException("缺少已保存的耗散记录。");
                        budget=new[]{Math.Abs(p.Dissipated-q.Dissipated),Math.Abs(p.Residual-q.Residual),
                            Math.Abs(p.Change-q.Change),Math.Abs(p.Work-q.Work)}.Max();
                        Require(q.Dissipated>0&&q.Change<0&&Math.Abs(q.Residual)<1e-6,"耗散或收支残差不符。");
                    }
                    bool ok=a.Time==b.Time&&a.Steps==b.Steps&&dr<=tolerance&&dv<=tolerance&&budget<=tolerance;
                    comparisons.Add(new{group=b.Name,b.Steps,b.Time,dr,dv,budget,passed=ok});
                    Require(ok,"定律对照复演不一致。");
                }
                Require(rerun[0].Bodies.Zip(rerun[1].Bodies).All(s=>(s.First.R-s.Second.R).Length<tolerance&&
                    (s.First.U-s.Second.U).Length<tolerance),"牛顿组与公式组不一致。");
            }
        }catch(Exception ex){error=ex.Message;}
        bool passed=error==""&&comparisons.Count==8;
        File.WriteAllText(json,JsonSerializer.Serialize(new{passed,error,digest,platform=Platform,tolerance,comparisons},Json));
        return passed;
    }
}
