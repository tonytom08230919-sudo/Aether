namespace Aether.Physics;

// Optical settings only. These are deliberately absent from World and from
// the integrator, but travel with each saved camera and exported copy.
public sealed class ArtStyle
{
    public bool Enabled {get;set;}
    public int Palette {get;set;}
    public string Shadow {get;set;}="5854c2";
    public string Middle {get;set;}="25ccdb";
    public string Highlight {get;set;}="ffe4ad";
    public int Blend {get;set;}=1;
    public int Sky {get;set;}
    public double Fade {get;set;}=.75;
    public double Gain {get;set;}=1;
    public double Light {get;set;}=1;
    public double ParticleLight {get;set;}=1;
    public double Stars {get;set;}=1;
    public double OrbitRate {get;set;}=.075;
    public bool Isolate {get;set;}
    public ArtStyle Copy()=>(ArtStyle)MemberwiseClone();
    public void Validate()
    {
        static bool Hex(string s)=>s is {Length:6}&&s.All(Uri.IsHexDigit);
        if(Palette is <0 or >6||Blend is <0 or >2||Sky is <0 or >4||
           !Hex(Shadow)||!Hex(Middle)||!Hex(Highlight)||!double.IsFinite(Fade+Gain+Light+Stars+OrbitRate)||
           Fade is <0 or >1||Gain is <.01 or >100||Light is <0 or >4||!(ParticleLight is >=0 and <=3)||
           Stars is <0 or >3||OrbitRate is <-1 or >1)
            throw new ArgumentException("画面、调色或环绕参数无效。");
    }
}
