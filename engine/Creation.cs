using Aether.Physics;
using Godot;
namespace Aether;
public partial class Main
{
    private Body? _creating;
    private Body _draft=null!;
    private bool _newBody;
    private bool _snapCircle;
    private Vector2 _anchor;
    private string _previewNote="";
    private List<V>? _preview;
    private double _previewTime;
    private bool _pinned;
    private double _dragScale=.5;
    private bool _dropAll;
    private static readonly string[] Palette=["ffc072","ffe3ab","ff8a6f","e1b186","acb8d0","b794ff","4dacf4","77dede","a7edbe","ffffff"];
    private static readonly string[] Axes=["X","Y","Z"];
    private static V Component(V a,int i,double number)=>i switch{0=>a with{X=number},1=>a with{Y=number},_=>a with{Z=number}};
    private static double Component(V a,int i)=>i==0?a.X:i==1?a.Y:a.Z;
    private void AddDialog()
    {
        var (x,y,w)=Dialog("添加天体",816,590,"选一种天体，移动鼠标预览它的轨道。单击采用建议速度，拖动设置自己的初速度。");
        Kind[] order=[Kind.Star,Kind.Ocean,Kind.Gas,Kind.Rock,Kind.Ice,Kind.Moon,Kind.Asteroid,Kind.Comet,Kind.Probe];
        string[] hints=["作为引力中心","适合第一次绕行","带有可见行星环","体积小，表面坚硬","冷色条纹大气","在行星附近放置","组成小行星带","试试狭长的轨道","只受引力，无反作用"];
        for(int i=0;i<order.Length;i++){
            var kind=order[i];var b=Presets.NewBody(kind);
            var tw=(w+12)/3;var r=R(x+tw*(i%3),y+103+109*(i/3),tw-12,97);
            bool suggest=(W.Bodies.Count==0?Kind.Star:Kind.Ocean)==kind;
            Box(r,Hover(r)?Highlight:suggest?Highlight:Surface,14,suggest?Alpha(Blue,.32f):Edge);
            Disc(b,r.Position+new Vector2(39,48),18);
            Txt(KindName(kind),r.Position.X+76,r.Position.Y+33,16,TextInk,tw-100,HorizontalAlignment.Left,_bold);
            Txt(hints[i],r.Position.X+76,r.Position.Y+64,13,Soft,tw-94);
            if(suggest)Tag("推荐",r.End.X-60,r.Position.Y+32,Blue);
            Hit(r,"add"+(int)kind,()=>Place(kind),Mass(b.Mass)+"   ·   "+Dist(b.Radius));
        }
        Stroke(x,y+445,x+w,y+445,Line);
        Section(x,y+480,"一次添加一组","orbits",Lilac);
        Txt("生成伴星、卫星或小行星带，保留当前实验。",x,y+514,14,Soft,w-226);
        if(Multi)Switch(x,y+555,"dropAll","单颗放置时加入所有宇宙",_dropAll,()=>_dropAll=!_dropAll,269);
        Button(R(x+w-189,y+478,189,42),"composeHere","组合天体",OpenBuilder,true,"orbits");
    }
    private void Place(Kind kind)
    {
        if(_lesson==Lesson.Impact||_lesson==Lesson.Orbit&&
            (W.Bodies.Count>=2||kind!=(W.Bodies.Count==0?Kind.Star:Kind.Ocean)))LeaveLesson();
        Dismiss(false);Pause();_page=Multi?Page.Compare:Page.Universe;_foldRight=false;
        var b=Presets.NewBody(kind);
        b.Name+=" "+W.NextId;
        _creating=b;_pinned=false;_placementMore=false;
        _snapCircle=W.Bodies.Count>0&&kind!=Kind.Star;
        _dragScale=Math.Max(1e-9,Span*.12);
        b.R=_q.WorldPoint(_q.Focus+_q.Right*(W.First==null?0:Span*.235)).Flat();
        Suggest();Predict();_dirty=true;
    }
    private void CancelPlacement()
    {
        _creating=null;_preview=null;_previewNote="";_pinned=false;_drag="";
    }
    private void BeginPlacement()
    {
        if(_pinned){Notice("预览已锁定。请确认放置，或先解锁再移动。");return;}
        _pinned=false;_anchor=_mouse;
        MovePlacement();
        if(_previewNote.StartsWith("当前镜头"))return;
        _drag="place";
    }
    private void MovePlacement()
    {
        if(_creating is not { } b||_pinned||_modal!="")return;
        if(_drag!="place"&&UnderMouse()!=null)return;
        if(!_q.PlaneHit(_mouse,b.R.Z,out var at)){
            _previewNote="当前镜头与放置平面不相交，请切换到俯视。";_preview=null;return;
        }
        if(_drag=="place"&&_mouse.DistanceTo(_anchor)>5){
            var v=(at-b.R)/_dragScale;
            b.U=v with{Z=b.U.Z};
        }else{
            if(_drag!="place")b.R=at with{Z=b.R.Z};
            Suggest();
        }
        Predict();
    }
    private void Suggest()
    {
        if(_creating is not { } b)return;
        b.U=new(0,0,W.Planar?0:b.U.Z);
        if(!_snapCircle)return;
        var source=W.Bodies.Where(z=>z.Mode==Gravity.Mutual).OrderByDescending(z=>z.Mass).FirstOrDefault();
        if(source==null)return;
        V gap=b.R-source.R;
        if(gap.Length<=b.Radius+source.Radius)return;
        V tangent=V.K.Cross(gap).Unit(V.I);
        try{
            var temp=new World{Law=W.Law.Copy(),Time=W.Time,NextId=W.NextId};
            temp.Add(source.Copy());temp.Add(b.Copy());
            var relative=temp.PairAcceleration(1,0)-temp.PairAcceleration(0,1);
            double speed=Math.Sqrt(Math.Max(0,-relative.Dot(gap)));
            if(!double.IsFinite(speed))return;
            b.U=source.U.Flat()+speed*tangent+new V(0,0,b.U.Z);
        }catch(ArithmeticException){}catch(SimulationFault){}
    }
    private void Predict()
    {
        if(_creating is not { } b)return;
        _previewNote="";_previewTime=0;_preview=null;
        if(W.Bodies.Count>256){_previewNote="超过 256 颗天体时关闭即时预演。";return;}
        var world=W.Copy(false);
        _preview=[b.R];
        try{
            var added=world.Add(b.Copy());
            if(world.Bodies.Count==1&&added.U==default)return;
            if(world.Bodies.Any(z=>z.Id!=added.Id&&(z.R-added.R).Length<=z.Radius+added.Radius&&z.Mode==Gravity.Mutual&&added.Mode==Gravity.Mutual)){
                _previewNote="放置位置与已有天体重叠。";return;
            }
            int steps=Math.Clamp(18000/Math.Max(2,world.Bodies.Count*world.SourceCount),50,8200);
            int n=Math.Min(steps,(int)Math.Clamp(10/world.Dt,1,steps));
            int every=Math.Max(1,n/340);
            var com=world.Measure(false);
            var pole=world.Orbit.Normal;
            world.Orbit=new();
            for(int k=1;k<=n;k++){
                world.Step(false);_previewTime+=world.Dt;
                if(k==1||k%every==0||k==n){
                    if(world.Bodies.Find(q=>q.Id==added.Id) is not { } current){_previewNote="预演中发生了合并或破碎。";break;}
                    V p=current.R;
                    if(View.Frame==0)p-=world.Measure(false).Center-com.Center;
                    else if(_q.RefIndex>=0&&world.Bodies.Count>_q.RefIndex){
                        var reference=world.Bodies[_q.RefIndex];
                        if(_q.Frame==3&&world.Bodies.Count>=2){
                            var frame=ReferenceFrame.CoRotating(reference.R,reference.U,world.PairTarget!.R,world.PairTarget!.U,pole);
                            if(frame.Kind!=3){_previewNote="预演中的共转轴无法确定。";break;}
                            p=_q.WorldPoint(frame.Point(p));
                        }else p=p-reference.R+_q.Origin;
                    }
                    _preview.Add(p);
                }
            }
        }catch(Exception ex){_previewNote="预演停止   "+ex.Message;}
    }
    private void CommitPlacement()
    {
        if(_creating is not { } b)return;
        if(_previewNote.StartsWith("当前镜头")||_previewNote.Contains("放置位置与")){Notice(_previewNote);return;}
        if(W.Bodies.Any(z=>z.Mode==Gravity.Mutual&&b.Mode==Gravity.Mutual&&(z.R-b.R).Length<=z.Radius+b.Radius)){
            Notice("放置位置与已有实体重叠，请重新选择位置。");return;
        }
        int id=W.NextId;
        V centerBefore=W.Measure(false).Center;
        Change(world=>world.Add(b.Copy()),"加入 "+b.Name,Multi&&_dropAll);
        if(View.Frame==0&&View.Follow<0){
            var shift=centerBefore-W.Measure(false).Center;
            View.Center+=shift;View.PlaneCenter+=shift;
        }
        CancelPlacement();Pause();SelectBody(id,true);
        if(_lesson!=Lesson.None){_toast="";return;}
        Notice(W.Bodies.Count==1?"已加入第一颗天体。按 B 再加入一颗行星。":"已加入 "+b.Name+"    空格开始运行",4);
    }
    private void PlacementOverlay()
    {
        if(_creating is not { } b||!_q.Project(b.R,out var a,out var k))return;
        var color=b.Ink();
        if(_preview!=null){
            Vector2 prev=default;bool last=false;
            for(int i=0;i<_preview.Count;i++){
                bool ok=_q.Project(_preview[i],out var xy,out _);
                if(ok&&last&&i%5!=0)DrawLine(prev,xy,Alpha(LightBlue,1f-.65f*i/_preview.Count),1.7f,true);
                last=ok;prev=xy;
            }
        }
        float radius=Math.Clamp((float)(k*b.Radius*(View.TrueSize?1:b.Size*View.BodyScale)),5,68);
        DrawCircle(a,radius,Alpha(color,.28f),true,-1,true);
        DrawCircle(a,radius,color,false,1.6f,true);
        if(_q.Project(b.R+b.U*_dragScale,out var tip,out _)){
            Arrow(a,tip,LightGold,2);
            float r=Math.Clamp(tip.X+12,263,RightX-149),s=Math.Clamp(tip.Y-29,147,_height-220);
            var box=R(r,s,139,29);
            Box(box,Panel,7,Edge);Mid(Vel(b.U.Length),box,13,Gold,_mono);
        }
    }
    private void PlacementHud()
    {
        var rect=R(CX-288,_height-191,576,46);
        Card(rect,12);
        Mid(W.Planar?"单击放置    ·    拖动设置初速度    ·    Enter 确认    ·    Esc 取消":"单击放置    ·    拖动设置初速度    ·    拖动时滚轮调垂直速度    ·    Esc 取消",rect,14,TextInk);
    }
    private void PlacementPanel(float x,float y,float w)
    {
        if(_creating is not { } b)return;
        Card(R(x,y,w,_placementMore?558:397));x+=18;w-=36;
        Section(x,y+31,"放置"+KindName(b.Kind),"plus",Blue);
        Symbol(R(x+w-28,y+13,32,32),"stopCreate","close","取消放置",CancelPlacement);
        Stroke(x,y+58,x+w,y+58,Line);
        Switch(x,y+87,"circle","建议圆轨道速度",_snapCircle,()=>{_snapCircle=!_snapCircle;Suggest();Predict();},w);
        Row(x,y+128,w,"速度大小",Vel(b.U.Length),"");
        Row(x,y+165,w,"预览时长",Clock(_previewTime),"");
        var note=_previewNote!=""?_previewNote:W.Bodies.Count==0?
            "第一颗恒星可以静止。单击画面中央放置，之后再添加行星。":
            (!W.Law.Standard||W.Law.SignedPairs)?"建议值只估算当前的两体径向力。外力和时变作用可能无法维持圆轨道，请看虚线预演。":
            "虚线显示按当前定律预演的轨迹。圆速度由最重的双向引力天体估算。";
        TextBlock(note,x,y+208,w,14,_previewNote==""?Soft:Gold,22,3);
        MoreSettings(x,y+293,w,"放置平面、锁定与箭头","placementMore",_placementMore,()=>_placementMore=!_placementMore);
        if(_placementMore){
            Switch(x,y+335,"pin","锁定预览位置",_pinned,()=>_pinned=!_pinned,w);
            Row(x,y+373,w,"放置平面 z",Dist(b.R.Z),"height",W.Planar?null:()=>Numeric("放置平面  z  ·  "+Units.Distance,b.R.Z*Units.DistanceFactor,v=>{b.R=b.R with{Z=v/Units.DistanceFactor};Suggest();Predict();},help:ParameterHint("height")));
            Row(x,y+410,w,"垂直速度",Vel(b.U.Z),"vertical",W.Planar?null:()=>Numeric("垂直速度  ·  "+Units.Speed,b.U.Z*Units.SpeedFactor,v=>{b.U=b.U with{Z=v/Units.SpeedFactor};Predict();},help:ParameterHint("vertical")));
            Row(x,y+447,w,"箭头对应时长",Clock(_dragScale),"dragScale",()=>Numeric("箭头对应时长  ·  "+Units.Time,_dragScale*Units.TimeFactor,v=>_dragScale=v/Units.TimeFactor,1e-18,1e24,ParameterHint("dragScale")));
            y+=161;
        }
        Button(R(x,y+338,w*.46f,39),"exactBody","精确设置",()=>BodyEditor(b,true,1),icon:"edit");
        Button(R(x+w*.5f,y+338,w*.5f,39),"placeNow","确认放置",CommitPlacement,primary:true);
    }
}
