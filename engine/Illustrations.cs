using Aether.Physics;
using Godot;

namespace Aether;

public partial class Main
{
    // Small orthographic globes for listings. A fixed key light and a soft
    // limb keep the body tint recognizable against the white instrument panel.
    private readonly Dictionary<(Kind,Color),ImageTexture> _globes=[];
    private static ImageTexture GlobeTexture(Kind material,Color color)
    {
        const int n=88;
        var pixels=new byte[n*n*4];
        for(int j=0;j<n;j++)for(int i=0;i<n;i++){
            float x=(2*i+1f)/n-1,y=(2*j+1f)/n-1,rr=x*x+y*y;
            if(rr>=1)continue;
            float z=MathF.Sqrt(1-rr);
            float illumination=Math.Clamp(-.48f*x-.57f*y+.66f*z,0,1);
            float latitude=y*.92f+.32f*x;
            float current=latitude*29+MathF.Sin(x*5+z*3)*.8f;
            float cloudy=MathF.Sin(current*.61f+2*x)+.46f*MathF.Sin(current-7*x)+.25f*MathF.Sin(21*x-32*y);
            float texture=.5f+.5f*MathF.Sin(31*x+4*MathF.Sin(19*y+4*z)+15*z);
            var tone=material switch{
                Kind.Gas=>Mix(color,new Color("fff0cf"),Math.Clamp(.32f+MathF.Sin(current)*.20f+MathF.Sin(current*1.8f)*.12f,0,.75f)),
                Kind.Ocean=>Mix(color,new Color("d1f5ff"),Math.Clamp((cloudy-.40f)*.48f,0,.63f)),
                Kind.Star=>Mix(color,new Color("fff9c1"),.23f+.57f*z+.14f*texture),
                Kind.Ice=>Mix(color,new Color("e8fbff"),.22f+.14f*cloudy),
                _=>Mix(color,TextInk,.17f*texture)
            };
            if(material!=Kind.Star){
                tone=Mix(TextInk,tone,.37f+.63f*illumination);
                tone=Mix(tone,White,.27f*MathF.Pow(illumination,6)+.2f*MathF.Pow(1-z,3));
            }else tone=Mix(new Color("ee951c"),tone,.22f+.78f*MathF.Sqrt(z));
            int p=(j*n+i)*4;
            pixels[p]=(byte)tone.R8;pixels[p+1]=(byte)tone.G8;pixels[p+2]=(byte)tone.B8;
            pixels[p+3]=(byte)(255*Math.Clamp((1-rr)*n*.24f,0,1));
        }
        using var sprite=Image.CreateFromData(n,n,false,Image.Format.Rgba8,pixels);
        sprite.GenerateMipmaps();
        return ImageTexture.CreateFromImage(sprite);
    }
    private void Globe(Vector2 pt,float r,Kind look,Color color,bool rings=false)
    {
        if(look==Kind.Star){
            DrawCircle(pt,r*1.42f,Alpha(Sun,.12f),true,-1,true);
            DrawCircle(pt,r*1.18f,Alpha(Sun,.22f),true,-1,true);
        }else DrawCircle(pt+new Vector2(.25f,.95f),r,Alpha(TextInk,.13f),true,-1,true);
        float tilt=-.36f;
        if(rings)OrbitCurve(pt,r*1.56f,r*.37f,tilt,Mix(color,Gold,.32f),Mathf.Pi,Mathf.Tau);
        if(!_globes.TryGetValue((look,color),out var globe)&&_globes.Count<96)
            _globes[(look,color)]=globe=GlobeTexture(look,color);
        if(globe!=null)DrawTextureRect(globe,R(pt.X-r,pt.Y-r,2*r,2*r),false);
        else DrawCircle(pt,r,color,true,-1,true);
        if(rings){
            Span<Vector2> arc=stackalloc Vector2[29];
            for(int i=0;i<arc.Length;i++){
                float a=Mathf.Pi*i/(arc.Length-1);
                arc[i]=pt+new Vector2(Mathf.Cos(a)*r*1.56f,Mathf.Sin(a)*r*.37f).Rotated(tilt);
            }
            DrawPolyline(arc,Mix(color,Gold,.23f),Math.Max(2,r*.24f),true);
            DrawPolyline(arc,Mix(color,White,.62f),Math.Max(1,r*.09f),true);
        }
    }
    private void ReleaseGlobes()
    {
        foreach(var texture in _globes.Values)texture.Dispose();
        _globes.Clear();
    }
    private readonly Vector2[] _sparkPoints=new Vector2[8];
    private void FirstOrbit(Rect2 banner)
    {
        Box(banner,new Color("eaf3ff"),14,new Color("d6e6fe"));
        var c=banner.GetCenter();
        void Spark(float x,float y,float r,Color color){
            var p=c+new Vector2(x,y);
            var points=_sparkPoints;
            for(int i=0;i<8;i++)points[i]=p+new Vector2((i%2==0?1:.28f)*r,0).Rotated(i*Mathf.Pi/4);
            DrawColoredPolygon(points,color);
        }
        for(int i=0;i<45;i++){
            float x=i*111%232-116,y=i*i*23%74-37;
            DrawCircle(c+new Vector2(x,y),i%5==0?1.15f:.7f,Alpha(Blue,i%5==0?.26f:.18f),true,-1,true);
        }
        Spark(98,11,5,Sun);Spark(-82,-22,4,ActionBlue);Spark(-106,13,3,Sun);Spark(26,32,3,ActionBlue);
        const float a=-.275f;
        OrbitCurve(c,102,28,a,SelectedEdge);
        OrbitCurve(c,74,22,a,new Color("5596e7"));
        OrbitCurve(c,43,13,a,new Color("a7c9ed"));
        OrbitCurve(c,74,22,a,ActionBlue,2.62f,4f);
        OrbitCurve(c,102,28,a,Sun,4.55f,5.88f);
        Globe(c,14.5f,Kind.Star,new Color("ffb32e"));
        Globe(c+new Vector2(68,-8.6f).Rotated(a),11,Kind.Ocean,new Color("1d70ef"));
        Globe(c+new Vector2(-72,19.7f).Rotated(a),6.8f,Kind.Gas,new Color("c89558"),true);
        Globe(c+new Vector2(-37,-6.55f).Rotated(a),4.3f,Kind.Ice,new Color("52a1ee"));
    }
}
