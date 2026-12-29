using Godot;
using Aether.Physics;
namespace Aether;

public partial class Main
{
    private readonly List<(double Time,V A,V B)> _matches=[];
    private int _matchIndex,_matchAxis,_otherLine;
    private void OverlayAttempt(Timeline other)
    {
        var trial=_sim.Challenge!;
        if(trial.Origin==null||trial.Series!=other.Trial?.Series)return;
        int id=trial.Origin.Bodies[1].Id;
        // Join by the actual simulation time. No endpoint extrapolation and
        // no interpolation across an edit, an impact, or a decimation gap.
        var a=W.Tracks.Find(t=>t.BodyId==id)?.Points;
        var b=other.Worlds[0].Tracks.Find(t=>t.BodyId==id)?.Points;
        _matches.Clear();
        if(a!=null&&b!=null){
            for(int i=0,j=0;i<a.Count&&j<b.Count;){
                if(a[i].Time<b[j].Time){i++;continue;}
                if(a[i].Time>b[j].Time){j++;continue;}
                _matches.Add((a[i].Time,a[i].Position,b[j].Position));
                i++;j++;
            }
        }
        if(_matches.Count<2){Notice("两条轨迹没有足够的共同采样。让两个分支都运行一段，再试一次。",5);return;}
        _matchIndex=_matches.Count-1;_matchAxis=0;_otherLine=other.Line;Modal("trialPaths");
    }
    private void TrialPaths()
    {
        var c=_sim.Challenge!;
        var (x,y,w)=Dialog("两次尝试的轨迹",996,708,"只取两边留存的相同时刻。图中为惯性系等比例投影，右侧距离按三维坐标计算。拖动下方时间轴可逐点比较。");
        var area=R(x,y+99,607,459);
        Box(area,Sheet,14,Edge);
        (double x,double y) Plane(V p)=>_matchAxis switch{1=>(p.X,p.Z),2=>(p.Y,p.Z),_=>(p.X,p.Y)};
        var first=Plane(_matches[0].A);
        double xmin=first.x,xmax=xmin,ymin=first.y,ymax=ymin;
        void Include(V p,double r=0){
            var (u,v)=Plane(p);
            xmin=Math.Min(xmin,u-r);xmax=Math.Max(xmax,u+r);ymin=Math.Min(ymin,v-r);ymax=Math.Max(ymax,v+r);
        }
        if(c.Type==4)Include(c.Center,c.Tolerance);
        foreach(var p in _matches){Include(p.A);Include(p.B);}
        double k=Math.Min((area.Size.X-72)/Math.Max(xmax-xmin,1e-24),(area.Size.Y-72)/Math.Max(ymax-ymin,1e-24));
        Vector2 ScreenPoint(V p){
            var (u,v)=Plane(p);
            return area.GetCenter()+new Vector2((float)((u-(xmin+xmax)*.5)*k),(float)(((ymin+ymax)*.5-v)*k));
        }
        for(int i=1;i<8;i++){
            float a=x+i*area.Size.X/8,b=area.Position.Y+i*area.Size.Y/8;
            Stroke(a,area.Position.Y+10,a,area.End.Y-10,Alpha(Edge,.55f));
            Stroke(x+10,b,area.End.X-10,b,Alpha(Edge,.55f));
        }
        if(c.Type==4){
            float r=(float)(k*c.Tolerance);var center=ScreenPoint(c.Center);
            DrawCircle(center,r,Alpha(Gold,.22f),true,-1,true);
            DrawArc(center,r,0,Mathf.Tau,80,Gold,1.8f,true);
        }
        var current=_matches[_matchIndex];
        var pa=ScreenPoint(current.A);var pb=ScreenPoint(current.B);
        int stride=Math.Max(1,_matches.Count/6000);
        void PathLine(bool first,Color tint){
            var prev=ScreenPoint(first?_matches[0].A:_matches[0].B);
            for(int i=stride;i<_matches.Count+stride;i+=stride){
                int j=Math.Min(_matches.Count-1,i);
                var p=ScreenPoint(first?_matches[j].A:_matches[j].B);
                if(prev.DistanceSquaredTo(p)>.0001f)DrawLine(prev,p,Alpha(tint,j<=_matchIndex?.94f:.28f),2,true);
                prev=p;
            }
        }
        PathLine(false,Lilac);PathLine(true,Blue);
        if(pa.DistanceSquaredTo(pb)>.05f)DrawDashedLine(pa,pb,TextInk,1,5);
        DrawCircle(pb,5,Lilac,true,-1,true);DrawCircle(pa,5,Blue,true,-1,true);
        float rx=x+630,rw=w-630;
        Segments(R(rx,y+99,rw,42),"axisView",["XY","XZ","YZ"],_matchAxis,n=>_matchAxis=n);
        Txt("时刻   "+Num(current.Time,8)+" T",rx,y+184,19,TextInk,rw,HorizontalAlignment.Left,_bold);
        void Reading(float top,int line,Color tint,V p){
            DrawCircle(new(rx+5,top),4,tint,true,-1,true);
            Txt("分支 #"+line,rx+20,top,15,tint);
            Txt(p.Format("G5")+"  L",rx,top+35,14,TextInk,rw,HorizontalAlignment.Left,_mono);
            if(c.Type==4)Txt("距球心   "+Num((p-c.Center).Length,7)+" L",rx,top+68,14,Soft,rw);
        }
        Reading(y+233,_sim.Now.Line,Blue,current.A);Reading(y+356,_otherLine,Lilac,current.B);
        Stroke(rx,y+468,x+w,y+468,Line);
        Txt("两位置相距",rx,y+499,14,Soft);
        Txt(Num((current.A-current.B).Length,8)+" L",rx,y+535,21,TextInk,rw,HorizontalAlignment.Left,_mono);
        Slider(R(x+8,y+578,w-16,31),"pathTime",_matchIndex,0,_matches.Count-1,u=>_matchIndex=(int)Math.Round(u*(_matches.Count-1)),Blue);
        Txt($"共同采样   {_matchIndex+1} / {_matches.Count}    ·    "+Num(_matches[0].Time,6)+" 至 "+Num(_matches[^1].Time,6)+" T",x,y+649,14,Soft,w-344);
        Button(R(x+w-323,y+629,149,42),"restoreSample","在此刻回溯",()=>{
            if(current.Time<History.Frames[0].Time){Notice("该采样早于最早保留的回溯点。");return;}
            SeekTime(current.Time);
        },icon:"history",hint:"在本条时间线上回放，两个原始方案均保留。");
        Button(R(x+w-157,y+629,157,42),"backToAttempts","返回比较",Dismiss,primary:true);
    }
}
