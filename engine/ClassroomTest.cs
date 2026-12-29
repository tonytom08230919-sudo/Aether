using Aether.Physics;
using Godot;

namespace Aether;

public partial class Main
{
    private IEnumerable<int> WaitForLab()
    {
        while(_modal=="busy")yield return 2;
        yield return 4;
        AssertUi(GuideActive&&_paused&&_sim.Lab!=null,"paused lesson ready "+_card.Id);
        var session=_sim.Lab!;
        var initial=W.Time;
        var replay=_sim.Worlds.Select(w=>w.Copy()).ToArray();
        Click("speed");yield return 3;Fill(Math.Min(256,session.Target*W.Dt*2).ToString("R"));yield return 3;
        Click("runClass");yield return 3;
        var start=_now;
        while(!_paused&&_now-start<35)yield return 1;
        AssertUi(_paused&&W.Steps==session.Target&&W.Time>initial&&session.Samples.Count is >200 and <=514&&
            session.Samples[^1].Time==W.Time&&_sim.Worlds.All(g=>g.Steps==W.Steps),session.Id+" stops at the advertised step");
        for(long n=replay[0].Steps;n<W.Steps;n++)Timeline.Advance(replay);
        Same(_sim.Worlds,replay,session.Id+" uninterrupted integration including all tracks");
        yield return 4;
    }
    private IEnumerable<int> CheckReadingGuide(LabCard card,bool full)
    {
        var parent=_modal;var diagram=_diagram;var mark=_diagramAt;
        var time=W.Time;var pos=_inspectionTime;int series=_reading;
        if(full)Click("explainReadings");else Press(Key.F1);
        yield return 3;
        var guide=card.Guide;
        AssertUi(_modal=="readingHelp"&&_answer==-1&&ReadingCard==card&&_readingReturn==parent,
            "readings and question open at "+card.Id+" "+parent);
        if(full){
            CheckLayout("reading guide "+card.Id);
            AssertUi(TextSize(guide.Prompt,16,_bold)<805&&guide.Answers.All(a=>TextSize(a,15)<398)&&
                guide.Meanings.All(s=>TextSize(s,15)<1230)&&TextSize(guide.Explanation,14)<1675,
                "meaning and question fit at "+card.Id);
            Click("answer"+(1-guide.Correct));yield return 3;
            AssertUi(_answer==1-guide.Correct&&_modal=="readingHelp","feedback before retry "+card.Id);
            if(card.Id=="ellipse")Still("retry-ellipse");
            Click("answer"+guide.Correct);yield return 3;
            AssertUi(_answer==guide.Correct&&W.Time==time,"answer without advancing "+card.Id);
            Still("reading-"+card.Id);
            Click("backReading");
        }else if(card.Group%2==1)Press(Key.Escape);else Press(Key.F1);
        yield return 3;
        AssertUi(_modal==parent&&_diagram==diagram&&mark==_diagramAt&&W.Time==time&&_inspectionTime==pos&&
            _answer==-1&&_reading==series,"reading guide returns to the selected state "+card.Id+" "+parent);
    }
    private IEnumerable<int> ClassroomTest()
    {
        Pause();var before=W.Copy();
        Click("new");yield return 3;Click("lib2");yield return 3;Click("classicBook");yield return 5;
        AssertUi(_modal=="class"&&_card.Id=="ellipse"&&_classPlanar,"library to classroom");
        var records=new List<object>();
        foreach(var c in Laboratory.Cards.Where(c=>!c.IsLaw)){
            if(c.Id=="triangle")Click("shape1");else Click("class_"+c.Id);
            yield return 3;
            var start=_now;
            while(_diagram is {IsCompleted:false}&&_now-start<15)yield return 1;
            AssertUi(_diagram is {IsCompletedSuccessfully:true}&&_card.Id==c.Id,"computed preview "+c.Id);
            yield return 3;
            var slider=FindButton("scrubDiagram").R;
            Pointer(slider.GetCenter(),true);Pointer(slider.GetCenter(),false);yield return 3;
            AssertUi(Math.Abs(_diagramAt-.5)<.001,"scrub "+c.Id);
            CheckLayout(c.Id+" manual");Still("book-"+c.Id);
            foreach(int n in CheckReadingGuide(c,true))yield return n;
        }
        Click("classDim1");yield return 3;Click("classBack");yield return 4;
        AssertUi(_modal=="library"&&_libPlanar,"close restores previous library choice");
        Click("about_ellipse");yield return 3;
        AssertUi(_card.Id=="ellipse"&&_modal=="class","template explanation opens with no reset");
        Press(Key.Escape);yield return 2;Press(Key.Escape);yield return 3;
        Same([before],[W],"all preview work is isolated");
        Press(Key.F1);yield return 3;Click("classicBook");yield return 4;
        foreach(var c in Laboratory.Cards.Where(c=>!c.IsLaw)){
            if(c.Id=="triangle")Click("shape1");else Click("class_"+c.Id);
            yield return 3;
            Click("classDim"+(c.Id is "solar" or "eight"?"1":"0"));yield return 2;
            Click("startClass");yield return 3;
            foreach(int n in WaitForLab())yield return n;
            var lab=_sim.Lab!;
            Still("view-"+c.Id);CheckLayout(c.Id+" active");
            AssertUi(lab.Id==c.Id&&W.Planar==(c.Id is not ("solar" or "eight")),"current choice "+lab.Id);
            Click("runClass");yield return 4;
            AssertUi(_modal=="results"&&_reading==c.Plot,"instrument opens preferred reading "+lab.Id);
            var graph=FindButton("labCursor").R;
            Pointer(graph.GetCenter(),true);Pointer(graph.GetCenter(),false);yield return 3;
            AssertUi(Math.Abs(_inspectionTime!.Value-W.Time/2)<.001&&_paused,"time cursor "+c.Id);
            Still("values-"+c.Id);CheckLayout(c.Id+" result");
            foreach(int n in CheckReadingGuide(c,false))yield return n;
            for(int i=0;i<3;i++){
                Click("labPlot"+i);yield return 2;
                AssertUi(_reading==i&&W.Time==lab.Samples[^1].Time,"plot "+c.Id+" "+i);
            }
            Click("readoutCsv");yield return 3;
            var csv=File.ReadAllLines(_readoutPath);
            AssertUi(csv.Length==lab.Samples.Count+1&&csv.Skip(1).Zip(lab.Samples).All(s=>{
                var cells=s.First.Split(',');
                return cells.Length==9&&double.Parse(cells[5])==s.Second.Time&&
                    Enumerable.Range(0,3).All(k=>double.Parse(cells[6+k])==s.Second[k]);
            }),"full teaching CSV "+c.Id);
            File.Copy(_readoutPath,Path.Combine(_outputDir,c.Id+".csv"));
            records.Add(new{lab.Id,lab.Choice,W.Steps,W.Time,point=lab.Samples[^1]});
            Click("changeChoice");yield return 3;
            if(c.Id=="slingshot"){
                Click("choice1");yield return 3;Click("startClass");yield return 3;
                foreach(int n in WaitForLab())yield return n;
                Click("runClass");yield return 4;
                AssertUi(_previousLab==lab&&lab.Samples[^1].C>.5&&_sim.Lab!.Samples[^1].C<-.5,
                    "matched slingshots resolve opposite changes in specific energy");
                Still("overlay");Click("readoutCsv");yield return 3;
                var overlay=File.ReadAllLines(_readoutPath);
                AssertUi(overlay.Length==1+lab.Samples.Count+_sim.Lab!.Samples.Count&&overlay[^1].Contains("上次"),
                    "overlay export preserves both curves");
                File.Copy(_readoutPath,Path.Combine(_outputDir,"overlay.csv"));Click("changeChoice");yield return 3;
            }
        }
        AssertUi(Directory.GetFiles(Saves,"*.aether").Length>=11,"automatic save when changing exercises");
        Click("classBack");yield return 3;Click("returnClass");yield return 3;
        Click("leaveClass");yield return 3;
        AssertUi(!GuideActive&&W.Time>1.8&&_sim.Four,"finish keeps all measured groups");
        Press(Key.F2);yield return 3;
        AssertUi(_modal=="class"&&_card.Id=="chaos","F2 returns to the correct chapter");
        Click("resumeLab");yield return 4;
        AssertUi(_modal=="results"&&GuideActive&&_sim.Lab is {Hidden:false},"recover finished curves without restarting");
        Evidence("classroom",records);
    }
}
