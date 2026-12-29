using Aether.Physics;
using Godot;
namespace Aether;

// All tracks of one scene go into a single draw. Directions, never absolute
// astronomical coordinates, are converted to float for the GPU.
internal sealed class Ribbons : IDisposable
{
    private readonly MultiMesh _mesh=new(){
        TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseColors=true,UseCustomData=true,
        CustomAabb=new Aabb(-Vector3.One*32000,Vector3.One*64000)
    };
    private readonly QuadMesh _quad=new(){Size=new(2,2)};
    private readonly Shader _alphaShader;
    private readonly MultiMeshInstance3D _node;
    private readonly ShaderMaterial _light,_ink;
    private float[] _buffer=[];
    private int _used;
    private static readonly StringName HeightKey=new("logical_height"),WidthKey=new("line_width"),FadeKey=new("fade"),
        LowKey=new("low_color"),MidKey=new("mid_color"),HighKey=new("high_color"),StrengthKey=new("strength"),
        HaloKey=new("halo"),GradientKey=new("gradient"),StippleKey=new("stipple"),AddKey=new("additive");
    public Ribbons(Node root)
    {
        var shader=GD.Load<Shader>("res://shaders/ribbon.gdshader");
        _mesh.Mesh=_quad;
        _light=new(){Shader=shader,RenderPriority=-8};
        _alphaShader=new Shader{Code=shader.Code.Replace("blend_add","blend_mix")};
        _ink=new(){Shader=_alphaShader,RenderPriority=-8};
        _node=new MultiMeshInstance3D{Name="实测轨迹",Multimesh=_mesh,Visible=false,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
        root.AddChild(_node);
    }
    public void Dispose(){_mesh.Dispose();_light.Dispose();_ink.Dispose();_alphaShader.Dispose();_quad.Dispose();}
    public void Clear(){_node.Visible=false;_used=0;}
    public void Begin()=>_used=0;
    public void Add(Vector3 previous,Vector3 origin,Vector3 line,Vector3 following,
        Vector3 tint,float age0,float age1,float code0,float code1)
    {
        if(_buffer.Length<=_used*20)Array.Resize(ref _buffer,Math.Max(20*1024,_buffer.Length*2));
        var p=_buffer.AsSpan(_used++*20,20);
        p[0]=previous.X;p[1]=line.X;p[2]=following.X;p[3]=origin.X;
        p[4]=previous.Y;p[5]=line.Y;p[6]=following.Y;p[7]=origin.Y;
        p[8]=previous.Z;p[9]=line.Z;p[10]=following.Z;p[11]=origin.Z;
        p[12]=tint.X;p[13]=tint.Y;p[14]=tint.Z;p[15]=1;
        p[16]=age0;p[17]=age1;p[18]=code0;p[19]=code1;
    }
    public void Publish(ViewSettings view,float height,Color low,Color mid,Color high)
    {
        if(_used==0){Clear();return;}
        var a=view.Art;
        if(_buffer.Length>20*8192&&_used*20<_buffer.Length/8)
            Array.Resize(ref _buffer,20*((_used+2047)&~1023));
        if(_mesh.InstanceCount!=_buffer.Length/20)_mesh.InstanceCount=_buffer.Length/20;
        _mesh.Buffer=_buffer;
        _mesh.VisibleInstanceCount=_used;
        bool add=a.Enabled&&a.Blend!=0;
        var material=add?_light:_ink;
        _node.MaterialOverride=material;
        material.SetShaderParameter(HeightKey,height);
        material.SetShaderParameter(WidthKey,(float)view.TrackWidth);
        material.SetShaderParameter(StrengthKey,(float)view.TrackAlpha);
        material.SetShaderParameter(HaloKey,(float)view.Glow);
        material.SetShaderParameter(FadeKey,(float)a.Fade);
        material.SetShaderParameter(LowKey,low.Linear());
        material.SetShaderParameter(MidKey,mid.Linear());
        material.SetShaderParameter(HighKey,high.Linear());
        material.SetShaderParameter(GradientKey,view.ColorBy!=0);
        material.SetShaderParameter(StippleKey,a.Enabled&&a.Blend==2);
        material.SetShaderParameter(AddKey,add);
        _node.Visible=true;
    }
}

public partial class Main
{
    private static readonly (string Name,string A,string B,string C)[] Palettes=[
        ("极光","7965ff","30c9fb","a9ffbc"),("日珥","bd3b63","ff8750","fff1b4"),
        ("潮汐","2652b7","17bdcd","faffd9"),("鸢尾","5f4bb9","e074ca","ffe1c4"),
        ("青金","14759c","e6b566","fff4d8"),("月白","427997","ade4f7","ffffff"),
        ("自选","","","")];
    private (Color Low,Color Mid,Color High) Pigments()
    {
        var a=View.Art;var p=Palettes[a.Palette];
        return a.Palette==6?(new(a.Shadow),new(a.Middle),new(a.Highlight)):(new(p.A),new(p.B),new(p.C));
    }
    private Ribbons? _ribbons;
    // All bodies usually share the sampling clock. A co-rotating basis is
    // independent of the body we are drawing. Restrict sharing to this draw
    // and the exact double-valued timestamp (decimated tracks may differ).
    private struct Slice
    {
        public V Origin,X,Y,Z;
        public double Time;
        public long Batch;
        public bool Valid;
    }
    private Slice[] _slices=[];
    private long _ribbonBatch;
    private bool RibbonPosition(Point point,int index,out V local)
    {
        if(_q.Frame is not (0 or 3)||index>=_slices.Length)return HistoricFrame(point,index,out local);
        ref var s=ref _slices[index];
        if(s.Batch!=_ribbonBatch||point.Time!=s.Time){
            s.Batch=_ribbonBatch;s.Time=point.Time;
            if(_q.Frame==0){
                // Use zero as input so the result is exactly -centre, without
                // subtracting astronomical positions to recover it.
                s.Valid=HistoricFrame(point with {Position=V.Zero},index,out var shift);
                s.Origin=-shift;
            }else{
                s.Valid=false;
                if(TrackPosition(_q.Source,_q.RefIndex,index,point.Time,out var a)&&TrackPosition(_q.Source,_q.Source.TargetIndex,index,point.Time,out var b)){
                    var basis=ReferenceFrame.CoRotating(a,default,b,default,_q.Source.Orbit.Normal);
                    s.Valid=basis.Kind==3;s.Origin=basis.Origin;s.X=basis.X;s.Y=basis.Y;s.Z=basis.Z;
                }
            }
        }
        local=point.Position-s.Origin;
        if(_q.Frame==3)local=local.InBasis(s.X,s.Y,s.Z);
        return s.Valid;
    }
    private bool UseRibbons=>!_mini&&(View.Art.Enabled||!Multi&&W.Bodies.Count>80);
    private readonly record struct Vertex(V Pos,float Age,float Code);
    private void UpdateCosmos()
    {
        _cosmos.Update(_sim,_q);
        if(!UseRibbons||_page==Page.Analysis&&!_hide||!View.ShowTracks||View.TrackAlpha<=.001||View.TrackWidth<=.01){
            _ribbons?.Clear();return;
        }
        _ribbons??=new(this);
        _ribbons.Begin();
        if(_q.Frame==0)_com=_q.Source.Measure(false);
        if(_q.Frame is 0 or 3&&W.Tracks.Count>=3){
            int peak=0;
            foreach(var track in W.Tracks)peak=Math.Max(peak,track.Points.Count);
            if(_slices.Length<peak&&_slices.Length<16384)_slices=new Slice[Math.Min(16384,(peak+1023)&~1023)];
        }
        _ribbonBatch++;
        for(int i=0;i<_sim.Worlds.Length;i++)if(View.Visible[i])RibbonWorld(_sim.Worlds[i]);
        var p=Pigments();
        _ribbons.Publish(View,_height,p.Low,p.Mid,p.High);
    }
    private void RibbonWorld(World world)
    {
        var art=View.Art;
        foreach(var tr in world.Tracks){
            var b=world.Bodies.Find(bb=>bb.Id==tr.BodyId);
            if(b==null||tr.Points.Count==0||art.Isolate&&View.Selected!=b.Id)continue;
            var points=tr.Points;
            double start=View.TrailTime==0?points[0].Time:Math.Max(points[0].Time,world.Time-View.TrailTime);
            int lo=0,hi=points.Count;
            while(lo<hi){int m=(lo+hi)>>1;if(points[m].Time<start)lo=m+1;else hi=m;}
            var tint=(Multi?TrailInk(world):b.Ink()).Linear();
            int queue=0;
            Vertex a=default,z=default;
            Vector3 previous=default;
            void Flush(Vector3 next){
                var d=((z.Pos-a.Pos)*_q.Scale).Float();var offset=((a.Pos-_q.Focus)*_q.Scale).Float();
                if(!d.IsFinite()||!offset.IsFinite()||!next.IsFinite()||!previous.IsFinite())return;
                _ribbons!.Add(previous,offset,d,next,tint,a.Age,z.Age,a.Code,z.Code);
                previous=d;
            }
            for(int i=lo;i<=points.Count;i++){
                bool end=i==points.Count;
                var pt=end?points[^1] with {Time=world.Time,Position=b.R}:points[i];
                V pos;
                if(end)pos=_q.FramePoint(b.R);
                else if(!RibbonPosition(pt,i,out pos)){
                    if(queue==2)Flush(((z.Pos-a.Pos)*_q.Scale).Float());
                    queue=0;continue;
                }
                float age=(float)Math.Clamp((pt.Time-start)/Math.Max(1e-25,world.Time-start),0,1);
                double code=View.ColorBy switch{
                    1=>age,2=>1-Math.Exp(-pt.Speed*art.Gain),3=>1-Math.Exp(-pt.Acceleration*.5*art.Gain),
                    4=>.5+Math.Atan(pt.SpecificEnergy*art.Gain)/Math.PI,5=>1-Math.Exp(-pt.Distance*art.Gain),
                    6=>(.358*b.Id+age*.36)%1,_=>0
                };
                var current=new Vertex(pos,age,(float)code);
                if(queue==0){z=current;queue=1;continue;}
                var line=((pos-z.Pos)*_q.Scale).Float();
                if(line.LengthSquared()<1e-13f)continue;
                if(queue==2)Flush(line);else previous=line;
                a=z;z=current;queue=2;
            }
            if(queue==2)Flush(((z.Pos-a.Pos)*_q.Scale).Float());
        }
    }
}
