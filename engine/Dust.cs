using Aether.Physics;
using Godot;
namespace Aether;

// Compact screen-facing instances for distant or crowded bodies. No simulation state is converted to float.
public sealed class Dust : IDisposable
{
    private readonly MultiMeshInstance3D _node;
    private readonly MultiMesh _mesh;
    private readonly ShaderMaterial _ink;
    private readonly QuadMesh _quad=new(){Size=new(2,2)};
    private readonly Dictionary<string,Vector3> _tints=new(32);
    private float[] _buffer=[];
    private int _count;
    private Vector3 _right,_up,_back;
    public int Visible=>_count;
    public Dust(Node3D root)
    {
        _mesh=new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseCustomData=true,
            Mesh=_quad};
        _ink=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/dust.gdshader")};
        _node=new MultiMeshInstance3D{Name="细小天体",Multimesh=_mesh,MaterialOverride=_ink,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
        root.AddChild(_node);
    }
    public void Dispose(){_mesh.Dispose();_ink.Dispose();_quad.Dispose();}
    public void Begin(ProjectionRig q,int n)
    {
        _count=0;
        _right=q.Right.Float();_up=q.Up.Float();_back=q.Back.Float();
        if(n<=0)return;
        if(_buffer.Length<16*n||_buffer.Length>16*Math.Max(1024,n*3)){
            int capacity=(n+255)&~255;
            _buffer=new float[capacity*16];_mesh.InstanceCount=capacity;
            _mesh.VisibleInstanceCount=0;
        }
    }
    public void Add(Body b,Vector3 p,float pixels,float perPixel,bool math,float particle)
    {
        if(!_tints.TryGetValue(b.Color,out var c)){
            c=b.Ink().Linear();if(_tints.Count>=1024)_tints.Clear();
            _tints[b.Color]=c;
        }
        float variation=(b.Id*.61803399f)%1f;
        bool star=b.Look==Kind.Star;
        float radius=math?Math.Clamp(pixels*.26f,2.5f,11f)*1.4f:
            star?Math.Max(3.9f+2.4f*variation,pixels*4.9f):
            Math.Max(b.Mode==Gravity.Passive?.95f+.7f*variation:2,pixels*1.45f);
        float size=radius*perPixel;
        if(size<=0||!float.IsFinite(size)||!p.IsFinite())return;
        var s=_buffer.AsSpan(_count++*16,16);
        s[0]=_right.X*size;s[1]=_up.X*size;s[2]=_back.X*size;s[3]=p.X;
        s[4]=_right.Y*size;s[5]=_up.Y*size;s[6]=_back.Y*size;s[7]=p.Y;
        s[8]=_right.Z*size;s[9]=_up.Z*size;s[10]=_back.Z*size;s[11]=p.Z;
        s[12]=c.X*particle;s[13]=c.Y*particle;s[14]=c.Z*particle;s[15]=star?.51f+.49f*variation:.44f*variation;
    }
    public void Upload(ViewSettings view,int bodies)
    {
        if(_count==0){if(_node.Visible)_node.Visible=false;return;}
        _node.Visible=true;
        _mesh.Buffer=_buffer;
        _mesh.VisibleInstanceCount=_count;
        _ink.SetShaderParameter(ShaderKeys.Technical,view.MathMode);
        _ink.SetShaderParameter(ShaderKeys.GlowAmount,(float)view.Glow);
        _ink.SetShaderParameter(ShaderKeys.Emission,Math.Clamp(Mathf.Sqrt(3800f/bodies),.16f,1)*(float)view.Art.Light);
    }
}
