using Aether.Physics;
using Godot;
namespace Aether;

public partial class Main
{
    private float _artFade;
    private void ArtCaption(int part,string caption,double progress)
    {
        string[] words=caption.Split('\n');
        Color accent=part switch{2=>new("ffcc88"),3=>new("f1abe1"),4=>new("a6d8ff"),5=>LightGold,_=>LightBlue};
        if(!_hide){
            float top=_height-195;
            Box(R(16,top,211,107),new Color("091522fd"),12,new Color("354456"));
            Mono($"AETHER   /   {part:00}",32,top+21,13,accent);
            Txt(words[0],32,top+47,17,Starlight,186,HorizontalAlignment.Left,_bold);
            Txt(words[1],32,top+72,14,CaptionInk,186);
            Box(R(32,top+91,179,2),Surface,1);
            Box(R(32,top+91,179*(float)progress,2),accent,1);
            return;
        }
        float a=Mathf.SmoothStep(0,1,_artFade);
        float x=60,y=_height-72+(1-a)*10;
        for(int j=0;j<90;j++)
            DrawRect(R(0,_height-270+j*3,_width,3),new Color(.009f,.015f,.033f,a*j*j*.42f/8100));
        Mono($"A E T H E R     /     {part:00}",x,y-91,15,Alpha(accent,a));
        Txt(words[0],x,y-46,36,Alpha(Starlight,a),520,HorizontalAlignment.Left,_bold);
        Txt(words[1],x,y+1,18,Alpha(new Color("c3d3e2"),a),550);
        Stroke(x,y+34,x+190,y+34,Alpha(accent,.27f*a),1);
        Stroke(x,y+34,x+190*(float)progress,y+34,Alpha(accent,a),1.6f);
    }

