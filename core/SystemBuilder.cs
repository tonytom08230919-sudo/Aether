using System.Text.Json.Serialization;

namespace Aether.Physics;

public enum Formation { Stars,Planets,Satellites,Belt }

// Distances are Jacobi periapsis radii relative to the selected subsystem.
// No random sequence is shared with the collision generator.
public sealed record Arrangement(Formation Type,int Count,int Seed,double Inner,double Outer,
    double Eccentricity,double TiltDegrees,double MassScale=1,bool Passive=false,bool FitPrimary=true)
{
    [JsonIgnore] public string Label=>Type switch{Formation.Stars=>"多星系统",Formation.Planets=>"行星系",Formation.Satellites=>"卫星群",_=>"小行星带"};
    [JsonIgnore] public int Maximum=>Type switch{Formation.Stars=>2,Formation.Planets=>12,Formation.Satellites=>8,_=>Passive?2048:128};
    public void Validate()
    {
        if(!Enum.IsDefined(Type)||Passive&&Type!=Formation.Belt)throw new SimulationFault("仅小行星带可以选择测试粒子。");
        if(Count<1||Count>Maximum)throw new SimulationFault($"此组合可加入 1 到 {Maximum} 颗天体。");
        if(!(Inner>0&&Outer>=Inner&&Outer<=1e20&&MassScale is >=.01 and <=10&&
             Eccentricity is >=0 and <=.8&&TiltDegrees is >=0 and <=90))
            throw new SimulationFault("请检查轨道范围、偏心率、倾角和质量倍率。");
        if(Type==Formation.Stars&&Count==2&&Outer<Inner*3.5)
            throw new SimulationFault("为避免两层伴星初轨过近，请把外层距离设为内层的 3.5 倍以上。");
    }
    public static Arrangement Suggest(World w,int hostId,Formation type,int seed=42)
    {
        var host=w.Bodies.Find(b=>b.Id==hostId);
        double mass=host?.Mass??(type==Formation.Satellites?.001:1);
        double radius=host?.Radius??(type==Formation.Satellites?.001:.008);
        // The default distance leaves at least 256 coarse steps per orbit.
        double bound=Math.Cbrt(Math.Max(0,w.Law.G*mass)*Math.Pow(256*w.Dt/Math.Tau,2));
        double unit=Math.Max(Math.Max(bound*1.4,12*radius),.55*Math.Cbrt(mass));
        return type switch{
            Formation.Stars=>new(type,1,seed,unit*1.6,unit*8,.1,w.Planar?0:12),
            Formation.Planets=>new(type,5,seed,unit,unit*4,.08,w.Planar?0:6),
            Formation.Satellites=>new(type,3,seed,unit*.8,unit*2.6,.025,w.Planar?0:8),
            _=>new(type,128,seed,unit*1.3,unit*2.1,.045,w.Planar?0:4,1,true)
        };
    }
}

public sealed record AssemblyPreview(Body Primary,Body[] Members,int SourceId,Arrangement Recipe,
    double ShortestPeriod,double OuterExtent,double OriginalSize,double SuggestedSize)
{
    [JsonIgnore] public bool CreatesPrimary=>SourceId<0;
    internal void Apply(World w)
    {
        if(CreatesPrimary)w.Add(Primary.Copy());
        else{
            int i=w.Bodies.FindIndex(b=>b.Id==SourceId);
            if(i<0)throw new SimulationFault("所选中心天体已不存在。");
            w.Bodies[i]=Primary.Copy();
        }
        foreach(var b in Members)w.Add(b.Copy());
        w.LatestArrangement=Recipe;
    }
}

public static class SystemBuilder
{
    // A specified 32-bit sequence avoids differences in System.Random versions.
    private struct Generator(int seed)
    {
        private uint _state=unchecked((uint)seed);
        public double Draw()
        {
            uint k=unchecked(_state+=0x9E3779B9u);
            k=unchecked((k^(k>>16))*0x21F0AAADu);k=unchecked((k^(k>>15))*0x735A2D97u);
            return (k^(k>>15))*(1.0/4294967296.0);
        }
    }

