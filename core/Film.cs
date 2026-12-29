using System.Text;
namespace Aether.Physics;

// Seekable RIFF AVI 1.0 with independently decodable MJPEG frames and an idx1 index.
public sealed class Film : IDisposable
{
    private readonly BinaryWriter _writer;
    private readonly List<(uint Pos,uint Bytes)> _frames=[];
    private readonly long _total,_length,_movi;
    private bool _closed;
    public int Count=>_frames.Count;
    private long Position=>_writer.BaseStream.Position;
    private void Tag(string tag)=>_writer.Write(Encoding.ASCII.GetBytes(tag));
    private void U(int value)=>_writer.Write(value);
    private void Patch(long offset,int value){
        long last=Position;_writer.Seek(checked((int)offset),SeekOrigin.Begin);U(value);_writer.Seek(checked((int)last),SeekOrigin.Begin);
    }
    private long List(string name){Tag("LIST");long pos=Position;U(0);Tag(name);return pos;}
    private void EndList(long pos)=>Patch(pos,checked((int)(Position-pos-4)));
    public Film(string file,int width,int height,int fps)
    {
        _writer=new BinaryWriter(new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.Read));
        Tag("RIFF");U(0);Tag("AVI ");
        var hdr=List("hdrl");
        Tag("avih");U(56);U((int)Math.Round(1e6/fps));U(0);U(0);U(16);
        _total=Position;U(0);U(0);U(1);U(width*height*3);U(width);U(height);
        for(int i=0;i<4;i++)U(0);
        var stream=List("strl");
        Tag("strh");U(56);Tag("vids");Tag("MJPG");U(0);U(0);U(0);U(1);U(fps);U(0);
        _length=Position;U(0);U(width*height*3);U(-1);U(0);
        U(0);_writer.Write((short)width);_writer.Write((short)height);
        Tag("strf");U(40);U(40);U(width);U(height);_writer.Write((short)1);_writer.Write((short)24);
        Tag("MJPG");U(width*height*3);U(0);U(0);U(0);U(0);
        EndList(stream);EndList(hdr);_movi=List("movi");
    }
    public bool Fits(int length)=>Position+length<=2_100_000_000;
    public void Frame(byte[] jpeg)
    {
        if(!Fits(jpeg.Length))throw new IOException("视频已达到单文件上限，请缩短时长。");
        var pos=Position;
        Tag("00dc");U(jpeg.Length);_writer.Write(jpeg);if((jpeg.Length&1)!=0)_writer.Write((byte)0);
        _frames.Add(((uint)(pos-_movi-4),(uint)jpeg.Length));
    }
    public void Dispose(){
        if(_closed)return;_closed=true;
        try{
            EndList(_movi);
            Tag("idx1");U(_frames.Count*16);
            foreach(var frame in _frames){Tag("00dc");U(16);_writer.Write(frame.Pos);_writer.Write(frame.Bytes);}
            Patch(4,checked((int)Position-8));Patch(_total,Count);Patch(_length,Count);_writer.Flush();
        }finally{_writer.Dispose();}
    }
}
