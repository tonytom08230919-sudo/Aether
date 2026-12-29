using Aether.Physics;
using Godot;

namespace Aether;

public partial class Main
{
    // Render-only approximation bounded in physical screen pixels. Accept
    // a chord only when every intermediate vertex lies within the tolerance
    // of the finite segment. Cursor picks and export retain all samples.
    private ReadOnlySpan<Vector2> PlotVertices()
    {
        var points=System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_vertices);
        if(points.Length<160)return points;
        float tolerance=.38f/_ui;
        int written=1;
        for(int start=0;start<points.Length-1;){
            var a=points[start];int stop=start+1;
            for(int length=2;length<=512&&start+length<points.Length;length*=2){
                var d=points[start+length]-a;
                float d2=d.LengthSquared(),limit=tolerance*tolerance;
                bool accept=true;
                for(int j=start+1;j<start+length;j++){
                    var p=points[j]-a;
                    float along=d.Dot(p);
                    if(along<=0? p.LengthSquared()<=limit :
                       along>=d2? (p-d).LengthSquared()<=limit :
                       Math.Abs(d.Cross(p))<=MathF.Sqrt(d2*limit))continue;
                    accept=false;break;
                }
                if(!accept)break;
                stop=start+length;
            }
            points[written++]=points[stop];start=stop;
        }
        return points[..written];
    }

    private void PhasePlot(Rect2 plot,ChartData[] traces)
    {
        var r=R(plot.Position.X-58,plot.Position.Y-4,plot.Size.X+72,plot.Size.Y+38);
        Hit(r,"phaseSpace",()=>_drag="chart","拖动旋转   ·   悬停读取原始坐标");
        Box(r,Sheet,10,Edge);
        var min=new V(double.PositiveInfinity,double.PositiveInfinity,double.PositiveInfinity);
        var max=-min;
        Sample? current=null;string group="";
        foreach(var trace in traces){
            if(trace.World.Bodies.Count<2)continue;
            foreach(var s in trace.Samples){
                if(!InRange(s.Time))continue;
                min=new(Math.Min(s.R.X,min.X),Math.Min(s.R.Y,min.Y),Math.Min(s.U.X,min.Z));
                max=new(Math.Max(s.R.X,max.X),Math.Max(s.R.Y,max.Y),Math.Max(s.U.X,max.Z));
                if(trace.World.Name==W.Name||current==null){current=s;group=trace.World.Name;}
            }
        }
        if(current==null){Mid("这个区间还没有两体观测记录。",r,15,Soft);return;}
        float pane=Math.Min(287,r.Size.X*.31f);
        float sep=r.End.X-pane;
        Stroke(sep,r.Position.Y+18,sep,r.End.Y-18,Line);
        var center=new Vector2((r.Position.X+sep)*.5f,r.GetCenter().Y);
        var (sin,cos)=Math.SinCos(_chartAngle);
        var (st,ct)=Math.SinCos(_chartTilt);
        var right=new V(cos,sin,0);
        var up=new V(-sin*st,cos*st,ct);
        static double Extent(V a)=>Math.Abs(a.X)+Math.Abs(a.Y)+Math.Abs(a.Z);
        float scale=(float)Math.Min((sep-r.Position.X-76)/Extent(right),(r.Size.Y-54)/Extent(up))*.5f;
        Vector2 Project(V a)=>center+new Vector2((float)right.Dot(a),-(float)up.Dot(a))*scale;
        var corner=new V(-1,-1,-1);
        V[] axes=[V.I,V.J,V.K];
        Color[] colors=[Sky,Blue,Gold];
        string[] labels=["x","y","vₓ"];
        for(int j=0;j<3;j++){
            var axis=axes[j];var next=axes[(j+1)%3];var third=axes[(j+2)%3];
            for(int k=1;k<=8;k++){
                var p=corner+next*(k*.25);
                DrawLine(Project(p),Project(p+axis*2),k==8?Edge:Alpha(Dim,.12f),1,true);
                var other=corner+axis*(k*.25);
                DrawLine(Project(other),Project(other+next*2),k==8?Edge:Alpha(Dim,.12f),1,true);
            }
            var far=corner+(next+third)*2;
            DrawLine(Project(far),Project(far+axis*2),Alpha(Dim,.24f),1,true);
            var end=Project(corner+axis*2);
            DrawLine(Project(corner),end,Alpha(colors[j],.8f),1.4f,true);
            var label=end+(end-center).Normalized()*14;
            Mid(labels[j],R(label.X-14,label.Y-9,28,18),13,colors[j]);
        }
        static double Norm(double n,double lo,double hi)=>hi==lo?0:2*((n-lo)/(hi-lo)) - 1;
        V Unit(Sample s)=>new(Norm(s.R.X,min.X,max.X),Norm(s.R.Y,min.Y,max.Y),Norm(s.U.X,min.Z,max.Z));
        bool hover=Hover(r)&&_mouse.X<sep;
        float best=22*22;Vector2 pin=default;
        _vertices.Clear();
        foreach(var trace in traces.OrderBy(q=>q.World.Name==W.Name)){
            if(trace.World.Bodies.Count<2)continue;
            _vertices.Clear();
            Color color=GroupColor(trace.World);
            bool main=trace.World.Name==W.Name;
            foreach(var s in trace.Samples){
                if(!InRange(s.Time))continue;
                var p=Project(Unit(s));
                if(hover&&(_mouse-p).LengthSquared()<best){
                    best=(_mouse-p).LengthSquared();pin=p;current=s;group=trace.World.Name;
                }
                _vertices.Add(p);
            }
            if(_vertices.Count>=2){
                var pts=PlotVertices();
                if(main)DrawPolyline(pts,Alpha(color,.14f),6,false);
                DrawPolyline(pts,Alpha(color,main?1:.72f),main?2:1.3f,true);
            }
            if(_vertices.Count>0)DrawCircle(_vertices[^1],main?4:3,color,true,-1,true);
        }
        if(best<22*22){
            var v=Unit(current);
            DrawDashedLine(pin,Project(v with{Z=-1}),Soft,1,4);
            DrawCircle(pin,7,TextInk,false,1.5f,true);DrawCircle(pin,3,TextInk,true,-1,true);
        }
        float x=sep+23,width=pane-46,y=r.GetCenter().Y-100;
        Txt(group+"  组    /    "+(best<22*22?"选中采样":"末次采样"),x,y+9,14,Groups[group[0]-'A']);
        Mono("t = "+Num(current.Time,9)+" T",x,y+34,13,Soft);
        V value=new(current.R.X,current.R.Y,current.U.X);
        for(int j=0;j<3;j++){
            float top=y+72+j*52;
            Txt(labels[j]+(j==2?"  /  (L/T)":"  /  L"),x,top,14,colors[j]);
            Right(Num(Component(value,j),8),x+width,top,14,TextInk,width-78,_mono);
            Mono(Num(Component(min,j),5)+"  …  "+Num(Component(max,j),5),x,top+20,11,Dim,width);
        }
    }
}
