using System.Diagnostics;
using Godot;
using Aether.Physics;
namespace Aether;
public partial class Main
{
    private static readonly string[] Mappings=["天体原色","时间","速率","加速度","相对比能","距首星距离","循环色"];
    private static readonly (int Width,int Height,string Caption)[] Sizes=[
        (3840,2160,"桌面 4K"),(2160,3840,"手机 4K"),(1920,1080,"桌面 1080p"),(1080,1920,"手机 1080p"),
        (2560,1440,"桌面 1440p"),(2880,2880,"方形 1∶1"),(5040,2160,"超宽 21∶9")];
    private int _photoSize,_seconds=6,_studioPage;
    private bool _slave,_recording,_cancelExport,_previewFrame,_returnHidden;
    private bool _portraitFit=true,_thirds,_filmLoop,_nativePixels,_atLimit;
    private double _flatYaw,_startYaw;
    private ImageTexture? _framePreview;
    private Main? _offscreen;
    private SubViewport? _cameraView;
    private int _warmup;
    private string _exportName="",_partialName="";
    private Film? _film;
    private const int Fps=30;
    private double _exportEpoch,_advanceTo,_exposure,_previewEnd;
    private Vector2I FilmSize()=>_nativePixels?new(Sizes[_photoSize].Width,Sizes[_photoSize].Height):
        _photoSize switch{1 or 3=>new(1080,1920),5=>new(1080,1080),6=>new(2520,1080),_=>new(1920,1080)};
    private void Photo()=>StartExport(false);
    private void PreviewPhoto()=>StartExport(false,true);
    private void Record()=>StartExport(true);
    private void StartExport(bool video,bool preview=false)
    {
        if(_cameraView!=null)return;
        if(_creating!=null){Notice("请先完成放置。");return;}
        if(video&&!_filmLoop&&_sim.Speed/W.Dt/Fps>20000){Notice("每帧计算量过大，请降低模拟速度再导出。",5);return;}
        if(!video&&_exposure/W.Dt>2000000.001){Notice("曝光时长超出 200 万步，请缩短。",5);return;}
        var f=Sizes[_photoSize];
        var size=video?FilmSize():new Vector2I(f.Width,f.Height);
        _recording=video;_previewFrame=preview;_cancelExport=false;_returnHidden=_hide;
        _atLimit=false;_exportEpoch=W.Time;_startYaw=View.Yaw;
        _advanceTo=_exportEpoch+(video?0:_exposure);
        _partialName="";
        if(!preview){
            _exportName=Path.Combine(Exports,SafeName(_sim.Title)+" "+Stamp+(video?".avi":".png"));
            _partialName=_exportName+"."+Guid.NewGuid().ToString("N")+".part";
        }
        var s=new Experiment{Now=new(){Worlds=_sim.Worlds.Select(g=>g.Copy()).ToArray()},Active=_sim.Active,View=View.Copy(),Units=Units.Copy(),Speed=_sim.Speed,Scenario=_sim.Scenario};
        if(!video&&_exposure>0){s.View.TrailTime=0;s.View.ShowTracks=true;s.View.ShowPrediction=false;}
        if(_portraitFit&&size.Y>size.X){
            double zoom=1.07*size.Y/size.X;
            s.View.Span*=zoom;s.View.PlaneSpan*=zoom;
        }
        _workLabel=video?"准备视频画面…":"正在渲染 "+size.X+" × "+size.Y+"…";Modal("busy");
        try{
            if(video)_film=new Film(_partialName,size.X,size.Y,Fps);
            _cameraView=new SubViewport{Name="ExportCamera",Size=size,OwnWorld3D=true,RenderTargetUpdateMode=SubViewport.UpdateMode.Always};
            AddChild(_cameraView);
            _offscreen=new Main{_slave=true,_sim=s,_hide=true,Size=new Vector2(size.X,size.Y)};
            _cameraView.AddChild(_offscreen);
            _warmup=4;
        }catch(Exception e){FinishFilm(e.Message);}
    }
    private void OffscreenReady()
    {
        ProcessMode=ProcessModeEnum.Disabled;MouseFilter=MouseFilterEnum.Ignore;
        _ui=Math.Max(1,Math.Min(Size.X,Size.Y)/940f);_width=Size.X/_ui;_height=Size.Y/_ui;
        _cosmos=new Cosmos(this);RedrawExport();
    }
    private void RedrawExport()
    {
        _q.Sync(_sim,new(_width,_height),_paneReference,flatYaw:_flatYaw);UpdateCosmos();QueueRedraw();
    }
    private bool AdvanceExposure()
    {
        var s=_offscreen!._sim;var w=s.Main;
        if(w.Time+w.Dt>_advanceTo)return true;
        long begin=Stopwatch.GetTimestamp();
        while(w.Time+w.Dt<=_advanceTo){
            if(w.Time+w.Dt<=w.Time)throw new SimulationFault("该时刻无法分辨当前步长，请调整步长。");
            Timeline.Advance(s.Worlds);
            // Large worlds must still respond to Esc inside an individual
            // frame. Only draw when the requested fixed-step boundary is ready.
            if(Stopwatch.GetElapsedTime(begin).TotalMilliseconds>=7&&w.Time+w.Dt<=_advanceTo){
                if(!_recording)_workLabel="副本曝光   "+Num(100*(w.Time-_exportEpoch)/_exposure,3)+" %    ·    Esc 取消";
                return false;
            }
        }
        _offscreen.RedrawExport();
        return false;
    }
    private void UpdateStudio(double delta)
    {
        if(_cameraView==null||_offscreen==null)return;
        if(_cancelExport){FinishFilm();return;}
        try{
            if(!AdvanceExposure())return;
            if(_warmup>0){_warmup--;return;}
            using var img=_cameraView.GetTexture().GetImage();
            if(_previewFrame){
                _previewEnd=_offscreen.W.Time;
                var factor=Math.Min(1260d/img.GetWidth(),950d/img.GetHeight());
                img.Resize((int)Math.Round(img.GetWidth()*factor),(int)Math.Round(img.GetHeight()*factor),Image.Interpolation.Lanczos);
                _framePreview?.Dispose();_framePreview=ImageTexture.CreateFromImage(img);
                FinishFilm();return;
            }
            if(!_recording||_film==null){
                var err=img.SavePng(_partialName);
                if(err!=Error.Ok)throw new IOException("无法写入 PNG   "+err);
                FinishFilm();return;
            }
            if(img.GetFormat()!=Image.Format.Rgb8)img.Convert(Image.Format.Rgb8);
            var frame=img.SaveJpgToBuffer(.95f);
            if(!_film.Fits(frame.Length)){_atLimit=true;FinishFilm();return;}
            _film.Frame(frame);
            int frames=_seconds*Fps;
            if(_film.Count>=frames){FinishFilm();return;}
            _workLabel=$"导出视频     {_film.Count} / {frames} 帧     ·     Esc 停止";
            var s=_offscreen._sim;
            if(_filmLoop){
                // Sample a complete turn on [0, 2π). Omitting the repeated
                // endpoint keeps the wrap interval exactly one frame long.
                double rotation=(s.View.Art.OrbitRate<0?-1:1)*Math.Tau*_film.Count/frames;
                if(s.View.Ortho)_offscreen._flatYaw=rotation;
                else s.View.Yaw=_startYaw+rotation;
                _offscreen.RedrawExport();return;
            }
            _advanceTo=_exportEpoch+_film.Count*s.Speed/Fps;
            if(s.View.AutoOrbit&&!s.View.Ortho)s.View.Yaw+=s.View.Art.OrbitRate/Fps;
            if(AdvanceExposure())_offscreen.RedrawExport();
        }catch(Exception e){FinishFilm(e.Message);}
    }
    private void FinishFilm(string error="")
    {
        bool stopped=_cancelExport,frames=_film is {Count:>0},preview=_previewFrame;
        _cameraView?.QueueFree();_cameraView=null;_offscreen=null;_recording=_previewFrame=false;
        try{
            _film?.Dispose();
            if(!preview&&error==""&&(!stopped||frames))File.Move(_partialName,_exportName);
        }catch(Exception e){error=e.Message;}
        finally{
            _film=null;
            if(_partialName!="")try{File.Delete(_partialName);}catch(IOException){}catch(UnauthorizedAccessException){}
            _partialName="";
        }
        if(preview&&!stopped&&error==""){_modal="frame";_dirty=true;return;}
        _modal="";Dismiss();_hide=_returnHidden;
        if(error!="")Notice("导出中止   "+error,7);
        else if(_atLimit)Notice("达到 2.1 GB 文件上限。已保留已录帧，请缩短时长或降低分辨率。",8);
        else if(stopped&&!frames)Notice("已取消导出，原场景保持不变。");
        else Notice((stopped?"已保留已录帧   ":"已导出   ")+_exportName,7);
    }
    private void ReleaseStudio()
    {
        _plateStop?.Cancel();
        _film?.Dispose();_film=null;
        _framePreview?.Dispose();_framePreview=null;
        foreach(var texture in _thumbnails.Values)texture.Dispose();
        _thumbnails.Clear();
    }
}
