using Godot;
using Aether.Physics;
using Env=Godot.Environment;

namespace Aether;

// ShaderMaterial accepts StringName. Reuse the small set of native names
// across frames and panes instead of allocating a disposable wrapper per call.
internal static class ShaderKeys
{
    public static readonly StringName TopDown=new("top_down");
    public static readonly StringName Aspect=new("aspect");
    public static readonly StringName Luminance=new("luminance");
    public static readonly StringName Density=new("density");
    public static readonly StringName Octaves=new("octaves");
    public static readonly StringName Kind=new("kind");
    public static readonly StringName Seed=new("seed");
    public static readonly StringName Hue=new("hue");
    public static readonly StringName Ortho=new("ortho");
    public static readonly StringName Direction=new("direction");
    public static readonly StringName Eye=new("eye");
    public static readonly StringName Phase=new("phase");
    public static readonly StringName HasRing=new("has_ring");
    public static readonly StringName Detail=new("detail");
    public static readonly StringName Intensity=new("intensity");
    public static readonly StringName Solar=new("solar");
    public static readonly StringName Glow=new("glow");
    public static readonly StringName SunDir=new("sun_dir");
    public static readonly StringName Technical=new("technical");
    public static readonly StringName GlowAmount=new("glow_amount");
    public static readonly StringName Emission=new("emission");
    public static readonly StringName Atmosphere=new("atmosphere");
}

