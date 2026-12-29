using Aether.Physics;
using Godot;
namespace Aether;

public partial class Main
{
    private void LawCaption(int part,string caption,double progress)
    {
        float y=_height-191;
        var ink=part is 3 or 5?LightGold:LightBlue;
        Box(R(14,y,169,111),new Color("0b192bfb"),13,Edge);
        Mono($"AETHER   0{part} / 06",28,y+21,13,ink,145);
        TextBlock(caption,28,y+51,142,15,Starlight,22,2);
        Box(R(28,y+94,139,3),Surface,1);
        Box(R(28,y+94,139*(float)progress,3),ink,1);
    }
    private IEnumerable<int> LawClip()
    {
        Pause();_mouse=new(-90,-90);
        const int fps=30,seconds=64;
        using var film=new Film(Path.Combine(_outputDir,"classroom.avi"),(int)Size.X,(int)Size.Y,fps);
        var chapters=new List<object>();
        string previous="";
        void Evolve(int frame,int first,int stop){
            if(frame<first||frame>=stop)return;
            var session=_sim.Lab!;
            long target=(long)Math.Round((frame-first+1d)*session.Target/(stop-first));
            _filmStep=true;_sim.Speed=W.Dt*session.Target*fps/(stop-first);
            CrossStep((int)(target-W.Steps));
        }
        void Cursor(string key,double ratio){
            var r=FindButton(key).R;
            var at=new Vector2(r.Position.X+7+(r.Size.X-14)*(float)Math.Clamp(ratio,0,1),r.GetCenter().Y);
            Pointer(at,true);Pointer(at,false);
        }
        IEnumerable<int> Book(string id,int choice=0){
            if(_modal=="results")Click("changeChoice");else Press(Key.F2);
            yield return 3;
            if(_card.IsLaw!=Laboratory.Card(id).IsLaw){
                Click("collection"+(Laboratory.Card(id).IsLaw?1:0));yield return 3;
            }
            Click("class_"+id);yield return 3;
            if(_choice!=choice){Click("choice"+choice);yield return 3;}
            while(_diagram is {IsCompleted:false})yield return 1;
            yield return 3;
            AssertUi(_diagram is {IsCompletedSuccessfully:true}&&_card.Id==id,"recorded manual "+id+" "+choice);
        }
        IEnumerable<int> Begin(bool setup=false){
            Click("startClass");yield return 3;
            while(_modal=="busy")yield return 1;
            yield return 3;
            if(setup){Click("runClass");yield return 3;}
            AssertUi(_sim.Lab?.Id==_card.Id&&W.Time==0&&_modal==(setup?"rules":""),"film start "+_card.Id);
        }
        void Result(){
            AssertUi(_sim.Lab?.Target==W.Steps&&_sim.Lab.Samples[^1].Time==W.Time,"film endpoint "+_card.Id);
            Click("runClass");
        }
        for(int index=0;index<fps*seconds;index++){
            // Keep the physical clock fixed during the six-second question.
            bool question=index is >=390 and <570;
            int i=question?389:index>=570?index-180:index;
            double t=(double)i/fps;_filmStep=false;
            if(i<60){
                _filmStep=true;_sim.Speed=4*fps*W.Dt;CrossStep(4);
                View.Yaw=-.2+.1*t;
            }
            if(i==60)foreach(var k in Book("ellipse"))yield return k;
            if(i is >=60 and <180)Cursor("scrubDiagram",(i-60)/119d);
            if(i==180)foreach(var k in Begin())yield return k;
            Evolve(i,180,300);
            if(i==300){Result();yield return 4;}
            if(index==340){Click("labPlot2");yield return 3;}
            if(index is >=300 and <390)Cursor("labCursor",(index-300)/89d);
            if(index==390){Press(Key.F1);yield return 4;}
            if(index==462){
                Click("answer1");yield return 4;
                AssertUi(_modal=="readingHelp"&&ReadingCard.Id=="ellipse"&&_answer==ReadingCard.Guide.Correct,
                    "film explains the fixed semimajor axis");
            }
            if(index==570){Click("backReading");yield return 3;}
            if(i==390)foreach(var k in Book("eight"))yield return k;
            if(i is >=390 and <465)Cursor("scrubDiagram",(i-390)/74d);
            if(i==465)foreach(var k in Begin())yield return k;
            Evolve(i,465,615);
            if(i==630)foreach(var k in Book("slingshot"))yield return k;
            if(i==705)foreach(var k in Begin())yield return k;
            Evolve(i,705,780);
            if(i==780){
                AssertUi(_sim.Lab!.Samples[^1].C>.5,"first swing-by gains energy");
                foreach(var k in Book("slingshot",1))yield return k;
            }
            if(i==810)foreach(var k in Begin())yield return k;
            Evolve(i,810,885);
            if(i==885){
                AssertUi(_sim.Lab!.Samples[^1].C<-.5&&_previousLab!.Choice==0,"opposite swing-by loses energy");
                Result();yield return 3;
            }
            if(i is >=885 and <975)Cursor("labCursor",(i-885)/89d);
            if(i==975)foreach(var k in Book("formula"))yield return k;
            if(i==1020)foreach(var k in Begin(true))yield return k;
            if(i==1035){Click("newtonFormula");yield return 3;}
            if(i==1080){Click("lawApply");yield return 4;}
            Evolve(i,1080,1155);
            if(i==1155){Result();yield return 3;}
            if(i==1200){
                foreach(var k in Book("brush"))yield return k;
                foreach(var k in Begin(true))yield return k;
            }
            if(i is >=1200 and <=1264){
                var r=FindButton("drawCurve").R;
                float fraction=(i-1200)/64f;
                float a=1-.35f*(1-Math.Abs(2*fraction-1));
                var at=r.Position+new Vector2(r.Size.X*(.25f+.5f*fraction),r.Size.Y*(2-a)/4);
                if(i==1200)Pointer(at,true);else Pointer(at);
                if(i==1264)Pointer(at,false);
            }
            if(i==1265){
                foreach(var k in TypeField("nodeIndex","64"))yield return k;
                foreach(var k in TypeField("nodeValue","0.65"))yield return k;
            }
            if(i==1290){
                Click("probeNode");yield return 3;
                AssertUi(ProbeDraft() is {Radius:1,Curve:.65},"film captures exact midpoint");
            }
            if(i==1350){Click("lawApply");yield return 3;}
            Evolve(i,1350,1440);
            if(i==1440){
                foreach(var k in Book("damping"))yield return k;
                foreach(var k in Begin(true))yield return k;
                Click("lawDrag");yield return 3;
                _entry.Text="0.06";Press(Key.F1);yield return 3;
            }
            if(i==1500){Click("apply");yield return 3;}
            if(i==1530){Click("lawApply");yield return 3;}
            Evolve(i,1530,1620);
            if(i==1620){Result();yield return 4;}
            if(i==1670){
                Click("returnClass");yield return 3;Press(Key.I);yield return 3;Click("read5");yield return 4;
            }
            (int part,string label)=t switch{
                <2=>(1,"宇宙实验室\n物理定律与教学"),
                <6=>(1,"按 F2 读原理\n拖动预览看一圈"),
                <10=>(1,"开普勒椭圆\n近处快，远处慢"),
                <11.33=>(1,"拖动采样线\n看两体间距"),
                <13=>(1,"核对面积速度\n留意纵轴刻度"),
                <15.5=>(2,"三颗等质量恒星\n沿同一路径追逐"),
                <21=>(2,"八字形轨道\n观察周期末回位"),
                <23.5=>(3,"引力弹弓\n只改出发位置"),
                <26=>(3,"第一次掠过\n主星系比能增加"),
                <29.5=>(3,"从另一侧掠过\n主星系比能减少"),
                <32.5=>(3,"两次结果叠图\n同一时刻对照"),
                <34.5=>(4,"保留 A 组\n修改 B 组定律"),
                <36=>(4,"先将 p 设为 0\n再乘 (r0/r)²"),
                <38.5=>(4,"同步播放\n轨迹重合"),
                <40=>(4,"对比相对位置差\n检查浮点误差"),
                <43=>(5,"按住左键绘制\n调整中心节点"),
                <45=>(5,"在 1 L 处核对\n乘子为 0.65"),
                <48=>(5,"恢复播放\n两组逐渐分离"),
                <51=>(6,"线性阻力 γ\n按 F1 查看提示"),
                <54=>(6,"打开阻力\nB 组轨道收缩"),
                <55.66=>(6,"机械能降低\n阻力耗散增加"),
                _=>(6,"按 I 查看收支\n核对 ΔE + D")
            };
            if(question)label=index<462?"按 F1 读懂曲线\n先选一个答案":"保持半长轴\n周期基本不变";
            if(previous!=label){chapters.Add(new{frame=index,seconds=(double)index/fps,part,label});previous=label;}
            _chapter=(part,label,(double)(index+1)/(seconds*fps));_toast="";_idle=0;
            if(_drag!="drawCurve")_mouse=new(-90,-90);_dirty=true;
            yield return 2;
            using var frame=GetViewport().GetTexture().GetImage();frame.Convert(Image.Format.Rgb8);
            film.Frame(frame.SaveJpgToBuffer(.96f));
        }
        AssertUi(film.Count==fps*seconds&&_detailPage==5&&W.Balance() is {Change:<0,Dissipated:>0},
            "64 seconds of actual lab and law footage");
        Evidence("chapters",chapters);
    }
}
