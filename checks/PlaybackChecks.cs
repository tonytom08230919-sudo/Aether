using Aether.Physics;
using static HistoryChecks;
using System.IO.Compression;
using System.Text.Json;

internal static class PlaybackChecks
{
    private const string Folder="artifacts/check-files";
    public static void Register(Action<string,Action> test)
    {
        Experiment Roundtrip(Experiment e,string name="cursor"){
            var path=Path.Combine(Folder,name+".aether");
            ProjectFile.Save(path,e);return ProjectFile.Read(path);
        }
        test("sixth stage examples restore a saved playhead, an unbranched future and a stable observer",()=>{
            const string dir="artifacts/evidence";
            Portability.PrepareStageSix(dir);
            if(!Portability.VerifyStageSix(dir,dir))throw new Exception(File.ReadAllText(dir+"/playback.json"));
        });
        test("saving a copy never mutates live titles and cannot downgrade a custom pair",()=>{
            var e=Presets.Make("haven");e.TrackPair(3,4);Go(e,80);
            var title=e.Title;var path=Path.Combine(Folder,"pair-safety.aether");
            ProjectFile.Save(path,e,"新标题");
            Require(e.Title==title&&ProjectFile.Peek(path)!.Title=="新标题"&&ProjectFile.Read(path).Title=="新标题");
            e.Display(e.Now.AtStep(18));ProjectFile.Save(path,e,"过去");
            Require(e.Title==title&&ProjectFile.Peek(path)!.Title=="过去"&&ProjectFile.Read(path).Position==e.Position);
            Throws<ArgumentException>(()=>ProjectFile.Save(path,e,new string('x',201)));
            Require(e.Title==title&&ProjectFile.Read(path).Title=="过去");
            e.GoLive();e.Format=4;
            using(var f=File.Create(path)){
                f.Write("AETHER01\n"u8);
                using var gz=new GZipStream(f,CompressionMode.Compress);
                JsonSerializer.Serialize(gz,e);
            }
            Throws<InvalidDataException>(()=>ProjectFile.Read(path));
        });
        test("a cancellable large-system seek beyond the file replay budget saves an exact compact anchor",()=>{
            var e=Presets.Cluster(2048,42);e.Now.Every=2;
            e.Edit(w=>w.Opening=.24,"精细开角");
            Go(e,99);
            int anchors=e.Now.Frames.Count;var head=e.Main.Copy();
            Throws<SimulationFault>(()=>e.Now.AtStep(91));
            using var job=new CancellationTokenSource();
            var view=e.Now.AtTime(91*e.Main.Dt,job.Token);
            e.Display(view);Require(e.Reviewing&&e.Main.Steps==91);
            var copy=Roundtrip(e,"dense-cursor");
            Same(e.Main,copy.Main);
            Require(e.Recording.Frames.Count==anchors&&copy.Recording.Frames.Count==anchors+1);
            Require(copy.Main.Steps==91&&copy.Recording.Frames[^1].Time==copy.Main.Time&&copy.Branches.Count==0);
            Go(copy,8);Same(head,copy.Main);
            Require(!copy.Reviewing&&copy.Branches.Count==0);
        });
        test("continuous playhead across a merger, saved in the past and reopened with its full future",()=>{
            var e=Presets.Make("impact");Go(e,1280);var latest=e.Main.Copy();
            var trail=latest.Tracks.Select(t=>t.Points.ToArray()).ToArray();
            var head=e.Now;var collision=e.Main.Events.Single(x=>x.Kind=="合并");
            var mark=head.AtEvent(0,collision,true);
            e.Display(mark);Require(e.Reviewing&&e.Recording==head&&e.Main.Steps==646&&e.Main.Bodies.Count==3);
            Require(!e.Main.Events.Any(x=>x.Kind=="合并")&&e.Now.BeforeImpacts.Count==0);
            e=Roundtrip(e,"merger-cursor");
            Require(ProjectFile.Peek(Path.Combine(Folder,"merger-cursor.aether"))==e.Card&&e.Card.Bodies==3);
            Same(mark.Line.Worlds[0],e.Main);Require(e.Position==mark.Mark&&e.Recording.Time==latest.Time);
            e.Advance();Require(e.Main.Steps==647&&e.Main.Bodies.Count==2&&e.Main.Events.Single(x=>x.Kind=="合并").Time==collision.Time);
            Go(e,1280-647);
            Require(!e.Reviewing&&e.Branches.Count==0&&e.NextLine==2);
            Same(latest,e.Main);
            Require(e.Main.Events.SequenceEqual(latest.Events));
            var hit=e.Main.Events.Single(x=>x.Kind=="合并");
            Require(hit.GetHashCode()==collision.GetHashCode()&&hit==collision);
            Require(!ReferenceEquals(hit.Impact!.Products,collision.Impact!.Products));
            Require(hit!=collision with {Impact=collision.Impact with {Products=[hit.Impact.Products[0]+1]}});
            Require(hit!=collision with {Impact=collision.Impact with {Mass=Math.BitIncrement(hit.Impact.Mass)}});
            Require(e.Now.AtEvent(0,collision,true).Line.Steps==646);
            Require(e.Main.Tracks.Select((t,i)=>t.Points.SequenceEqual(trail[i])).All(x=>x));
            e.Validate();
        });
        test("dragging 150 times on a full branch list is reversible and does not change lineage",()=>{
            var e=Presets.Make("ellipse",true);
            for(int i=0;i<16;i++)e.BranchHere("copy "+i);
            Go(e,1700);var head=e.Now;int id=head.Line,serial=e.NextLine;
            var record=JsonSerializer.Serialize(head);
            for(int i=0;i<150;i++){
                var step=i*371%1701;
                e.Display(e.Recording.AtTime(head.SeekStep(step)[0].Time));
                Require(e.Main.Steps==step&&e.Now.Line==id&&e.NextLine==serial&&e.Branches.Count==16);
                Require(e.Main.Orbit.Series.All(p=>p.Time<=e.Main.Time));
            }
            Throws<SimulationFault>(()=>e.BranchHere("over budget"));
            Require(e.Reviewing);
            e.GoLive();
            Require(ReferenceEquals(e.Now,head)&&JsonSerializer.Serialize(head)==record);
        });
        test("historical edits stay local until an explicit choice, then preserve the prefix or fork",()=>{
            var e=Presets.Make("ellipse",false);
            Go(e,91);e.Edit(w=>w.Law.P=2.003,"早");Go(e,341);
            var a=e.Main.Copy();Go(e,230);e.ChangeStep(.001);Go(e,141);
            var head=e.Now;
            e.Display(head.AtStep(a.Steps));
            Throws<SimulationFault>(()=>e.Edit(w=>w.Law.P=3,"未经选择"));
            Throws<ArgumentException>(()=>e.Revise(false,()=>e.Edit(w=>w.Law.R0=-1,"非法")));
            Require(e.Recording==head&&e.Main.Law.P==a.Law.P&&e.Branches.Count==0);
            e.Revise(false,()=>e.Edit(w=>w.Law.P=1.99,"新"));
            Require(!e.Reviewing&&e.Branches.Count==0&&e.Now.Line==1&&e.NextLine==2&&e.Main.Dt==a.Dt);
            Require(e.Now.BeforeEdits.Count==2&&e.Now.BeforeEdits[0].Description=="早"&&e.Now.BeforeEdits[1].Time==a.Time);
            Require(e.Main.Law.P==1.99&&e.Now.Frames.All(f=>f.Time<=a.Time)&&e.Now.SeekStep(102)[0].Law.P==2.003);
            Go(e,320);e=Roundtrip(e);
            var end=e.Main.Copy();e.Display(e.Now.AtStep(200));
            e.Revise(true,()=>e.ChangeStep(.0007));
            Require(!e.Reviewing&&e.Now.Line==2&&e.Now.ParentLine==1&&e.Now.Time<end.Time&&e.Main.Dt==.0007);
            Same(end,e.Branches.Single().Worlds[0]);Roundtrip(e);
        });
        test("four groups, nonbinary timestamps, two edits on one step and automatic restoration in playback",()=>{
            var e=Presets.Make("precession");e.ChangeStep(.003);Go(e,111);
            var first=e.Main.Copy();e.Active=1;e.Edit(w=>w.Law.P=2.009,"甲");e.Active=2;
            e.ChangeStep(.0017);e.Edit(w=>w.Bodies[1].Mass*=.94,"乙");
            var edited=e.Worlds.Select(w=>w.Copy()).ToArray();Go(e,427);var latest=e.Now;
            e.Display(latest.BeforeEdit(2));Require(e.Main.Dt==.003&&e.Worlds[1].Law.P==2.009);
            e=Roundtrip(e);
            Require(e.Reviewing&&e.Now.BeforeEdits.Count==2);
            e.Advance();Require(e.Now.Steps==111&&e.Main.Dt==.0017);
            e.Display(e.Recording.AtTime(Math.BitDecrement(first.Time)));
            Require(e.Main.Steps==110&&e.Main.Dt==.003&&e.Worlds[1].Law.P==2.001);
            e.Advance();for(int i=0;i<4;i++)Same(e.Worlds[i],edited[i]);
            Go(e,427);
            Require(!e.Reviewing&&e.Active==2&&e.Branches.Count==0);
            for(int i=0;i<4;i++)Same(e.Worlds[i],latest.Worlds[i]);
        });
        test("Undo at a paused clock, including an edit at step zero and cursor re-open",()=>{
            var e=Presets.Make("blank",true);
            e.Edit(w=>w.Add(Presets.NewBody(Kind.Star)),"加入恒星");
            e.Edit(w=>w.Add(new Body{R=V.I,U=V.J,Name="行星"}),"加入行星");
            e.Display(e.Now.BeforeEdit(1));Require(e.Main.Bodies.Count==1&&e.Now.Frames.Count==1);
            e=Roundtrip(e);Require(e.Main.Bodies.Count==1&&e.Recording.Worlds[0].Bodies.Count==2);
            e.Display(e.Recording.BeforeEdit(0));Require(e.Main.Bodies.Count==0);
            e.Advance();Require(!e.Reviewing&&e.Main.Bodies.Count==2&&e.Main.Steps==0);
        });
        test("viewed challenges do not leak future scores, restorable lessons do not lose observations",()=>{
            var e=Presets.Puzzle(2);e.Edit(w=>w.Bodies[1].U=w.Bodies[0].U+new V(0,Math.Sqrt(1.2)),"发射");Go(e,2217);
            Require(e.Challenge!.Won);e.Display(e.Now.AtStep(19));
            Require(e.Challenge is {Tries:1,Won:false,BestStep:-1});
            e=Roundtrip(e);
            Require(e.Challenge is {Tries:1,Won:false,BestStep:-1}&&e.Recording.Trial!.Won);
            Go(e,2217-19);Require(!e.Reviewing&&e.Challenge is {Won:true,EndStep:2217});
            var lesson=Laboratory.Create("ellipse",1,false);
            Go(lesson,350);var quiz=lesson.Lab!.Samples.ToArray();
            lesson.Display(lesson.Now.AtStep(5));Require(lesson.Lab==null);
            lesson=Roundtrip(lesson);lesson.GoLive();Require(lesson.Lab!.Samples.SequenceEqual(quiz));
        });
        test("cancellation, mismatched timeline, tampered or stale playhead are rejected",()=>{
            var e=Presets.Make("ellipse");Go(e,610);
            Throws<OperationCanceledException>(()=>e.Now.AtTime(0,new CancellationToken(true)));
            Throws<SimulationFault>(()=>e.Display(Presets.Make("binary").Now.AtStep(0)));
            Throws<SimulationFault>(()=>e.Now.AtTime(double.NaN));
            Throws<SimulationFault>(()=>e.Now.AtStep(611));
            string file=Path.Combine(Folder,"bad-cursor.aether");
            foreach(var mark in new[]{new Playhead(5,22),new Playhead(9,0,Edit:5678),new Playhead(5,0,Event:76845),new Playhead(-2,8)}){
                e.Cursor=mark;
                using(var f=File.Create(file)){
                    f.Write("AETHER01\n"u8);
                    using var gz=new GZipStream(f,CompressionMode.Compress);
                    JsonSerializer.Serialize(gz,e);
                }
                Throws<InvalidDataException>(()=>ProjectFile.Read(file));
            }
        });
    }
}
