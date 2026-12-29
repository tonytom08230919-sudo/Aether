using Aether.Physics;
using Godot;
namespace Aether;

public partial class Main
{
    private IEnumerable<int> Turntable()
    {
        string id=Arg("scene","orbits");if(id=="haven")id="orbits";
        Load(Presets.Art(id));View.AutoOrbit=false;
        _seconds=int.TryParse(Arg("duration"),out var n)?Math.Clamp(n,2,30):20;
        int frames=_seconds*Fps;_photoSize=0;
        yield return 5;Click("studioPage2");yield return 4;Click("nativePixels");yield return 3;
        Click("filmLoop");yield return 4;Still("loop-panel");
        var before=W.Copy();double yaw=View.Yaw;
        Click("film");yield return 1;
        int count=0;double maxError=0;bool same=true;
        while(_modal=="busy"){
            if(_film!=null&&_offscreen!=null){
                count=Math.Max(_film.Count,count);var s=_offscreen;
                same&=s.W.Time==W.Time&&s.W.Steps==W.Steps;
                double angle=View.Ortho?s._flatYaw:s.View.Yaw-yaw;
                maxError=Math.Max(maxError,Math.Abs(angle-Math.Tau*_film.Count/frames));
            }
            yield return 1;
        }
        AssertUi(count==frames-1&&same&&maxError<1e-12&&yaw==View.Yaw&&!_atLimit&&File.Exists(_exportName),"one complete angular cycle at fixed physical time");
        Same([before],[W],"native loop leaves source untouched");
        File.Copy(_exportName,Path.Combine(_outputDir,"loop.avi"),true);
        Evidence("turn",new{id,frames,fps=Fps,seconds=_seconds,h=FilmSize().Y,w=FilmSize().X,frozen=W.Time,maxError,anglePerFrame=Math.Tau/frames});
    }
    private IEnumerable<int> GalleryProof()
    {
        var rows=new List<object>();
        int size=Arg("scene") switch{"large"=>0,"portrait"=>1,"panorama"=>6,_=>2};
        foreach(var p in Presets.Plates){
            if(Arg("scene") is not ("haven" or "large" or "portrait" or "panorama")&&Arg("scene")!=p.Id)continue;
            var s=Presets.Art(p.Id);
            Load(s);_page=Page.Studio;_hide=true;View.AutoOrbit=false;
            _photoSize=size;
            var before=W.Copy();
            yield return 8;
            if(UseRibbons&&View.ShowTracks){
                int checkedPoints=0;
                foreach(var tr in W.Tracks)for(int n=0;n<tr.Points.Count;n++){
                    var sample=tr.Points[n];
                    bool ok=HistoricFrame(sample,n,out var direct);
                    if(RibbonPosition(sample,n,out var actual)!=ok||ok&&actual!=direct)throw new InvalidDataException("历史坐标缓存与无缓存结果不一致。");
                    checkedPoints++;
                }
                AssertUi(checkedPoints>0,p.Title+" every cached frame equals the full transform");
            }
            Still(p.Id+"-live");
            Photo();yield return 1;
            while(_modal=="busy")yield return 1;
            string path=Path.Combine(_outputDir,p.Id+".png");
            File.Copy(_exportName,path,true);
            using(var img=Image.LoadFromFile(path)){
                AssertUi(img.GetWidth()==Sizes[size].Width&&img.GetHeight()==Sizes[size].Height,p.Title+" full canvas");
                img.Resize(size==1?270:480,size==1?480:(int)Math.Round(480d*img.GetHeight()/img.GetWidth()),Image.Interpolation.Lanczos);
                var result=img.SaveJpg(Path.Combine(_outputDir,p.Id+".jpg"),.955f);
                AssertUi(result==Error.Ok,p.Title+" gallery proof");
            }
            rows.Add(new{p.Id,p.Title,W.Time,W.Steps,W.Dt,p.Physics,count=W.Bodies.Count,sources=W.SourceCount,
                points=W.Tracks.Sum(t=>t.Points.Count),view=View.Copy()});
            Same([before],[W],p.Title+" isolated from the renderer");
            _toast="";yield return 3;
        }
        AssertUi(rows.Count>0,"valid plate id");Evidence("plates",rows);
    }
}