    // This is a capture script, executed only by --verify=artclip. Camera
    // paths are functions of frame number. A slow capture cannot change the
    // simulated trajectory or the position of a cut.
    private IEnumerable<int> ArtClip()
    {
        Pause();_mouse=new(-90,-90);_toast="";
        const int seconds=90,fps=30;
        bool proof=Arg("scene")=="proof";
        using var film=new Film(Path.Combine(_outputDir,"studio.avi"),(int)Size.X,(int)Size.Y,proof?3:fps);
        var chapters=new List<object>();
        var cuts=new (int First,int Part,string Title,string Info)[]{
            (0,1,"琉璃天球","72 个轨道面，在同一个焦点相遇"),
            (5,1,"F3  轨道画廊","从起点看它生长"),
            (9,2,"日冕花","让引力指数略高于 2，近心点就会逐圈转动"),
            (18,2,"轨道工作室","颜色跟着距离走"),
            (21,2,"换一组渐变","轨道本身保持不变"),
            (24,3,"潮汐纱","内侧的粒子先行一步，丝带沿轨道展开"),
            (31,3,"共转花结","跟着参照星转动，23 条椭圆织成花瓣"),
            (37,4,"双星潮","两颗恒星擦肩而过，16,000 颗粒子被拉成潮汐臂"),
            (45,5,"薄暮之环","绕向背光的一侧，观察落在环面上的行星阴影"),
            (50,5,"导出前先构图","桌面、竖屏和超宽屏"),
            (52,5,"检查手机壁纸","在副本上预览全幅"),
            (55,6,"K  计算与精度","逐对核对 2,048 颗星"),
            (58,6,"扫描六个开角","检查相对均方根和 P95"),
            (62,6,"六万颗测试粒子","只有两颗引力源。粒子受力，不会反过来拉动恒星"),
            (67,7,"F4  自制挑战","选取一个目标区域"),
            (70,7,"再试一次","仅调整第二颗星的速度"),
            (73,7,"进入光环","时限与距离同时满足"),
            (76,7,"比较两次尝试","在相同时间对照位置"),
            (81,7,"保留完整工程","也可单独分享空白题目"),
            (85,8,"轨道仍在继续","按 F3 选择一幅作品，按 H 隐藏界面")
        };
        void Stage(Experiment e,bool clean=true){
            Load(e);View.AutoOrbit=false;_hide=clean;_filmStep=false;_mouse=new(-90,-90);_toast="";
        }
        void Fly(string id,bool exposed=true)=>Stage(Presets.Art(id,exposed));
        static double Ease(double u)=>u*u*(3-2*u);
        void StepTo(double time){
            int n=(int)Math.Round(time/W.Dt)-(int)W.Steps;
            if(n<0)throw new InvalidOperationException("Non-monotone capture time");
            _filmStep=n>0;CrossStep(n);
        }
        int k=0;
        for(int frame=0;frame<fps*seconds;frame++){
            double t=(double)frame/fps;
            if(k+1<cuts.Length&&frame==fps*cuts[k+1].First)k++;
            var cut=cuts[k];int start=cut.First;int stop=k+1<cuts.Length?cuts[k+1].First:seconds;
            double u=(t-start)/(stop-start);
            _filmStep=false;
            if(frame==start*fps){
                switch(start){
                    case 0:Fly("orbits");break;
                    case 5:_hide=false;yield return 3;Press(Key.F3);yield return 3;Click("plate0");yield return 3;break;
                    case 9:Fly("bloom",false);break;
                    case 18:
                        AssertUi(W.Steps==110541,"five integrated paths form the flower");
                        _hide=false;yield return 3;break;
                    case 21:Click("palette2");yield return 3;break;
                    case 24:Fly("silk",false);break;
                    case 31:Fly("lace",false);break;
                    case 37:Fly("encounter",false);break;
                    case 45:Fly("rings");break;
                    case 50:_hide=false;yield return 3;Click("studioPage2");yield return 3;break;
                    case 52:
                        Click("previewFrame");yield return 3;while(_modal=="busy")yield return 1;
                        yield return 3;Click("frame1");yield return 3;while(_modal=="busy")yield return 1;
                        yield return 3;Click("thirds");yield return 3;
                        AssertUi(_modal=="frame"&&_framePreview!=null,"mobile proof in recording");break;
                    case 55:
                        Press(Key.Escape);yield return 4;Stage(Presets.Cluster(2048,42),false);yield return 4;
                        Press(Key.K);yield return 3;Click("reviewPage0");yield return 3;Click("audit");yield return 3;
                        while(_modal=="busy")yield return 1;
                        AssertUi(_audit is {Quadrupole:true,Targets:2048},"cluster reviewed");break;
                    case 58:
                        Click("reviewPage3");yield return 3;Click("scanForce");yield return 3;
                        while(_modal=="busy")yield return 1;
                        AssertUi(_scan?.Length==6,"six-angle comparison");break;
                    case 62:
                        Stage(Presets.Make("belt",false,42,60000));View.ShowLabels=false;
                        AssertUi(W.Bodies.Count==60002&&W.SourceCount==2,"sixty thousand independent probes");break;
                    case 67:
                        _hide=false;yield return 3;Press(Key.F4);yield return 3;Click("puzzle2");yield return 3;
                        Click("showClue");yield return 3;break;
                    case 70:
                        Click("openPuzzle");yield return 3;while(_modal=="busy")yield return 1;
                        yield return 4;
                        foreach(var wait in EnterLaunch(".91"))yield return wait;
                        CrossStep(2330);yield return 3;
                        AssertUi(_sim.Challenge is {Closed:true,Won:false},"first attempt timed out");
                        Click("goalRetry");yield return 4;Click("goalQuick");yield return 3;
                        Click("vel1");yield return 3;Fill(".9954451150103322");yield return 3;break;
                    case 73:Click("applyBody");yield return 4;break;
                    case 76:
                        AssertUi(_sim.Challenge is {Won:true,EndStep:2217},"visible run reached the first valid sample");
                        Click("viewGoal");yield return 4;Click("overlay0");yield return 4;
                        AssertUi(_matches.Count>100,"matched two histories");break;
                    case 81:
                        Click("backToAttempts");yield return 3;Click("inspectTrial0");yield return 3;
                        Click("compareGoals");yield return 3;Click("inspectTrial0");yield return 3;break;
                    case 85:Fly("orbits");break;
                }
                chapters.Add(new{frame,seconds=start,part=cut.Part,title=cut.Title,info=cut.Info,scene=_sim.Scenario,W.Dt});
            }
            if(frame==fps*19+12){Click("colorBy");yield return 3;}
            if(frame==fps*22+5){Click("applyPalette");yield return 3;}
            switch(start){
                case 0:
                    View.Yaw=-.6+1.06*u;View.Elevation=.22+.23*Ease(u);View.Span=3.28-.46*(1-Ease(u));break;
                case 9:StepTo(107.95*(.04+.96*Ease(Math.Min(1,u*1.12))));break;
                case 24:
                    View.Yaw=-.88+.58*u;View.Elevation=.46+.14*u;StepTo(.45+11.2*u);break;
                case 31:StepTo(1+42.98*Ease(Math.Min(1,u*1.07)));break;
                case 37:
                    View.Yaw=.02+.29*u;View.Elevation=.75+.22*u;
                    StepTo(6.8+4.03*Ease(Math.Min(1,u*1.06)));break;
                case 45:View.Yaw=-1.02+.38*u;View.Elevation=.10-.09*u;break;
                case 62:View.Yaw=.8*u;View.Elevation=.24+.51*Ease(u);StepTo(1.8*u);break;
                case 73:
                    _sim.Speed=2217*W.Dt/2.4;StepTo(2217*W.Dt*Math.Min(1,u*1.25));break;
                case 76:_matchIndex=(int)Math.Round((_matches.Count-1)*Ease(Math.Min(1,u*1.09)));break;
                case 85:View.Yaw=.46+.88*u;View.Elevation=.45+.20*u;View.Span=3.28+.62*Ease(u);break;
            }
            if(proof&&frame%10!=0)continue;
            _chapter=(cut.Part,cut.Title+"\n"+cut.Info,u);
            _artFade=(float)Math.Clamp(Math.Min((t-start)*2.7,(stop-t)*2.7),0,1);
            _toast="";_idle=0;_mouse=new(-90,-90);_dirty=true;
            yield return 2;
            using var image=GetViewport().GetTexture().GetImage();image.Convert(Image.Format.Rgb8);
            film.Frame(image.SaveJpgToBuffer(.97f));
        }
        AssertUi(film.Count==(proof?3:fps)*seconds&&chapters.Count==cuts.Length,"ninety seconds of captured studio and experiment views");
        Evidence("chapters",chapters);
    }
}
