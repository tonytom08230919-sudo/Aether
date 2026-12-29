using Aether.Physics;
using Godot;

namespace Aether;

public partial class Main
{
    private (int Part,string Caption,double Progress)? _chapter;
    private void ClipCaption()
    {
        if(_chapter is not {} c)return;
        if(_demo=="lawclip"){LawCaption(c.Part,c.Caption,c.Progress);return;}
        if(_demo=="artclip"){ArtCaption(c.Part,c.Caption,c.Progress);return;}
        var r=R(22,_height-185,204,73);
        Box(r,new Color("091425f4"),13,Edge);
        var ink=c.Part is 2 or 5?LightGold:LightBlue;
        Mono($"AETHER    0{c.Part} / 06",39,r.Position.Y+19,12,ink,178);
        Txt(c.Caption,39,r.Position.Y+43,16,Starlight,175,HorizontalAlignment.Left,_bold);
        Box(R(39,r.Position.Y+61,170,2),Surface,1);
        Box(R(39,r.Position.Y+61,170*(float)c.Progress,2),ink,1);
    }

    // One video frame per explicit integration target. This recording is
    // isolated from the interactive worker and from the performance runs.
    private IEnumerable<int> EncounterClip()
    {
        Pause();_mouse=new(-90,-90);
        const int fps=30,seconds=40;
        using var film=new Film(Path.Combine(_outputDir,"encounter.avi"),(int)Size.X,(int)Size.Y,fps);
        void Evolve(double t,double start,double stop,int from,int to)
        {
            double span=stop-start;
            int step=from+(int)Math.Round((to-from)*Math.Clamp((t-start+1d/fps)/span,0,1));
            _filmStep=true;_sim.Speed=(to-from)*W.Dt/span;
            CrossStep((int)Math.Max(0,step-W.Steps));
        }
        for(int i=0;i<seconds*fps;i++){
            double time=(double)i/fps;
            _filmStep=false;
            if(i==2*fps){Press(Key.F1);yield return 4;}
            if(i==4*fps){
                Click("lesson2");yield return 3;Click("searchTerm");yield return 3;
                Fill("vX");yield return 3;
            }
            if(i==6*fps){Click("guideTab0");yield return 3;Click("lesson1");yield return 4;}
            if(i==13*fps){
                AssertUi(W.Steps==1280&&W.Bodies.Count==2,"first endpoint in film");
                Click("guideNext");yield return 4;Click("eventType1");yield return 3;
            }
            if(i==16*fps){Click("changeCourse");yield return 4;}
            if(i==18*fps){Click("guideNext");yield return 4;}
            if(i==19*fps+15){Click("suggestVx");yield return 3;}
            if(i==21*fps){
                Click("applyBody");yield return 4;
                AssertUi(W.Steps==287&&W.Bodies[2].U.X==-.95,"velocity change in film");
            }
            if(i==26*fps){
                AssertUi(W.Steps==1280&&W.Bodies.Count==3,"second endpoint in film");
                Click("guideNext");yield return 3;
            }
            if(i==28*fps+15){Click("switch0");yield return 3;}
            if(i==30*fps){
                Load(Presets.Make("impact",true));yield return 4;
                Click("inspector0");yield return 3;Click("contacts");yield return 3;Click("contact5");yield return 4;
            }
            if(i==32*fps){Click("lawApply");yield return 4;}
            if(i==36*fps){
                AssertUi(W.Bodies.Count==7&&W.Events.Any(evt=>evt.Kind=="破碎"),"six fragments in film");
                Load(Presets.Make("haven"));yield return 4;
                Click("body3");yield return 3;Click("compose");yield return 4;
            }
            if(i==38*fps){Click("applyFormation");yield return 4;}
            if(time<2){
                _filmStep=true;_sim.Speed=6*fps*W.Dt;CrossStep(6);
                View.Yaw=-.26+.12*time;
            }
            if(time>=7&&time<11.5)Evolve(time,7,11.5,0,1280);
            if(time>=21.5&&time<25)Evolve(time,21.5,25,287,1280);
            if(time>=32&&time<35.5)Evolve(time,32,35.5,0,1120);
            if(time>=38){
                View.Yaw=-.56+(time-38)*.38;View.Elevation=.55+.12*(time-38);
                _filmStep=true;_sim.Speed=3*fps*W.Dt;CrossStep(3);
            }
            (int part,string caption)=time switch{
                <2=>(1,"从这里开始"),
                <4=>(1,"按 F1 打开指南"),
                <6=>(1,"查找速度分量"),
                <9.3=>(2,"两颗行星正在靠近"),
                <13=>(2,"合并后剩下两颗天体"),
                <16=>(2,"查看接触记录"),
                <18=>(3,"回到第 287 步"),
                <21=>(3,"只改赤砂的 vX"),
                <25=>(3,"让两颗行星擦肩而过"),
                <26=>(3,"改道后保留三颗天体"),
                <28.5=>(4,"对照同一时刻"),
                <30=>(4,"切回原轨道"),
                <32=>(5,"试试破碎规则"),
                <36=>(5,"六块等质量碎片"),
                <38=>(6,"预览卫星群"),
                _=>(6,"跟随带环行星")
            };
            _chapter=(part,caption,(double)(i+1)/(seconds*fps));
            _toast="";_mouse=new(-90,-90);_dirty=true;
            yield return 2;
            using var frame=GetViewport().GetTexture().GetImage();frame.Convert(Image.Format.Rgb8);
            film.Frame(frame.SaveJpgToBuffer(.96f));
        }
        AssertUi(film.Count==seconds*fps&&W.Bodies.Count==8&&View.Follow==3,"40 seconds of guided encounter footage");
    }
}