    public static AssemblyPreview Preview(World w,int id,Arrangement recipe)
    {
        recipe.Validate();
        if(w.Tree||w.Law is not {Standard:true,P:2,Soft:0,G:>0,SignedPairs:false})
            throw new SimulationFault("建议轨道需要直接计算的牛顿引力。可在新的空白宇宙中组合。");
        if(w.Bodies.Count+recipe.Count+(w.Bodies.Count==0?1:0)>100000)
            throw new SimulationFault("组合后将超过十万颗天体，请减少数量。");
        var primary=w.Bodies.Find(b=>b.Id==id)?.Copy();
        int next=w.NextId;
        if(w.Bodies.Count==0){
            primary=Presets.NewBody(recipe.Type==Formation.Satellites?Kind.Gas:Kind.Star);
            primary.Id=next++;id=-1;
        }
        if(primary==null||primary.Mode!=Gravity.Mutual)
            throw new SimulationFault("请先在天体列表选择一颗参与双向引力的中心天体。");
        var rng=new Generator(recipe.Seed);
        var children=new List<Body>(recipe.Count);
        var fixedCenter=primary.R;var fixedVelocity=primary.U;
        double mass=primary.Mass,shortest=double.PositiveInfinity,max=0;
        for(int i=0;i<recipe.Count;i++){
            var type=recipe.Type;
            double f=recipe.Count==1?0:type==Formation.Belt?(i+rng.Draw())/recipe.Count:i/(recipe.Count-1d);
            double r=recipe.Inner*Math.Pow(recipe.Outer/recipe.Inner,f);
            double phase=rng.Draw()*Math.Tau,azimuth=rng.Draw()*Math.Tau;
            double inclination=(rng.Draw()*2-1)*recipe.TiltDegrees*Math.PI/180;
            double eccentricity=rng.Draw()*recipe.Eccentricity;
            double weight=rng.Draw();
            (Kind kind,double ratio,string label)=type switch{
                Formation.Stars=>(Kind.Star,.18+.67*weight,"伴星"),
                Formation.Satellites=>(Kind.Moon,1e-5+3e-4*weight,"卫星"),
                Formation.Belt=>(Kind.Asteroid,1e-11+1e-9*weight,"小行星"),
                _=>weight>.79?(Kind.Gas,.0003+.0006*weight,"气态行星"):
                   weight>.53?(Kind.Ice,.00005*weight,"冰行星"):
                   weight>.24?(Kind.Ocean,8e-6*weight,"海洋行星"):(Kind.Rock,1e-6+1e-5*weight,"岩石行星")
            };
            var body=Presets.NewBody(kind,label+" "+next);body.Id=next++;
            if(kind==Kind.Star)body.Color=weight>.52?"9ccaff":"ffe3ab";
            if(kind==Kind.Asteroid)body.Color=weight>.58?"eab586":"9aaecf";
            double newMass=primary.Mass*ratio*recipe.MassScale;
            body.Radius*=Math.Cbrt(newMass/body.Mass);body.Mass=newMass;
            body.Spin=(.2+2.5*rng.Draw())*(rng.Draw()<.12?-1:1);
            body.Tilt=rng.Draw()*.8;body.AxisAzimuth=azimuth;body.Phase=phase;
            body.Size=Math.Max(1,Math.Min(body.Size,r*(type==Formation.Belt?.007:.068)/body.Radius));
            if(recipe.Passive)body.Mode=Gravity.Passive;
            double combined=mass+(recipe.Passive?0:newMass);
            var pole=V.I.Rotate(V.K,azimuth);
            var direction=V.I.Rotate(V.K,phase);var tangent=V.K.Cross(direction);
            if(!w.Planar){direction=direction.Rotate(pole,inclination);tangent=tangent.Rotate(pole,inclination);}
            var separation=direction*r;
            var speed=tangent*Math.Sqrt(w.Law.G*combined*(1+eccentricity)/r);
            double share=recipe.Passive?0:newMass/combined;
            // Add the next partner around the subsystem barycentre, preserving
            // its original position and velocity. Existing external bodies are untouched.
            if(share!=0){
                primary.R-=separation*share;primary.U-=speed*share;
                foreach(var left in children){left.R-=separation*share;left.U-=speed*share;}
            }
            body.R=fixedCenter+separation*(1-share);body.U=fixedVelocity+speed*(1-share);
            double major=r/(1-eccentricity);
            shortest=Math.Min(shortest,Math.Tau*Math.Sqrt(major*major*major/(w.Law.G*combined)));
            body.Validate();
            mass=combined;children.Add(body);
        }
        primary.Validate();
        var existing=w.Bodies.Where(b=>b.Id!=id&&b.Mode==Gravity.Mutual).ToList();
        if((long)(existing.Count+1)*children.Count>5_000_000)
            throw new SimulationFault("相交预检量过大，请减少组合数量或改用较小的系统。");
        foreach(var item in children.Prepend(primary)){
            foreach(var other in existing)
                if((item.R-other.R).Length<=item.Radius+other.Radius)
                    throw new SimulationFault($"「{item.Name}」与「{other.Name}」重叠，请调整初始范围或种子。");
            if(item.Mode==Gravity.Mutual)existing.Add(item);
            max=Math.Max(max,(item.R-fixedCenter).Length);
        }
        double original=primary.Size;
        double space=children.Min(b=>(primary.R-b.R).Length);
        double suggested=Math.Max(1,.59*space/(primary.Radius*(primary.Rings?2.55:1)));
        if(recipe.FitPrimary)primary.Size=Math.Min(original,suggested);
        return new(primary,children.ToArray(),id,recipe,shortest,max,original,suggested);
    }
}

public sealed partial class World
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public Arrangement? LatestArrangement {get;set;}
}

public sealed partial class Experiment
{
    public void Compose(int hostId,Arrangement recipe)
    {
        var preview=SystemBuilder.Preview(Main,hostId,recipe);
        Edit(preview.Apply,$"组合{recipe.Label} · {preview.Primary.Name} + {recipe.Count} 颗 · 种子 {recipe.Seed}");
        View.Selected=preview.Primary.Id;
    }
}
