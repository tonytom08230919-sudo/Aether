using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Aether.Physics;

public sealed record ProjectCard(string Title,string Scenario,string Category,int Bodies,double Time,int Timelines,bool Planar,bool Solved,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] long? Step=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] long? EndStep=null);

public static class ProjectFile
{
    private static readonly byte[] Signature="AETHER01\n"u8.ToArray();
    private const int MaxUnpacked=192*1024*1024;
    private static readonly JsonSerializerOptions Settings=new(){MaxDepth=48,ReadCommentHandling=JsonCommentHandling.Disallow,
        NumberHandling=JsonNumberHandling.Strict,UnmappedMemberHandling=JsonUnmappedMemberHandling.Skip};
    // A compact display hint for the shelf only. Opening, copying and testing
    // still validate the complete state and derive a fresh card from it.
    public static ProjectCard? Peek(string path)
    {
        try{
            using var file=File.OpenRead(path);
            Span<byte> magic=stackalloc byte[9];file.ReadExactly(magic);
            if(!magic.SequenceEqual(Signature))return null;
            using var zip=new GZipStream(file,CompressionMode.Decompress);
            Span<byte> prefix=stackalloc byte[4096];
            int n=zip.ReadAtLeast(prefix,prefix.Length,throwOnEndOfStream:false);
            var reader=new Utf8JsonReader(prefix[..n],false,default);
            if(!reader.Read()||reader.TokenType!=JsonTokenType.StartObject||!reader.Read()||
               reader.TokenType!=JsonTokenType.PropertyName||!reader.ValueTextEquals("Card"u8)||!reader.Read())return null;
            var card=JsonSerializer.Deserialize<ProjectCard>(ref reader);
            return card is {Title.Length:<=200,Scenario.Length:<=128,Category.Length:<=24,Bodies:>=0 and <=100000,
                Timelines:>=1 and <=17}&&double.IsFinite(card.Time)&&
                (card.Step==null&&card.EndStep==null||card.Step>=0&&card.EndStep>=card.Step)?card:null;
        }catch(Exception e)when(e is JsonException or IOException or InvalidDataException or UnauthorizedAccessException){return null;}
    }
    public static void Save(string path,Experiment exp,string? title=null)
    {
        exp=exp.ForStorage(title);
        exp.Validate();
        string dir=Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(dir);
        string tmp=Path.Combine(dir,$".aether-{Guid.NewGuid():N}.tmp");
        try{
            using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                file.Write(Signature);
                using(var zip=new GZipStream(file,CompressionLevel.Fastest,true))
                    JsonSerializer.Serialize(zip,exp,new JsonSerializerOptions(Settings){Converters={new BodyBlocks()}});
                file.Flush(true);
            }
            _=Read(tmp);
            if(File.Exists(path))File.Replace(tmp,path,path+".previous",true);
            else File.Move(tmp,path);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    public static Experiment Read(string path)
    {
        try{
            using var file=File.OpenRead(path);
            Span<byte> magic=stackalloc byte[9];file.ReadExactly(magic);
            if(!magic.SequenceEqual(Signature))throw new InvalidDataException("不是可读取的 Aether 工程。");
            using var zip=new GZipStream(file,CompressionMode.Decompress);
            using var mem=new MemoryStream();byte[] bytes=new byte[65536];
            int n;while((n=zip.Read(bytes))>0){
                if(mem.Length+n>MaxUnpacked)throw new InvalidDataException("此工程展开后超过 192 MiB。");
                mem.Write(bytes,0,n);
            }
            // AETHER01 stores one gzip member. GZipStream may return valid JSON
            // even when the sender lost the last few bytes of its footer.
            file.Position=file.Length-4;
            Span<byte> size=stackalloc byte[4];
            file.ReadExactly(size);
            if(BinaryPrimitives.ReadUInt32LittleEndian(size)!=mem.Length)
                throw new InvalidDataException("工程尾部损坏或传输不完整，请重新复制文件。");
            var blocks=new BodyBlocks();
            var result=JsonSerializer.Deserialize<Experiment>(mem.GetBuffer().AsSpan(0,(int)mem.Length),
                new JsonSerializerOptions(Settings){Converters={blocks}})??throw new InvalidDataException("空文件。");
            if(result.Format<5&&(result.Cursor!=null||result.Branches.Append(result.Now).Any(t=>
                t.Frames.Concat(t.BeforeEdits).Concat(t.BeforeImpacts).SelectMany(c=>c.Worlds)
                    .Concat(t.Worlds).Any(w=>w.Watch!=null))))
                throw new InvalidDataException("旧工程不能包含新版回放指针或自选观测对象。");
            if(result.Format<4&&(blocks.Packed||result.Branches.Append(result.Now).Any(t=>
                t.Frames.Concat(t.BeforeEdits).Concat(t.BeforeImpacts).SelectMany(c=>c.Worlds)
                    .Concat(t.Worlds).Any(w=>w.Quadrupole))))
                throw new InvalidDataException("旧版工程包含不相容的树算法或快照。");
            if(result.Format==1){
                // v1 had no stable lineage. Give each saved track a distinct
                // identity without inferring parents that were never stored.
                int line=1;
                foreach(var branch in result.Branches)branch.Line=line++;
                result.Now.Line=line++;result.NextLine=line;result.Format=2;
            }
            if(result.Format==2&&result.Model=="power-vv1"){
                // Rewinding or resuming a velocity-dependent formula must not
                // implicitly switch the user's past trajectory to a new solver.
                foreach(var line in result.Branches.Append(result.Now)){
                    var checkpoints=line.Frames.Concat(line.BeforeEdits).Concat(line.BeforeImpacts);
                    foreach(var world in checkpoints.SelectMany(c=>c.Worlds).Concat(line.Worlds)){
                        if(world.Law.Pairs.Length!=0||world.Law.Extras.Length!=0||world.Orbit.Work!=null)
                            throw new InvalidDataException("旧版工程包含不相容的定律。");
                        world.Law.LegacyVelocity=world.Law.UsesSpeed;
                    }
                }
                result.Format=3;
                result.Model=Experiment.CurrentModel;
            }
            if(result.Format==3&&result.Model==Experiment.CurrentModel){
                if(result.Branches.Append(result.Now).Any(t=>t.Trial!=null))
                    throw new InvalidDataException("旧版工程不能包含新版挑战时间线。");
                if(result.OldChallenge is {} old){
                    // The previous global challenge did not store the starting
                    // snapshot or the actions. Never infer them on migration.
                    result.Now.Trial=old.AsLegacy();result.OldChallenge=null;
                }
                result.Format=4;
            }
            if(result.Format==4&&result.Model==Experiment.CurrentModel)result.Format=Experiment.CurrentFormat;
            result.Validate();result.RestoreCursor();return result;
        }catch(Exception e)when(e is JsonException or ArgumentException or NullReferenceException or IndexOutOfRangeException or EndOfStreamException){
            throw new InvalidDataException("工程不完整、损坏或格式不受支持。",e);
        }
    }
    public static void ExportCsv(string path, Experiment experiment,double from=double.NegativeInfinity,double to=double.PositiveInfinity)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var f=new StreamWriter(path,false,new UTF8Encoding(true));
        f.WriteLine("group,p,G,r0_L,step_T,time_T,x_L,y_L,z_L,vx_L_T,vy_L_T,vz_L_T,energy_ML2_T2,angular_ML2_T,momentum_ML_T,energy_error,metres_per_L,kg_per_M,seconds_per_T,center_x_L,center_y_L,center_z_L,drift_x_L_T,drift_y_L_T,drift_z_L_T,tree,opening,soft_L,origin_id,target_id");
        foreach(var w in experiment.Worlds){
            bool hasCenter=w.SourceCount>0;
            foreach(var sample in w.Orbit.Series.Where(s=>s.Time>=from&&s.Time<=to)){
                var s=sample;var u=experiment.Units;
                var number=w.Name[0]-'A'+1;
                V? relative=w.Bodies.Count>=2?s.R:null,velocity=w.Bodies.Count>=2?s.U:null;
                V? center=hasCenter?s.Center:null,drift=hasCenter?s.Drift:null;
                var values=new double?[]{number,w.Law.P,w.Law.G,w.Law.R0,s.Step>0?s.Step:w.Dt,s.Time,
                    relative?.X,relative?.Y,relative?.Z,velocity?.X,velocity?.Y,velocity?.Z,
                    w.HasEnergy?s.Energy:null,s.Angular,s.Momentum,w.HasEnergy?s.Error:null,u.Meters,u.Kilograms,u.Seconds,
                    center?.X,center?.Y,center?.Z,drift?.X,drift?.Y,drift?.Z,w.Tree?1:0,w.Tree?w.Opening:null,w.Law.Soft,w.PairOrigin?.Id,w.PairTarget?.Id};
                f.WriteLine(string.Join(",",values.Select(v=>v?.ToString("R",CultureInfo.InvariantCulture)??"")));
            }
        }
        using var events=new StreamWriter(Path.ChangeExtension(path,"peri.csv"),false,new UTF8Encoding(true));
        events.WriteLine("group,p,peri_number,time_T,peri_L,speed_L_T,drift_degrees");
        foreach(var w in experiment.Worlds){
            int group=w.Name[0]-'A'+1;
            foreach(var e in w.Orbit.Peri.Where(e=>e.Time>=from&&e.Time<=to))
                events.WriteLine(FormattableString.Invariant($"{group},{w.Law.P:R},{e.N},{e.Time:R},{e.Distance:R},{e.Speed:R},{e.Angle*180/Math.PI:R}"));
        }
    }
}
