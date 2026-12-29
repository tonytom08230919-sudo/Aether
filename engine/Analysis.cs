using Godot;
using Aether.Physics;
namespace Aether;
public partial class Main
{
    private int _graph;
    private static readonly int[][] GraphSets=[[0,1,6],[4,5],[2,7,3,8],[9,10,11]];
    private static readonly string[] GraphTopics=["轨道","相空间","守恒量","质心与差异"];
    private static int GraphSet(int graph)=>Array.FindIndex(GraphSets,g=>g.Contains(graph));
    private readonly List<(double X,double Y)>[] _plotBuffers=[new(),new(),new(),new()];
    private double _chartAngle=.6,_chartTilt=.45;
    private double? _from,_until;
    private int _periNumber=-1;
    private static readonly string[] Graphs=["相对距离","相对速度","能量误差","角动量","二维相图","三维相图","近心进动","机械能","总动量","质心轨迹","位置差","速度差"];
    private static readonly string[] AxisUnits=["r  /  L","v  /  (L/T)","ΔE  /  (K₀ + |U₀|)","|H|  /  (ML²/T)","vᵣ  /  (L/T)","相对相空间   ·   x，y，vₓ","近心累计角  /  °","E  /  (ML²/T²)","|P|  /  (ML/T)","质心 Y  /  L","|Δr|  /  L","|Δv|  /  (L/T)"];
    private int CommonIndex()
    {
        if(!SharedOrbitStart)return -1;
        int n=int.MaxValue,lo=0;
        foreach(var g in _sim.Worlds){
            if(g.Orbit.Peri.Count==0||g.Orbit.Circular)return -1;
            n=Math.Min(n,g.Orbit.Peri[^1].N);lo=Math.Max(lo,g.Orbit.Peri[0].N);
        }
        return n<lo?-1:n;
    }
    private bool SharedPair=>_sim.Worlds.All(g=>g.SamePair(_sim.Worlds[0]));
    private bool SharedOrbitStart=>SharedPair&&_sim.Worlds.All(g=>g.Orbit.StartTime==_sim.Worlds[0].Orbit.StartTime);
    private int SelectedPeri()
    {
        int last=CommonIndex();
        return _periNumber<0||_periNumber>last||_sim.Worlds.Any(g=>PeriAt(g,_periNumber)==null)?last:_periNumber;
    }
    private static Periapsis? PeriAt(World w,int n)
    {
        if(n<0||w.Orbit.Peri.Count==0)return null;
        int index=n-w.Orbit.Peri[0].N;
        if(index<0||index>=w.Orbit.Peri.Count||w.Orbit.Peri[index].N!=n)return null;
        return w.Orbit.Peri[index];
    }
    private static string DriftText(World w,int n)
        =>w.Orbit.Circular?"圆轨道":PeriAt(w,n) is { } p?(p.Angle*Precision.Degrees).ToString("0.0000")+"°":w.Orbit.Escaped?"已逃逸":"待观测";
    private double Difference(World w,bool position)
    {
        var a=_sim.Worlds[0];
        if(!w.SamePair(a))return double.NaN;
        V Vector(World g)=>position?g.PairTarget!.R-g.PairOrigin!.R:g.PairTarget!.U-g.PairOrigin!.U;
        return (Vector(w)-Vector(a)).Length;
    }
    private void AnalysisPage()
    {
        float left=23,top=83,h=_height-223,width=_width-46;
        float sidebar=335,bw=width-sidebar-16,sx=left+bw+16;
        float table=258;
        float area=h-table-14;
        Card(R(left,top,bw,area));
        Card(R(left,top+area+14,bw,table));
        Card(R(sx,top,sidebar,h));
        float u=left+18;
        int set=GraphSet(_graph);var choices=GraphSets[set];
        Segments(R(u,top+12,399,41),"plotSet",GraphTopics,set,n=>_graph=GraphSets[n][0]);
        float button=Math.Min(121,(bw-456)/choices.Length);
        for(int i=0;i<choices.Length;i++){
            int j=choices[i];
            Button(R(left+bw-13-button*(choices.Length-i),top+16,button-6,34),"graph"+j,Graphs[j],()=>_graph=j,_graph==j,sz:14);
        }
        var plot=R(u+64,top+96,bw-119,area-149);
        Txt(AxisUnits[_graph],u+2,top+71,13,Blue);
        var data=_replayed??_sim.Worlds.Select(g=>new ChartData(g,g.Orbit.Series,g.Orbit.Peri)).ToArray();
        var chart=data.FirstOrDefault(d=>d.World.Name==W.Name)?.World??data[0].World;
        bool matched=data.All(d=>d.World.SamePair(chart));
        Right(_graph switch{4=>"径向速度与相对距离",5=>"各轴独立归一化   ·   左键拖动旋转",6=>"按同序号近心事件比较",2 or 3 or 7 or 8 or 9=>"参与双向引力的天体合计",
            10 or 11=>"与 "+_sim.Worlds[0].Name+" 组比较   ·   仅取共同采样时刻",_=>matched?$"#{chart.PairTarget?.Id} 相对 #{chart.PairOrigin?.Id}   ·   惯性系":Multi?"各组观测对象不同":"请先添加两颗天体"},left+bw-24,top+71,12,Dim,300);
        if(_replayed!=null||_from.HasValue||_until.HasValue){
            string range=_replayed!=null?$"复算第 {_plottedSegment+1} 段   ·   返回全部时间":"已筛选区间   ·   返回全部时间";
            Button(R(left+bw*.5f-115,top+56,230,30),"clearInterval",range,ResetInterval,true,sz:12);
        }
        if(_graph==5)PhasePlot(plot,data);else Plot(plot,data);
        var y=top+area+14;float a=left+21,b=bw-42;
        Section(a,y+28,Multi?"同步测量":"轨道观测","compare",Sky);
        Txt("当前  "+Clock(W.Time,8)+(_sim.Now.Title.StartsWith("微扰对照")?"     /     "+_sim.Now.Title:""),a+126,y+28,13,Dim,b-343);
        int n=CommonIndex(),selected=SelectedPeri();
        string note=!SharedPair?"观测对象不同":!SharedOrbitStart?"观测起点不同":n<0?"等待近心事件":"共同近心 #"+selected;
        Button(R(a+b-205,y+11,205,33),"periPick",note,()=>{
            if(n<0){Notice(!SharedPair?"请在观测台选择共同对象并应用到全部组。":SharedOrbitStart?"当前没有可比较的近心事件。":"单组编辑会重置该组的近心序号。请从同一快照重新对照。");return;}
            Numeric("近心序号  ·  −1 自动跟随",_periNumber,v=>{
                if(v!=Math.Truncate(v))throw new ArgumentException("近心序号必须是整数。");
                _periNumber=(int)v;
            },-1,n);
        },icon:"target",sz:13);
        float[] loc=[.018f,.147f,.287f,.453f,.618f,.824f];
        string[] labels=["主宇宙","主要定律","|Δr| / L","|Δv| / (L/T)","近心时刻 / T","累计进动"];
        for(int j=0;j<loc.Length;j++)Txt(labels[j],a+b*loc[j],y+66,12,Dim);
        Stroke(a,y+84,a+b,y+84,Line);
        for(int i=0;i<_sim.Worlds.Length;i++){
            int index=i;var world=_sim.Worlds[i];
            var r=R(a,y+89+i*32,b,31);float yy=r.GetCenter().Y;
            var c=GroupColor(world);if(i==_sim.Active||Hover(r))Box(r,Highlight,6);
            Mono(world.Name,a+b*loc[0],yy,15,c);
            KeyLine(a+b*loc[0]+25,yy,35,c,GroupId(world));
            Txt(LawLabel(world.Law),a+b*loc[1],yy,14,Soft,b*.135f);
            Mono(Num(Difference(world,true),6),a+b*loc[2],yy,14,TextInk,133);
            Mono(Num(Difference(world,false),6),a+b*loc[3],yy,14,TextInk,133);
            var evt=PeriAt(world,selected);
            Mono(evt==null?"—":Num(evt.Time,10),a+b*loc[4],yy,14,TextInk,162);
            Txt(!SharedOrbitStart?"—":DriftText(world,selected),a+b*loc[5],yy,14,c,b*.17f);
            Hit(r,"main"+i,()=>ChooseWorld(index),ShortLaw(world.Law)+"   ·   "+PairLabel(world));
        }
        if(!Multi){
            Txt("用平行对照从同一时刻复制四组，可比较位置、速度和近心方向。",a+14,y+157,14,Soft,b-212);
            Button(R(a+b-156,y+140,150,35),"make4","分出四组",()=>Modal("compare"),icon:"compare");
        }
        Txt("Δr、Δv 与 "+_sim.Worlds[0].Name+" 组在同一时刻对比。"+(!SharedPair?"各组观测对象不同。点观测台 → 跟踪这对 → 所有组。":SharedOrbitStart?"累计进动按同序号近心点测量，初始近心点计作第 0 次。":"各组观测起点不同，近心序号不能直接对比。"),a,y+232,12,Dim,b);
        Stats(sx,top,sidebar,h);
    }
    private void Stats(float x,float y,float w,float h)
    {
        x+=19;w-=38;
        Section(x,y+30,"实验分析   /   "+W.Name,"chart",Blue);
        Symbol(R(x+w-31,y+13,33,34),"backAnalysis","close","回到宇宙",()=>Navigate(Multi?Page.Compare:Page.Universe));
        var o=W.Orbit;var m=W.Measure();
        string pair=PairLabel(W);
        Txt(pair,x,y+66,14,Soft,w-104);
        Button(R(x+w-96,y+50,96,31),"showPair","观测台",ShowPair,icon:"target",sz:13);
        var model=W.HasEnergy;
        Row(x,y+101,w,"步长 h",Clock(W.Dt,8),"studyStep",()=>Modal("precision"),ParameterHint("dt"));
        Row(x,y+132,w,model?"机械能 E":"功与守恒",model?Num(m.Energy,9):W.Orbit.Work!=null?"查看收支":"适用范围","budget",ShowBudget,"查看机械能、外场做功、阻力耗散和收支残差。",plain:!model);
        Row(x,y+163,w,"归一能量差",model?Num(o.RelativeError(m),5):"不适用","",ink:model?Blue:Gold,plain:!model);
        Row(x,y+194,w,"线动量变化 |ΔP|",Num((m.Momentum-o.Momentum0).Length,6),"");
        Row(x,y+225,w,"轨道角动量变化",Num((m.Angular-o.Angular0).Length,6),"",hint:"轨道角动量不含自转。碰撞记录另外核算自转与轨道角动量之和。");
        Stroke(x,y+248,x+w,y+248,Line);
        var el=W.Bodies.Count>=2?Elements.Kepler(W.PairOrigin!,W.PairTarget!,W.Law):null;
        Row(x,y+272,w,"瞬时偏心率",el==null?"不适用":Num(el.Value.E,8),"",plain:el==null);
        Row(x,y+304,w,"近心距离",Dist(o.LastTrough>0?o.LastTrough:el?.Peri??double.NaN),"");
        Row(x,y+336,w,"远心距离",Dist(o.LastPeak>0?o.LastPeak:el?.Apo??double.NaN),"");
        Row(x,y+368,w,"近心序号",o.Peri.Count>0?"# "+o.Peri[^1].N:o.Circular?"圆轨道":"—","",plain:true);
        var msg=_sim.Challenge!=null?_sim.Challenge.Status(W):
            !model?Conservation(W.Law,W.Tree):
            o.Circular?"圆轨道没有唯一的近心方向。":
            o.Escaped?"二体比能为正，天体正在远离。暂无后续近心事件。":
            Precision.Standard(_sim)?"标准二体基准。可一键推进 100 个径向周期，再核对独立积分结果。":
            "先做步长复核。只看能量误差，尚无法区分微小进动和积分误差。";
        TextBlock(msg,x,y+409,w,13,Gold,21,3);
        float t=y+h-151;
        Button(R(x,t,w,37),"precisionAnalysis","精度与收敛性复核",()=>Modal("precision"),true,"chart");
        if(Precision.Standard(_sim)){
            Button(R(x,t+47,w,37),"hundred","推进至第 100 次近心点",AdvanceHundred,icon:"clock");
        }else Button(R(x,t+47,w,37),"challenge","设计或查看挑战",()=>Modal("challenge"),icon:"target");
        Button(R(x,t+94,w,38),"exportCsv","区间复算与数据导出",()=>Modal("export"),icon:"download");
    }
    private bool InRange(double time)=>time>=(_from??double.NegativeInfinity)&&time<=(_until??double.PositiveInfinity);
    private void Plot(Rect2 r,ChartData[] seriesData)
    {
        double xmin=double.MaxValue,xmax=double.MinValue,ymin=double.MaxValue,ymax=double.MinValue;
        int count=0;
        var sets=new List<(World W,List<(double X,double Y)> Data)>();
        foreach(var trace in seriesData){
            var g=trace.World;
            var list=_plotBuffers[GroupId(g)];list.Clear();sets.Add((g,list));
            void Add(double x,double y){
                if(!double.IsFinite(x+y))return;
                xmin=Math.Min(xmin,x);xmax=Math.Max(xmax,x);ymin=Math.Min(ymin,y);ymax=Math.Max(ymax,y);
                list.Add((x,y));count++;
            }
            if(_graph is 2 or 7&&!g.HasEnergy||_graph==9&&g.SourceCount==0||
               g.Bodies.Count<2&&_graph is not (2 or 3 or 7 or 8 or 9))continue;
            if(_graph==6){
                if(seriesData.Any(d=>!d.World.SamePair(seriesData[0].World)||d.World.Orbit.StartTime!=seriesData[0].World.Orbit.StartTime))continue;
                foreach(var evt in trace.Peri)if(InRange(evt.Time))
                    Add(evt.N,evt.Angle*Precision.Degrees);
            }else if(_graph is 10 or 11){
                var baseline=seriesData[0];
                if(trace==baseline||!g.SamePair(baseline.World))continue;
                foreach(var pair in ComparisonSeries.Aligned(baseline.Samples,trace.Samples)){
                    if(InRange(pair.Time))Add(pair.Time,_graph==10?pair.Position:pair.Velocity);
                }
            }else{
                var series=trace.Samples;
                for(int i=0;i<series.Count;i++){
                    var s=series[i];
                    if(!InRange(s.Time))continue;
                    switch(_graph){
                        case 0:Add(s.Time,s.R.Length);break;
                        case 1:Add(s.Time,s.U.Length);break;
                        case 2:Add(s.Time,s.Error);break;
                        case 3:Add(s.Time,s.Angular);break;
                        case 4:if(s.R.L2>0)Add(s.R.Length,s.R.Unit().Dot(s.U));break;
                        case 7:Add(s.Time,s.Energy);break;
                        case 8:Add(s.Time,s.Momentum);break;
                        case 9:Add(s.Center.X,s.Center.Y);break;
                    }
                }
            }
        }
        if(count==0){
            Box(r,Sheet,10,Edge);
            Mid(_graph switch{
                2 or 7 when seriesData.All(s=>!s.World.HasEnergy)=>W.Orbit.Work!=null?"外力改变机械能，请点右侧「功与守恒」核对收支。":"当前模型没有可用的能量检验。",
                6 or 10 or 11 when Multi&&seriesData.Any(d=>!d.World.SamePair(seriesData[0].World))=>"观测对象不同。请在观测台将同一对天体应用到所有组。",
                6 when seriesData.Any(d=>d.World.Orbit.StartTime!=seriesData[0].World.Orbit.StartTime)=>"观测起点不同。请从同一快照建立对照，或选择编辑前的复算段。",
                9 when seriesData.All(d=>d.World.SourceCount==0)=>"没有参与双向引力的天体，无法确定质心。",
                10 or 11 when !Multi=>"按 C 创建平行对照，给初态施加微扰。",
                10 or 11=>"没有同时刻的两体记录。请在「区间复算」中生成同步采样。",
                _=>"这个区间还没有观测记录。"},r,15,Soft);
            return;
        }
        if(Math.Abs(ymax-ymin)<1e-15){double delta=Math.Max(1e-12,Math.Abs(ymin)*1e-3);ymin-=delta;ymax+=delta;}
        if(xmax==xmin)xmax=xmin+1;
        double pad=(ymax-ymin)*.09;ymin-=pad;ymax+=pad;
        if(_graph is 0 or 1 or 3 or 8 or 10 or 11)ymin=Math.Max(0,ymin);
        for(int i=0;i<=5;i++){
            float y=r.End.Y-r.Size.Y*i/5;
            Stroke(r.Position.X,y,r.End.X,y,Line);
            Right(Num(ymin+(ymax-ymin)*i/5,4),r.Position.X-9,y,11,Dim,69,_mono);
        }
        for(int i=0;i<=8;i++){
            float x=r.Position.X+r.Size.X*i/8;
            Stroke(x,r.Position.Y,x,r.End.Y,Line);
            Mid(Num(xmin+(xmax-xmin)*i/8,5),R(x-40,r.End.Y+6,80,18),11,Dim,_mono);
        }
        string title=_graph switch{4=>"r  /  L",6=>"近心序号",9=>"质心 X  /  L",_=>"模拟时间  /  T"};
        Mid(title,R(r.Position.X,r.End.Y+23,r.Size.X,22),12,Soft);
        bool hover=Hover(r);float best=36*36;int selected=-1,selectedPoint=-1;Vector2 pin=default;string data="";
        for(int j=0;j<sets.Count;j++){
            var (w,points)=sets[j];if(points.Count==0)continue;
            _vertices.Clear();Color col=GroupColor(w);bool main=w.Name==W.Name;
            for(int k=0;k<points.Count;k++){
                var (x,y)=points[k];
                var p=new Vector2(r.Position.X+(float)((x-xmin)/(xmax-xmin))*r.Size.X,r.End.Y-(float)((y-ymin)/(ymax-ymin))*r.Size.Y);
                _vertices.Add(p);
                if(hover){
                    float dist=(_mouse-p).LengthSquared();
                    if(dist<best){best=dist;selected=j;selectedPoint=k;pin=p;}
                }
            }
            if(_vertices.Count>=2)DrawPolyline(PlotVertices(),Alpha(col,main?.97f:.68f),main?2:1.4f,true);
            DrawCircle(_vertices[^1],main?4:3,col,true,-1,true);
            if(selected==j){
                var (x,y)=points[selectedPoint];
                data=w.Name+"   "+Num(x,6)+"    "+Num(y,7);
            }
        }
        if(selected!=-1){
            DrawCircle(pin,5,GroupColor(sets[selected].W),true,-1,true);
            var b=R(Math.Clamp(pin.X-110,r.Position.X,r.End.X-237),pin.Y-39,237,32);
            Box(b,Surface,8,Edge);Mid(data,b,13,TextInk,_mono);
        }
    }
    private Precision.Study? _report;
    private int _stopAt;
    private double _beforeSpeed;
    private bool _endedAtTarget;
    private void AdvanceHundred()
    {
        if(!Precision.Standard(_sim))throw new ArgumentException("只对标准二体场景执行百周期复算。");
        if(CommonIndex()>=100){_periNumber=100;Notice("各组均已越过第 100 次近心点。");return;}
        _alarm=null;
        if(_stopAt==0)_beforeSpeed=_sim.Speed;
        _stopAt=100;_sim.Speed=160;_pending=0;_paused=false;
        _rateClock=_now;_lastSim=W.Time;
    }
    private bool ReachedTarget()
    {
        if(_sim.Challenge is {Closed:true} c&&c.EndStep==W.Steps){
            Pause();CancelTarget();_changed=true;
            Notice(c.Status(W)+"   ·   F4 查看尝试与解法",6);return true;
        }
        if(_tutor&&_sim.Lab is {Ready:true} lab&&W.Steps==lab.Target&&_stopAt==0){Pause();return true;}
        if(CheckAlarm()||CheckPracticeEnd())return true;
        if(_stopAt==0)return false;
        foreach(var g in _sim.Worlds)if(g.Orbit.Peri.Count==0||g.Orbit.Peri[^1].N<_stopAt)return false;
        _periNumber=_stopAt;_stopAt=0;_sim.Speed=_beforeSpeed;_paused=true;_pending=0;_endedAtTarget=true;
        return true;
    }
    private void CancelTarget()
    {
        _alarm=null;
        if(_stopAt!=0){_sim.Speed=_beforeSpeed;_stopAt=0;}
    }
    private void UpdateDiagnostics()
    {
        if(_endedAtTarget){_endedAtTarget=false;Notice("四组均已完成 100 个径向周期。请在实验分析中查看累计进动。",6);}
    }
    private void ChangeDt(double h)
    {
        if(h<1e-15||h>=1e8)throw new ArgumentException("步长应在 1e-15 与 1e8 T 之间。");
        _sim.ChangeStep(h);CancelTarget();_report=null;ResetInterval();_changed=true;_dirty=true;_pending=0;
        if(_lesson==Lesson.Impact)LeaveLesson();
    }
    private void PrecisionDialog()
    {
        var (x,y,w)=Dialog("步长与精度",884,638,"双精度固定步长积分。改变时间倍率只影响每秒执行的步数，减小步长会增加计算量。");
        bool standard=Precision.Standard(_sim);
        Row(x,y+113,308,"步长  h  /  T",Num(W.Dt,12),"dt",()=>Numeric("积分步长 h  ·  T",W.Dt,ChangeDt,1e-15,1e7));
        Button(R(x+338,y+95,112,36),"halfStep","步长减半",()=>ChangeDt(W.Dt*.5));
        Button(R(x+462,y+95,112,36),"doubleStep","步长加倍",()=>ChangeDt(W.Dt*2));
        Button(R(x+w-206,y+95,206,36),"refine","执行三档步长复算",()=>{
            var initial=Timeline.Snapshot(standard?_sim.Now.Frames[0].Worlds:_sim.Worlds);
            Precision.Study? result=null;
            AsyncFile(standard?"正在独立复算四组百周期轨道…":"正在检查短时解的步长收敛性…",()=>result=Precision.Refine(initial,standard),()=>{_report=result;_modal="precision";});
        },primary:true);
        Stroke(x,y+156,x+w,y+156,Line);
        Txt(standard?"标准二体实验   /   100 次近心进动角（度）":"当前状态   /   短时段相对轨道复算（L）",x,y+188,17,TextInk,-1,HorizontalAlignment.Left,_bold);
        var study=_report;
        if(study!=null){
            string[] titles=study.Standard?["组","4h","2h","h","末两档差","收敛阶","参考解","绝对误差"]:["组","h","h / 2","h / 4","末两档矢量差","收敛阶"];
            float[] offsets=[0,59,175,293,410,530,610,735];
            for(int j=0;j<titles.Length;j++)Txt(titles[j],x+offsets[j],y+230,13,Dim);
            for(int i=0;i<study.Rows.Length;i++){
                var row=study.Rows[i];float t=y+268+i*39;
                string[] numbers=[row.Name,Num(row.Coarse,8),Num(row.Middle,8),Num(row.Fine,8),Num(row.Error,5),Num(row.Order,4),
                    Num(row.Reference??double.NaN,8),Num(Math.Abs(row.Fine-(row.Reference??double.NaN)),5)];
                for(int j=0;j<titles.Length;j++)
                    Mono(numbers[j],x+offsets[j],t,14,j==0?Groups[i]:j==7?row.Pass?Blue:Rose:Soft,113);
            }
            var ok=study.Standard&&study.Rows.All(d=>d.Pass);
            string result=study.Standard?(ok?"通过   ·   百周期信号高于本次积分误差。":"尚无法区分物理变化与计算误差，请减小步长。"):
                $"复算跨度 {Num(study.Duration)} T。列出终点相对距离和末两档位置矢量之差。";
            Txt(result,x,y+439,15,ok?Blue:Gold,w);
        }else{
            var a=R(x,y+222,w,182);
            Box(a,Sheet,12,Edge);
            Mid("复算在临时副本中进行，原实验保持不变。",a,16,Soft);
            Txt("尚无法区分物理变化与计算误差。",x,y+439,15,Gold,w);
        }
        TextBlock(standard?"独立参考解采用 SciPy DOP853 计算径向方程。参考误差与末两档差值均须低于 "+Num(Precision.Threshold,6)+"°，即 p = 2.001 与牛顿组角度差的 1%。另检验牛顿组虚假进动与收敛阶。":
            "自定义场景使用 h、h/2、h/4 在相同短时区间复算。结果只用于检查对步长的敏感程度，不能据此证明长期轨迹正确。",x,y+485,w,14,Soft,23,3);
        Button(R(x,y+567,170,40),"toStandard","打开标准二体实验",()=>{_libPlanar=W.Planar;NewScene("precession");},icon:"compare");
        Button(R(x+w-112,y+567,112,40),"endPrecision","完成",Dismiss,primary:true);
    }
}
