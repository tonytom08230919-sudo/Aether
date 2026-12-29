using Aether.Physics;
using Godot;
namespace Aether;
public partial class Main
{
    private static int GroupId(World g)=>Math.Clamp(g.Name[0]-'A',0,3);
    private static Color GroupColor(World g)=>Groups[GroupId(g)];
    private readonly List<Vector2> _vertices=new(4096);
    private readonly List<Color> _tints=new(4096);
    private readonly List<(Vector2 C,float Radius)> _discs=[];
    private static readonly Vector2[] UnitRing=Enumerable.Range(0,361)
        .Select(i=>new Vector2(Mathf.Cos(i*Mathf.Tau/360),Mathf.Sin(i*Mathf.Tau/360))).ToArray();
    private void KeyLine(float x,float y,float length,Color col,int style)
    {
        float segment=style switch{0=>length,1=>8,2=>2,_=>11};
        for(int i=0;i<length;){
            float stop=Math.Min(length,i+segment);
            Stroke(x+i,y,x+stop,y,col,1.8f);
            if(style==3&&i+15<length)Stroke(x+i+14,y,x+i+15.5f,y,col,1.8f);
            i+=(int)(style==3?19:segment+4);
        }
    }
    private void SceneInk()
    {
        if(_page==Page.Analysis&&!_hide)return;
        _discs.Clear();
        if(!View.MathMode)foreach(var p in _cosmos.Projected)
            if(p.Radius>3&&_discs.Count<16)_discs.Add((p.Point,p.Radius));
        bool instruments=!_hide&&_page!=Page.Studio;
        if(instruments&&View.ShowGrid||_creating!=null)Grid();
        if(instruments&&View.ShowPrediction&&!_discs.Any(s=>s.Radius>_height*.135f))Guides();
        if(View.ShowTracks&&View.TrackWidth>.01&&View.TrackAlpha>.001){
            if(View.ShowImpacts&&instruments&&!Multi&&_creating==null)EncounterInk();
            for(int j=0;j<_sim.Worlds.Length;j++){
                int i=(j+_sim.Active+1)%_sim.Worlds.Length;
                if(!View.Visible[i])continue;
                if(!UseRibbons)Tails(_sim.Worlds[i],i==_sim.Active);
            }
        }
        if(View.ShowPeri&&instruments&&W.Bodies.Count>=2&&_creating==null)Apses();
        if(!_cosmos.Crowded)foreach(var p in _cosmos.Projected){
            if(!View.MathMode&&p.Radius>=1.55f)continue;
            var tint=p.Body.Ink();float rad=View.MathMode?Math.Clamp(p.Radius*.26f,2.5f,11f):Math.Max(p.Radius,1.2f);
            if(View.Art.Enabled&&!View.MathMode){
                float particle=p.Body.Mode==Gravity.Passive?(float)View.Art.ParticleLight:1;
                if(particle==0)continue;
                float light=(float)View.Art.Light*Math.Max(1,particle);
                tint=new Color(tint.R*light,tint.G*light,tint.B*light,tint.A*Math.Min(1,particle));
            }
            if(p.Body.Mode==Gravity.Passive&&p.Radius<1)rad=1;
            if(rad>=2.5f)DrawCircle(p.Point,rad+3,Alpha(tint,.16f*tint.A),true,-1,true);
            DrawCircle(p.Point,rad,tint,true,-1,true);
        }
        if(instruments){
            if(View.ShowGeometry)PairGeometry();
            if(View.ShowVectors)Vectors();
            if(View.ShowLabels)Labels();
            if(_creating!=null)PlacementOverlay();
        }
    }
    private bool Occluded(Vector2 p){
        foreach(var d in _discs)if((p-d.C).LengthSquared()<d.Radius*d.Radius)return true;
        return false;
    }
    // The centre acceleration is constant between events for undamped
    // reciprocal pairs, even when the drives apply to different bodies.
    private static V CenterDrive(World world)
    {
        if(world.Law.Extras.Length==0)return world.Law.Field;
        V sum=default;double mass=0;
        foreach(var b in world.Bodies)if(b.Mode==Gravity.Mutual){
            mass+=b.Mass;sum+=b.Mass*world.Law.Extra(b.Id);
        }
        return mass>0?world.Law.Field+sum/mass:default;
    }
    private void EncounterInk()
    {
        if(_q.Frame is not (0 or 5)||_sim.Now.BeforeImpacts.LastOrDefault() is not {Paths:{} paths} checkpoint)return;
        var hit=W.Events.LastOrDefault(s=>s.Impact!=null&&s.Before==checkpoint.Time);
        if(hit?.Impact is not {} result||W.Time-hit.Time>View.TrailTime&&View.TrailTime>0)return;
        var prior=checkpoint.Worlds[_sim.Active];
        if(_q.Frame==0&&(prior.Tree||prior.Law.Drag!=0))return;
        var totals=prior.Measure(false);var push=CenterDrive(prior);
        V Local(V p,double t){
            if(_q.Frame==5)return p;
            double dt=t-prior.Time;
            return p-(totals.Center+totals.Drift*dt+push*(dt*dt*.5));
        }
        foreach(var trail in paths){
            if(trail.Group!=W.Name||trail.Id!=hit.A&&trail.Id!=hit.B)continue;
            var tint=Mix(new Color(trail.Color),Starlight,.22f);
            Vector2 previous=default;bool seen=false;float distance=0;
            foreach(var sample in trail.Samples){
                if(View.TrailTime>0&&W.Time-sample.Time>View.TrailTime)continue;
                if(!_q.LocalProject(Local(sample.Position,sample.Time),out var pt,out _)||Occluded(pt)){seen=false;continue;}
                if(seen){
                    distance+=pt.DistanceTo(previous);
                    if(distance%10f<6.7f)DrawLine(previous,pt,Alpha(tint,(float)(.70*View.TrackAlpha)),1.7f,true);
                }
                previous=pt;seen=true;
            }
        }
        if(!_q.LocalProject(Local(result.Center,hit.Time),out var p,out _)||Occluded(p))return;
        DrawCircle(p,12,Alpha(LightGold,.13f),true,-1,true);
        DrawCircle(p,7,Alpha(LightGold,.8f),false,1.3f,true);
        DrawCircle(p,2.5f,LightGold,true,-1,true);
        Hit(R(p.X-12,p.Y-12,24,24),"impactMarker",()=>ShowEvent(hit),
            EventLabel(hit)+"   "+Clock(hit.Time)+"   ·   虚线表示接触前的路径");
    }
    private void LocalLine(V a,V b,Color col,float width=1)
    {
        if(_q.LocalProject(a,out var s,out _)&&_q.LocalProject(b,out var t,out _))DrawLine(s,t,col,width,true);
    }
    private void Grid()
    {
        double unit=Math.Pow(10,Math.Round(Math.Log10(_q.Span*.12)));
        if(unit>_q.Span*.22)unit*=.5;
        if(unit<_q.Span*.07)unit*=2;
        // Normal grid follows the selected basis. Placement instead displays
        // the actual inertial working plane used by PlaneHit.
        double z=_creating?.R.Z??0;
        var f=_creating==null?_q.Focus:_q.WorldPoint(_q.Focus);
        V GridPoint(double a,double b)=>_creating==null?new(a,b,z):_q.FramePoint(new(a,b,z));
        var x=Math.Round(f.X/unit)*unit;var y=Math.Round(f.Y/unit)*unit;
        for(int i=-16;i<=16;i++){
            var tint=i%5==0?new Color("95bcd330"):new Color("95bcd314");
            double u=x+i*unit,v=y+i*unit;
            LocalLine(GridPoint(u,y-unit*16),GridPoint(u,y+unit*16),Math.Abs(u)<1e-9*unit?Alpha(LightBlue,.45f):tint);
            LocalLine(GridPoint(x-unit*16,v),GridPoint(x+unit*16,v),Math.Abs(v)<1e-9*unit?Alpha(LightRed,.45f):tint);
        }
        if(W.Measure(false) is {Mass:>0} totals&&_q.Project(totals.Center,out var mid,out _)){
            DrawCircle(mid,7,LightGold,false,1,true);DrawLine(mid+new Vector2(-11,0),mid+new Vector2(11,0),LightGold,1,true);
            DrawLine(mid+new Vector2(0,-11),mid+new Vector2(0,11),LightGold,1,true);
        }
    }
    private void Guides()
    {
        if(W.PairOrigin is not { } focus||W.Bodies.Count<2||View.Frame==3||!View.Visible[_sim.Active])return;
        if(_q.Frame==4)focus=W.Bodies.Find(b=>b.Id==View.ReferenceId)??focus;
        if(W.Watch==null&&_sim.Scenario is "eight" or "triangle" or "chaos")return;
        for(int k=W.Watch==null?0:W.TargetIndex;k<(W.Watch==null?Math.Min(17,W.Bodies.Count):W.TargetIndex+1);k++){
            var b=W.Bodies[k];
            if(b==focus)continue;
            if(b.Mode==Gravity.Passive&&b.Id!=View.Selected&&W.Watch==null)continue;
            if(Elements.Kepler(focus,b,W.Law) is not { } el||el.E>=.9999||!double.IsFinite(el.A)||el.A<=0)continue;
            V r=b.R-focus.R,u=b.U-focus.U;
            var i=el.E>1e-8?el.Eccentricity.Unit():r.Unit();
            var j=r.Cross(u).Unit().Cross(i);
            double scale=1;V center=focus.R;
            if(View.Frame==0&&b.Mode==Gravity.Mutual&&focus.Mode==Gravity.Mutual){
                scale=focus.Mass/(focus.Mass+b.Mass);center+=r*(1-scale);
            }
            if(View.Frame==2&&k==1){scale=-1;center=b.R;}
            var c=Multi?TrailInk(W):Mix(b.Ink(),new Color("c1dbf3"),.42f);
            bool selected=b.Id==View.Selected;
            var a=i*(el.A*scale);var d=j*(el.A*scale*Math.Sqrt(1-el.E*el.E));var baseP=center-el.E*a;
            Vector2 prev=default;bool before=false;
            _vertices.Clear();
            for(int m=0;m<UnitRing.Length;m++){
                var p=UnitRing[m];var raw=baseP+a*p.X+d*p.Y;
                bool ok=_q.Project(raw,out var xy,out _)&&!Occluded(xy);
                if(ok&&before){_vertices.Add(prev);_vertices.Add(xy);}
                prev=xy;before=ok;
            }
            if(_vertices.Count>0)DrawMultiline(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_vertices),
                Alpha(c,selected?.49f:.28f),selected?1.45f:1.05f,true);
        }
    }
    private static bool TrackPosition(World source,int body,int match,double time,out V position)
    {
        position=default;
        if(body<0||body>=source.Bodies.Count)return false;
        var b=source.Bodies[body];
        var track=body<source.Tracks.Count&&source.Tracks[body].BodyId==b.Id?
            source.Tracks[body]:source.Tracks.Find(t=>t.BodyId==b.Id);
        if(track==null||track.Points.Count==0||time<track.Points[0].Time||time>source.Time)return false;
        var points=track.Points;
        if(match<points.Count&&points[match].Time==time){position=points[match].Position;return true;}
        int l=0,h=points.Count-1;
        while(l<h){int m=(l+h+1)>>1;if(points[m].Time>time)h=m-1;else l=m;}
        var a=points[l];
        if(time==a.Time){position=a.Position;return true;}
        double end=l+1<points.Count?points[l+1].Time:source.Time;
        V last=l+1<points.Count?points[l+1].Position:b.R;
        position=a.Position+(last-a.Position)*((time-a.Time)/(end-a.Time));
        return true;
    }
    private bool HistoricFrame(Point p,int index,out V local)
    {
        var source=_q.Source;
        local=p.Position;
        if(_q.Frame==5)return true;
        if(_q.Frame==0){
            var series=source.Orbit.Series;
            if(p.Time<source.Orbit.StartTime)return false;
            if(series.Count>0&&p.Time>=series[0].Time&&series[0].Step>0){
                int a=0,z=series.Count-1;
                while(a<z){int j=(a+z+1)>>1;if(series[j].Time>p.Time)z=j-1;else a=j;}
                var s=series[a];var end=a+1<series.Count?series[a+1]:null;
                double gap=(end?.Time??source.Time)-s.Time;
                var center=p.Time==s.Time||gap<=0?s.Center:
                    OrbitLog.Interpolate(s.Center,s.Drift,end?.Center??_com.Center,end?.Drift??_com.Drift,gap,(p.Time-s.Time)/gap).R;
                local-=center;
                return true;
            }
            // Older archives may lack centre samples. For mutual pair forces
            // the centre follows a constant external acceleration without drag.
            if(source.Law.Drag!=0||source.Tree)return false;
            double dt=source.Time-p.Time;
            local-=_com.Center-_com.Drift*dt+CenterDrive(source)*(dt*dt/2);
            return true;
        }
        if(!TrackPosition(source,_q.RefIndex,index,p.Time,out var origin))return false;
        if(_q.Frame!=3){local-=origin;return true;}
        if(!TrackPosition(source,source.TargetIndex,index,p.Time,out var other))return false;
        var transform=ReferenceFrame.CoRotating(origin,default,other,default,source.Orbit.Normal);
        local=transform.Point(p.Position);
        return transform.Kind==3;
    }
    private Measures _com;
    private static Color Spectrum(float t)
    {
        t=Math.Clamp(t,0,1);
        return t<.33f?Mix(new Color("9174ff"),new Color("39c9fc"),3*t):
            t<.667f?Mix(new Color("39c9fc"),new Color("86ffbf"),3*t-1):
            Mix(new Color("86ffbf"),new Color("ff9476"),3*t-2);
    }
    private Color TrackTint(Color c,Point p,float f,Body b)
    {
        double code=View.ColorBy switch{
            1=>f,2=>1-Math.Exp(-p.Speed),3=>1-Math.Exp(-p.Acceleration*.5),
            4=>.5+Math.Atan(p.SpecificEnergy)*.31831,5=>1-Math.Exp(-p.Distance),
            6=>(.358*b.Id+f*.36)%1,_=>0
        };
        if(View.ColorBy!=0)c=Spectrum((float)code);
        return Alpha(c,(float)(View.TrackAlpha*(.16+.84*f)));
    }
    private void Tails(World g,bool main)
    {
        _com=_q.Source.Measure(false);
        int style=Multi?GroupId(g):0;
        int budget=Multi?9300:13200;
        foreach(var tr in g.Tracks){
            var b=g.Bodies.Find(bb=>bb.Id==tr.BodyId);
            if(b==null||tr.Points.Count==0)continue;
            if(_q.Frame==1&&b==g.First&&g==_q.Source)continue;
            var points=tr.Points;
            double duration=View.TrailTime;
            if((Multi||_mini)&&View.LatestOrbit&&_page!=Page.Studio&&g.Orbit.Peri.Count>=2)
                duration=(g.Orbit.Peri[^1].Time-g.Orbit.Peri[^2].Time)*1.045;
            double start=duration==0?points[0].Time:Math.Max(points[0].Time,g.Time-duration);
            int lo=0,hi=points.Count;
            while(lo<hi){int m=(lo+hi)>>1;if(points[m].Time<start)lo=m+1;else hi=m;}
            int remaining=points.Count-lo;
            if(remaining<1)continue;
            int interval=Math.Max(1,(int)Math.Ceiling(remaining/(double)Math.Max(38,budget/g.Tracks.Count)));
            var baseColor=Multi||_mini?TrailInk(g):Mix(b.Ink(),Starlight,.21f);
            float width=(float)(View.TrackWidth*(main?1.25:1.05));
            if(Multi&&b==g.First)width*=.7f;
            bool prevOK=false;Vector2 prev=default;Color prevColor=default;
            _vertices.Clear();_tints.Clear();
            double cumulative=0;
            for(int index=lo;index<=points.Count;index=Math.Min(index+interval,points.Count)){
                bool end=index==points.Count;
                var p=end?points[^1] with{Time=g.Time,Position=b.R}:points[index];
                float t=(float)Math.Clamp((p.Time-start)/Math.Max(1e-25,g.Time-start),0,1);
                V local;
                if(end)local=_q.FramePoint(b.R);
                else if(!HistoricFrame(p,index,out local)){prevOK=false;continue;}
                bool ok=_q.LocalProject(local,out var xy,out _)&&!Occluded(xy);
                if(ok){
                    var col=TrackTint(baseColor,p,t,b);
                    if(prevOK){
                        float len=(xy-prev).Length();
                        if(len>.05f&&len<_height*1.5f){
                            double dash=style switch{1=>cumulative%20,2=>cumulative%9,3=>cumulative%28,_=>0};
                            if(style==0||style==1&&dash<13||style==2&&dash<4||style==3&&(dash<14||dash is >18 and <22)){
                                _vertices.Add(prev);_vertices.Add(xy);_tints.Add(Mix(prevColor,col,.5f));
                            }
                            cumulative+=len;
                        }
                    }
                    prevColor=col;
                }
                prev=xy;prevOK=ok;
                if(end)break;
            }
            if(_vertices.Count==0)continue;
            var span=System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_vertices);
            if(View.Glow>.1&&View.TrackWidth>=1)
                DrawMultiline(span,Alpha(baseColor,(float)Math.Min(.13,.052*View.Glow*View.TrackAlpha)),width*3.2f,true);
            DrawMultilineColors(span,System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_tints),width,true);
        }
    }
    private void Apses()
    {
        int number=SelectedPeri();
        if(number<0)return;
        var occupied=new List<Rect2>();
        V origin=View.Frame==0&&Multi&&W.Watch==null?W.Measure(false).Center:W.PairOrigin!.R;
        if(!_q.Project(origin,out var a,out _))return;
        for(int i=0;i<_sim.Worlds.Length;i++){
            var g=_sim.Worlds[i];
            if(!View.Visible[i]||g.Orbit.Circular||g.Orbit.Peri.Count==0||g.PairOrigin==null)continue;
            if(PeriAt(g,number) is not { } evt)continue;
            if(evt.N==0&&!View.MathMode)continue;
            var dir=g.Orbit.Start.Rotate(g.Orbit.Normal,evt.Angle+g.Orbit.InitialAzimuth);
            var tip=origin+dir*evt.Distance;
            if(!_q.Project(tip,out var b,out _))continue;
            var color=Multi?TrailInk(g):LightGold;
            var diff=b-a;
            if(diff.Length()<18||diff.Length()>_width*4)continue;
            var unit=diff.Normalized();
            if(View.Frame==0&&Multi&&g.Bodies.Count==2)b=a+diff*.83f;
            float offset=Math.Min(50,diff.Length()*.4f);
            if(!Multi)offset=Math.Min(diff.Length()*.75f,Math.Max(12,_cosmos.Projected.Find(x=>x.Body==W.PairOrigin).Radius+6));
            DrawDashedLine(a+unit*offset,b,Alpha(color,.8f),1.35f,6);
            DrawCircle(b,4.5f,color,false,1.7f,true);
            string label=Multi?g.Name+"   "+(evt.Angle*Precision.Degrees).ToString("0.00")+"°":"近心 #"+evt.N;
            float width=TextSize(label,12,_mono)+22;
            float px=b.X+(unit.X<0?-width-10:10);
            float py=b.Y-26;
            var tag=R(px,py,width,25);
            while(occupied.Any(z=>z.Intersects(tag)))tag.Position+=new Vector2(0,29);
            occupied.Add(tag);
            Box(tag,new Color("071223ed"),7,Alpha(color,.45f));
            Mid(label,tag,12,color,Multi?_mono:_normal);
            Hit(tag,"apse"+i,null,"第 "+evt.N+" 次近心方向    t = "+Clock(evt.Time,8)+"    r = "+Dist(evt.Distance));
        }
    }
    private void Arrow(Vector2 origin,Vector2 tip,Color color,float thickness=1.65f)
    {
        if((tip-origin).Length()<3)return;
        var v=(tip-origin).Normalized();var n=new Vector2(v.Y,-v.X);
        DrawLine(origin,tip-6*v,color,thickness,true);
        DrawColoredPolygon([tip,tip-10*v+4*n,tip-10*v-4*n],color);
    }
    private void Vectors()
    {
        int n=0;
        foreach(var p in _cosmos.Projected){
            var b=p.Body;
            if(b.Id!=View.Selected&&n++>9)continue;
            void ProjectArrow(V value,string name,Color col,bool local=false){
                if(value.L2==0)return;
                var normal=(local?value:_q.Turn(value)).Unit();
                var projected=new Vector2((float)normal.Dot(_q.Right),-(float)normal.Dot(_q.Up));
                if(projected.LengthSquared()<.01f)return;
                float rad=View.MathMode?7:p.Radius+4;
                var tip=p.Point+projected*(float)(rad+Math.Clamp(value.Length*56,27,137));
                Arrow(p.Point+projected*rad,tip,col);
                if(b.Id==View.Selected)Txt(name,tip.X+6,tip.Y-4,13,col);
            }
            var velocity=_q.Basis.Velocity(b.R,b.U);
            if(velocity.Length>1e-14*Math.Max(b.U.Length,_q.Basis.Drift.Length))ProjectArrow(velocity,"v",LightBlue,true);
            int index=W.Bodies.IndexOf(b);
            if(index<0)continue;
            try{
                ProjectArrow(W.Acceleration(index),"a 惯性",LightGold);
                if(View.ShowGrid&&b.Id==View.Selected)
                    for(int j=0;j<Math.Min(7,W.Bodies.Count);j++)
                        if(index!=j)ProjectArrow(W.PairAcceleration(index,j),"a"+(j+1),Alpha(LightViolet,.72f));
            }catch(SimulationFault){}
        }
    }
    private readonly List<Rect2> _labelBoxes=new(16);
    private bool ClearLabel(Rect2 rect)
    {
        foreach(var other in _labelBoxes)if(rect.Intersects(other))return false;
        foreach(var disc in _discs){
            var xy=disc.C.Clamp(rect.Position,rect.End);
            if(xy.DistanceSquaredTo(disc.C)<Mathf.Pow(disc.Radius+4,2))return false;
        }
        return true;
    }
    private void Labels()
    {
        int index=0;_labelBoxes.Clear();
        foreach(var z in _hits)if(z.Name=="impactMarker")_labelBoxes.Add(z.R);
        // Reserve the selected object's name first. Try another quadrant
        // before allowing a label to cover a neighbouring body or label.
        for(int pass=0;pass<2;pass++)
        foreach(var it in _cosmos.Projected){
            var b=it.Body;var p=it.Point;
            bool sel=b.Id==View.Selected;
            if(sel!=(pass==0))continue;
            if(!sel&&(index>=15||b.Mode==Gravity.Passive&&W.Bodies.Count>=24))continue;
            index++;
            float radius=View.MathMode?9:Math.Max(4,it.Radius);
            if(radius>_height*.145f||p.X<0||p.Y<0||p.Y>_height||p.X>_width)continue;
            var color=sel?LightBlue:Mix(CaptionInk,b.Ink(),.2f);
            if(sel){
                float r=radius+9;
                for(int j=0;j<4;j++){
                    float angle=Mathf.Pi*.5f*j+Mathf.Pi*.25f;
                    DrawArc(p,r,angle-.235f,angle+.235f,12,Alpha(color,.93f),1.6f,true);
                }
            }
            float sign=p.X<CX-70?-1:1;
            if(b.Rings&&p.X<380)sign=1;
            float dy=p.Y>CY+35?1:-1;
            if(b.Look==Kind.Star){dy=1;sign=-1;}
            int fontSize=sel?15:13;
            float span=Math.Min(148,TextSize(b.Name,fontSize)+5);
            float minX=_foldLeft?10:LeftWidth+34,maxX=_foldRight?_width-10:RightX-10;
            float extent=radius*.64f+span+42;
            if(p.X+extent>maxX)sign=-1;
            if(p.X-extent<minX)sign=1;
            if(p.Y+radius*.79f+34>_height-125)dy=-1;
            if(p.Y-radius*.79f-34<132)dy=1;
            for(int attempt=0;attempt<8;attempt++){
                float side=(attempt&2)==0?sign:-sign;
                float up=(attempt&1)==0?dy:-dy;
                float extend=attempt<4?0:27;
                var pos=p+new Vector2((radius*.64f+17+extend*.65f)*side,(radius*.79f+16+extend)*up);
                var leader=pos+new Vector2(14*side,0);
                float left=leader.X+(side>0?6:-span-5);
                var rect=R(left-5,leader.Y-13,span+10,26);
                if(left<minX||left+span>maxX||leader.Y<105||leader.Y>_height-116||!ClearLabel(rect))continue;
                var start=p+(pos-p).Normalized()*(radius+7);
                DrawLine(start,pos,Alpha(color,.55f),1,true);
                DrawLine(pos,leader,Alpha(color,.55f),1,true);
                Box(rect,new Color("050b1559"),6);
                Txt(b.Name,left,leader.Y,fontSize,color,span);
                Hit(rect,"label"+b.Id,()=>SelectBody(b.Id,true));
                _labelBoxes.Add(rect);
                break;
            }
        }
    }
}
