using Aether.Physics;
using Godot;

namespace Aether;

public partial class Main
{
    // Offline review footage, using the same controls, simulation and render
    // targets as the release. The frame count never enters performance data.
    private bool _filmStep;
    private IEnumerable<int> LaboratoryClip()
    {
        Load(Presets.Make("precession"));
        CrossStep(11520);ChangeDt(W.Dt*.5);CrossStep(42840);
        _mouse=new(-100,-100);_frames=Math.Max(120,_frames);
        View.Span=3.7;View.PlaneSpan=3.25;View.Elevation=.75;
        yield return 6;
        const int fps=30;
        const int seconds=24;
        using var film=new Film(Path.Combine(_outputDir,"laboratory.avi"),(int)Size.X,(int)Size.Y,fps);
        for(int i=0;i<fps*seconds;i++){
            double t=(double)i/fps;
            if(i==3*fps){Click("split");yield return 5;}
            if(i==5*fps){Click("pane1");yield return 3;Click("split2");yield return 3;}
            if(i==7*fps){
                Click("toOverlay");yield return 4;
                Click("page2");yield return 3;foreach(var wait in SelectPlot(5))yield return wait;
            }
            if(i==11*fps){
                Click("exportCsv");yield return 3;
                Click("stride");yield return 3;Fill("17");yield return 3;
                Click("runReplay");yield return 3;
                while(_modal=="busy")yield return 2;
                yield return 4;Click("next");yield return 3;
                AssertUi(_interval is {Segments.Length:2},"two independent time segments in the review");
            }
            if(i==12*fps+15){
                Click("saveReplay");yield return 3;
                while(_modal=="busy")yield return 2;
                yield return 3;
                AssertUi(_intervalMessage.StartsWith("已导出"),"export from the demonstration");
            }
            if(i==14*fps){
                Click("close");yield return 3;Click("page1");yield return 3;
                Click("units");yield return 3;Click("frame3");yield return 3;
            }
            if(i==16*fps){
                Click("finishUnits");yield return 3;
                Press(Key.I);yield return 3;Click("read4");yield return 3;
            }
            if(i==18*fps){
                Click("readDone");yield return 3;Press(Key.C);yield return 3;
                Click("perturbVy");yield return 3;Click("delta");yield return 3;Fill("-0.002");yield return 3;
            }
            if(i==20*fps){
                Click("fourDelta");yield return 3;
                Click("page2");yield return 3;foreach(var wait in SelectPlot(10))yield return wait;
            }
            _filmStep=t<7||t>=20;
            if(_filmStep){
                int steps=t<7?72:164;
                _sim.Speed=W.Dt*steps*fps;
                CrossStep(steps);
            }
            if(t<5){
                View.Yaw=-.66+t*.25;
                View.Elevation=.72+.25*Math.Sin(.84*t);
                View.Span=t<3?3.8-.35*Math.Sin(t*.89):3.2;
            }
            if(t>=7&&t<11){_chartAngle=.3+(t-7)*.73;_chartTilt=.48+.28*Math.Sin(t-7);}
            _toast="";_mouse=new(-100,-100);_dirty=true;
            yield return 2;
            using var frame=GetViewport().GetTexture().GetImage();frame.Convert(Image.Format.Rgb8);
            film.Frame(frame.SaveJpgToBuffer(.95f));
        }
        AssertUi(film.Count==fps*seconds&&_graph==10&&Difference(_sim.Worlds[3],true)>0,"24-second laboratory review");
    }
}
