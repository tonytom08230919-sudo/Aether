using System.Text.Json;
namespace Aether.Physics;

public static partial class Portability
{
    public const string CursorSample="时间轴 · 合并前回放.aether",PairSample="天体观测 · 任意配对.aether";
    public static void PrepareStageSix(string folder)
    {
        Directory.CreateDirectory(folder);
        var collision=Presets.Make("impact",true);
        collision.Speed=.26;
        for(int i=0;i<1280;i++)collision.Advance();
        collision.Display(collision.Now.AtStep(400));
        ProjectFile.Save(Path.Combine(folder,CursorSample),collision,Path.GetFileNameWithoutExtension(CursorSample));

        var pair=Presets.Make("haven");
        pair.TrackPair(3,4);
        pair.View.Selected=4;
        for(int i=0;i<2300;i++)pair.Advance();
        ProjectFile.Save(Path.Combine(folder,PairSample),pair,Path.GetFileNameWithoutExtension(PairSample));
    }
    public static bool VerifyStageSix(string folder,string results)
    {
        string error="";
        var rows=new List<object>();
        try{
            foreach(string name in new[]{CursorSample,PairSample}){
                var path=Path.Combine(folder,name);
                var e=ProjectFile.Read(path);
                bool ok=e.Format==Experiment.CurrentFormat&&e.Title==Path.GetFileNameWithoutExtension(name)&&
                    ProjectFile.Peek(path)==e.Card&&e.Branches.Count==0;
                var start=e.Main.Steps;
                var end=e.Recording.Worlds[0].Copy();
                if(name==CursorSample){
                    ok&=e.Reviewing&&start==400&&end.Steps==1280&&e.Main.Bodies.Count==3&&end.Bodies.Count==2;
                    if(!ok)throw new InvalidDataException("时刻或碰撞记录不符。");
                    for(int i=400;i<646;i++)e.Advance();
                    ok&=e.Main.Bodies.Count==3;
                    e.Advance();
                    ok&=e.Main.Bodies.Count==2&&e.Main.Events.Any(s=>s.Kind=="合并"&&s.Step==647);
                    for(int i=647;i<1280;i++)e.Advance();
                }else{
                    ok&=!e.Reviewing&&start==2300&&e.View.Selected==4&&
                        e.Main.Watch==new OrbitPair(3,4)&&e.Main.Orbit is {Source:3,Target:4}&&
                        e.Main.Orbit.Series.Count>0;
                    if(!ok)throw new InvalidDataException("观测卡或选定对象不符。");
                    e.Display(e.Now.AtStep(256));
                    ok&=e.Main.Watch==new OrbitPair(3,4)&&e.Main.Orbit.Series.Count>0;
                    e.GoLive();
                }
                ok&=!e.Reviewing&&e.Branches.Count==0&&e.Main.Steps==end.Steps&&
                    e.Main.Events.SequenceEqual(end.Events)&&e.Main.Orbit.Series.SequenceEqual(end.Orbit.Series)&&
                    e.Main.Bodies.Zip(end.Bodies).All(p=>p.First.Id==p.Second.Id&&p.First.R==p.Second.R&&p.First.U==p.Second.U);
                e.Advance();end.Step();
                ok&=e.Main.Steps==end.Steps&&e.Main.Bodies.Zip(end.Bodies).All(p=>p.First.R==p.Second.R&&p.First.U==p.Second.U);
                e.Validate();
                rows.Add(new{file=name,start,continued=e.Main.Steps,branches=e.Branches.Count,digest=Digest(path),ok});
                if(!ok)throw new InvalidDataException("回放或观测复核失败   "+name);
            }
        }catch(Exception ex){error=ex.Message;}
        bool passed=error==""&&rows.Count==2;
        File.WriteAllText(Path.Combine(results,"playback.json"),JsonSerializer.Serialize(new{passed,error,platform=Platform,rows},Json));
        return passed;
    }
}