public sealed class Cosmos : IDisposable
{
    private readonly Node3D _node;
    private readonly Camera3D _camera;
    private readonly Env _world;
    private readonly ShaderMaterial _sky;
    private readonly Sky _skyResource;
    private readonly Shader _surface=GD.Load<Shader>("res://shaders/world.gdshader");
    private readonly Shader _flare=GD.Load<Shader>("res://shaders/corona.gdshader");
    private readonly Shader _rings=GD.Load<Shader>("res://shaders/rings.gdshader");
    private readonly SphereMesh _sphere=new(){Radius=1,Height=2,RadialSegments=128,Rings=64};
    private readonly SphereMesh _small=new(){Radius=1,Height=2,RadialSegments=40,Rings=22};
    private readonly QuadMesh _quad=new(){Size=new(2,2)};
    private sealed record Item(MeshInstance3D Globe,MeshInstance3D Halo,MeshInstance3D Ring,ShaderMaterial Surface,ShaderMaterial Corona,ShaderMaterial Rings);
    private readonly List<Item> _balls=[];
    private readonly Dust _dust;
    public bool Crowded {get;private set;}
    public int Batched=>_dust.Visible;
    public readonly List<(V Position,Vector2 Point,float Radius,Body Body,double Depth)> Projected=[];
    private float _level=-1,_density=-1;
    private int _quality=-1,_atmosphere=-1;
    public Cosmos(Node owner)
    {
        _node=new Node3D{Name="Universe"};owner.AddChild(_node);
        _camera=new Camera3D{Current=true,KeepAspect=Camera3D.KeepAspectEnum.Height};
        _node.AddChild(_camera);
        _sky=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/cosmos.gdshader")};
        _skyResource=new Sky{SkyMaterial=_sky,RadianceSize=Sky.RadianceSizeEnum.Size64};
        _world=new Env{BackgroundMode=Env.BGMode.Sky,Sky=_skyResource,
          AmbientLightSource=Env.AmbientSource.Disabled,ReflectedLightSource=Env.ReflectionSource.Disabled,
          TonemapMode=Env.ToneMapper.Linear,BackgroundEnergyMultiplier=1};
        _node.AddChild(new WorldEnvironment{Environment=_world});
        _dust=new Dust(_node);
    }
    public void Dispose()
    {
        // Nodes belong to the scene tree. Drop our own RefCounted wrappers
        // promptly when an export or split view goes away. GD.Load shaders
        // are shared by every camera and must not be manually freed here.
        _dust.Dispose();
        foreach(var item in _balls){item.Surface.Dispose();item.Corona.Dispose();item.Rings.Dispose();}
        _sphere.Dispose();_small.Dispose();_quad.Dispose();
        _world.Dispose();_skyResource.Dispose();_sky.Dispose();
    }
    private Item Make()
    {
        var sm=new ShaderMaterial{Shader=_surface};
        var hm=new ShaderMaterial{Shader=_flare,RenderPriority=-5};
        var rm=new ShaderMaterial{Shader=_rings};
        MeshInstance3D Inst(string tag,Mesh shape,Material material){
            var inst=new MeshInstance3D{Name=tag,Mesh=shape,MaterialOverride=material,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            _node.AddChild(inst);return inst;
        }
        return new(Inst("天体",_sphere,sm),Inst("辉光",_quad,hm),Inst("行星环",_quad,rm),sm,hm,rm);
    }
    public void Update(Experiment exp,ProjectionRig q)
    {
        World w=exp.Main;ViewSettings v=exp.View;
        var facing=new Basis(q.Right.Float(),q.Up.Float(),q.Back.Float());
        var rotation=new Basis(q.Turn(V.I).Float(),q.Turn(V.J).Float(),q.Turn(V.K).Float());
        _camera.Transform=new Transform3D(facing,(q.Back*(q.Distance*q.Scale)).Float());
        if(q.Ortho)_camera.SetOrthogonal(100,1f,24000f);
        else _camera.SetPerspective(ProjectionRig.Fov,.035f,14000f);
        float brightness=v.MathMode?.12f:(float)v.Brightness;
        _sky.SetShaderParameter(ShaderKeys.TopDown,q.Ortho);
        _sky.SetShaderParameter(ShaderKeys.Aspect,q.Width/q.Height);
        float density=v.MathMode?.09f:(float)v.Art.Stars;
        int atmosphere=v.MathMode?0:v.Art.Sky;
        if(_level!=brightness||_density!=density||_quality!=v.Quality||atmosphere!=_atmosphere){
            _sky.SetShaderParameter(ShaderKeys.Luminance,brightness);
            _sky.SetShaderParameter(ShaderKeys.Density,density);
            _sky.SetShaderParameter(ShaderKeys.Octaves,4+v.Quality);
            _sky.SetShaderParameter(ShaderKeys.Atmosphere,atmosphere);_atmosphere=atmosphere;
            _quality=v.Quality;_level=brightness;_density=density;
            _node.GetViewport().Msaa3D=v.Quality switch{0=>Viewport.Msaa.Disabled,2=>Viewport.Msaa.Msaa4X,_=>Viewport.Msaa.Msaa2X};
            _node.GetViewport().Scaling3DScale=v.Quality==0?.78f:1f;
        }
        Projected.Clear();
        Crowded=w.Bodies.Count>80;
        _dust.Begin(q,Crowded?w.Bodies.Count:0);
        int index=0;
        V sun=w.Bodies.FirstOrDefault(b=>b.Look==Kind.Star)?.R??new V(-2,0,1.5);
        foreach(var b in w.Bodies){
            V local=q.FramePoint(b.R);
            if(!q.LocalProject(local,out Vector2 xy,out double projection))continue;
            double real=b.Radius*(v.TrueSize?1:b.Size*v.BodyScale);
            var projected=(float)(real*projection);
            if(!float.IsFinite(projected)||!xy.IsFinite())continue;
            var extra=Math.Max(20,projected*(b.Look==Kind.Star?7:2.6f));
            if(xy.X< -extra||xy.Y< -extra||xy.X>q.Width+extra||xy.Y>q.Height+extra)continue;
            var r=(float)(real*q.Scale);
            double depth=(q.Camera-local).Dot(q.Back);
            Projected.Add((local,xy,projected,b,depth));
            // Keep projected positions for selection and instrument overlays. Only
            // the optical layer is muted, never the integrator or its trail samples.
            float particle=!v.MathMode&&v.Art.Enabled&&b.Mode==Gravity.Passive?(float)v.Art.ParticleLight:1;
            if(particle==0)continue;
            if(v.MathMode||projected<(Crowded?5:1.55)||index>=200||r<.0001||r>1e5||!float.IsFinite(r)){
                if(Crowded&&r<1e5)_dust.Add(b,((local-q.Focus)*q.Scale).Float(),projected,(float)(q.Scale/projection),v.MathMode,particle);
                continue;
            }
            if(index>=_balls.Count)_balls.Add(Make());
            var item=_balls[index++];
            var pos=((local-q.Focus)*q.Scale).Float();
            var tilt=new Basis(Vector3.Back,(float)b.AxisAzimuth)*(new Basis(Vector3.Up,(float)b.Tilt));
            var fixedRotation=rotation*tilt;
            var phase=(b.Spin*w.Time+b.Phase)%Math.Tau;
            var rot=fixedRotation*new Basis(Vector3.Back,(float)phase);
            V relativeSun=b.Look==Kind.Star?V.J:q.Turn(sun-b.R).Unit(V.K);
            var eye=q.Ortho?q.Back*10000:(q.Camera-local)/real;
            float seed=(float)((b.Id*.3691)%1.0);
            Vector3 hue=b.Ink().Linear();
            item.Globe.Visible=true;
            var mesh=projected>48?_sphere:_small;
            if(item.Globe.Mesh!=mesh)item.Globe.Mesh=mesh;
            item.Globe.Transform=new Transform3D(rot.Scaled(Vector3.One*r),pos);
            item.Surface.SetShaderParameter(ShaderKeys.Kind,(int)b.Look);
            item.Surface.SetShaderParameter(ShaderKeys.Seed,seed);
            item.Surface.SetShaderParameter(ShaderKeys.Hue,hue);
            item.Surface.SetShaderParameter(ShaderKeys.Ortho,q.Ortho);
            item.Surface.SetShaderParameter(ShaderKeys.Direction,rot.Transposed()*relativeSun.Float());
            item.Surface.SetShaderParameter(ShaderKeys.Eye,rot.Transposed()*eye.Float());
            item.Surface.SetShaderParameter(ShaderKeys.Phase,(float)phase);
            item.Surface.SetShaderParameter(ShaderKeys.HasRing,b.Rings);
            item.Surface.SetShaderParameter(ShaderKeys.Detail,v.Quality+(projected<50?4:6));
            item.Surface.SetShaderParameter(ShaderKeys.Intensity,(float)v.Art.Light*particle);
            item.Halo.Visible=v.Glow>0&&(b.Look is Kind.Star or Kind.Ocean or Kind.Ice or Kind.Gas);
            if(item.Halo.Visible){
                float mult=b.Look==Kind.Star?7:1.42f;
                var toEye=eye.Unit(q.Back).Float();
                var side=q.Up.Float().Cross(toEye).Normalized();
                if(side.LengthSquared()<.5f)side=q.Right.Float();
                var axes=new Basis(side,toEye.Cross(side).Normalized(),toEye);
                item.Halo.Transform=new Transform3D(axes.Scaled(Vector3.One*(r*mult)),pos);
                item.Corona.SetShaderParameter(ShaderKeys.Hue,hue);
                item.Corona.SetShaderParameter(ShaderKeys.Phase,(float)phase);
                item.Corona.SetShaderParameter(ShaderKeys.Solar,b.Look==Kind.Star);
                item.Corona.SetShaderParameter(ShaderKeys.Glow,(float)(v.Glow*v.Art.Light)*particle);
            }
            item.Ring.Visible=b.Rings;
            if(b.Rings){
                item.Ring.Transform=new Transform3D(fixedRotation.Scaled(Vector3.One*r*2.55f),pos);
                item.Rings.SetShaderParameter(ShaderKeys.Hue,hue);
                item.Rings.SetShaderParameter(ShaderKeys.SunDir,fixedRotation.Transposed()*relativeSun.Float());
                item.Rings.SetShaderParameter(ShaderKeys.Intensity,(float)v.Art.Light*particle);
            }
        }
        _dust.Upload(v,w.Bodies.Count);
        while(index<_balls.Count){
            var ball=_balls[index++];ball.Globe.Visible=ball.Ring.Visible=ball.Halo.Visible=false;
        }
    }
}
