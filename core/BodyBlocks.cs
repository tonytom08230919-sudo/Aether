using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Aether.Physics;

// One converter per file. Large snapshots generally repeat tens of thousands
// of names, materials and masses. Write the first list verbatim, then only
// the changed properties and six little-endian IEEE doubles per object.
// A decoded list owns its bodies, even when it has an identical source list.
internal sealed class BodyBlocks : JsonConverter<List<Body>>
{
    private const int Threshold=2048,Bytes=6*sizeof(double);
    private readonly List<Body[]> _templates=[];
    private int _instances;
    private sealed record Patch(int Slot,Body Value);
    private sealed record Block(int Basis,byte[] State,Patch[] Edits);
    public bool Packed {get; private set;}
    private static bool Equal(double a,double b)=>BitConverter.DoubleToInt64Bits(a)==BitConverter.DoubleToInt64Bits(b);
    private static bool Matches(Body a,Body b)=>a.Id==b.Id&&a.Kind==b.Kind&&a.Surface==b.Surface&&a.Name==b.Name&&
        Equal(a.Mass,b.Mass)&&Equal(a.Radius,b.Radius)&&Equal(a.Size,b.Size)&&a.Color==b.Color&&Equal(a.Tilt,b.Tilt)&&
        Equal(a.Spin,b.Spin)&&Equal(a.Phase,b.Phase)&&Equal(a.AxisAzimuth,b.AxisAzimuth)&&a.Rings==b.Rings&&
        a.Mode==b.Mode&&a.Charge==b.Charge;
    private static void Vector(Span<byte> span,V v)
    {
        BinaryPrimitives.WriteDoubleLittleEndian(span,v.X);
        BinaryPrimitives.WriteDoubleLittleEndian(span[8..],v.Y);
        BinaryPrimitives.WriteDoubleLittleEndian(span[16..],v.Z);
    }
    private static V Vector(ReadOnlySpan<byte> s)=>new(BinaryPrimitives.ReadDoubleLittleEndian(s),
        BinaryPrimitives.ReadDoubleLittleEndian(s[8..]),BinaryPrimitives.ReadDoubleLittleEndian(s[16..]));
    public override void Write(Utf8JsonWriter writer,List<Body> bodies,JsonSerializerOptions options)
    {
        int n=bodies.Count;
        if(n>=Threshold){
            for(int j=_templates.Count-1;j>=0;j--){
                var basis=_templates[j];
                if(basis.Length!=n)continue;
                var edits=new List<Patch>();
                for(int i=0;i<n&&edits.Count<=n/8;i++)
                    if(!Matches(basis[i],bodies[i]))edits.Add(new(i,bodies[i]));
                if(edits.Count>n/8)continue;
                var state=new byte[n*Bytes];
                for(int i=0;i<n;i++){
                    Vector(state.AsSpan(i*Bytes),bodies[i].R);
                    Vector(state.AsSpan(i*Bytes+24),bodies[i].U);
                }
                JsonSerializer.Serialize(writer,new Block(j,state,[..edits]),options);
                return;
            }
        }
        var array=bodies.ToArray();
        if(n>=Threshold)_templates.Add(array);
        JsonSerializer.Serialize(writer,array,options);
    }
    private void Count(int n)
    {
        // Bound the object graph as well as the existing unpacked JSON limit.
        if(n>100000||(_instances+=n)>2_500_000)throw new InvalidDataException("工程中的天体快照过多，请精简已保留的分支。");
    }
    public override List<Body> Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options)
    {
        if(reader.TokenType==JsonTokenType.StartArray){
            var array=JsonSerializer.Deserialize<Body[]>(ref reader,options)??throw new JsonException();
            Count(array.Length);
            if(array.Length>=Threshold)_templates.Add(array);
            return [..array];
        }
        var block=JsonSerializer.Deserialize<Block>(ref reader,options)??throw new JsonException();
        if(block.Basis<0||block.Basis>=_templates.Count)throw new JsonException("无效的天体表。");
        var basis=_templates[block.Basis];
        int n=basis.Length;
        Count(n);Packed=true;
        if(block.State.Length!=n*Bytes||block.Edits.Length>n/8)throw new JsonException("天体状态长度不匹配。");
        var bodies=new List<Body>(n);
        int next=0;
        for(int i=0;i<n;i++){
            var b=next<block.Edits.Length&&block.Edits[next].Slot==i?block.Edits[next++].Value:basis[i].Copy();
            b.R=Vector(block.State.AsSpan(i*Bytes));b.U=Vector(block.State.AsSpan(i*Bytes+24));
            bodies.Add(b);
        }
        if(next!=block.Edits.Length)throw new JsonException("天体修订顺序不匹配。");
        return bodies;
    }
}
