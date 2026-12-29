using Aether.Physics;
using Godot;
namespace Aether;

public partial class Main
{
    private static readonly string[] Skies=["深空","青岚","紫雾","琥珀","无星云"];
    private void StudioPanel(float x,float y,float w)
    {
        var art=View.Art;
        Card(R(x,y,w,604));x+=18;w-=36;
        Section(x,y+30,"轨道艺术","star",Lilac);
        Symbol(R(x+w-33,y+13,34,34),"foldStudio","right","收起面板",()=>_foldRight=true);
        Segments(R(x,y+57,w,42),"studioPage",["轨迹","光影","导出"],_studioPage,n=>_studioPage=n);
        void Tune(float yy,string label,string id,double v,double min,double max,Action<double> set,Color c){
            Txt(label,x,y+yy,14,Soft);
            Right(Num(v,3),x+w,y+yy,14,c,100,_mono);
            void Apply(double n){set(n);ArtEdit();}
            Hit(R(x+w-93,y+yy-12,98,24),id+"Number",()=>Numeric(label,v,Apply,min,max,ParameterHint(id)),"单击输入精确数值");
            Slider(R(x+4,y+yy+10,w-8,23),id,v,min,max,u=>Apply(min+u*(max-min)),c);
        }
        if(_studioPage==0){
            Row(x,y+128,w,"轨迹着色",Mappings[View.ColorBy],"colorBy",()=>Modal("palette"),plain:true);
            var bar=R(x,y+151,w,12);
            if(View.ColorBy!=0){
                var g=Pigments();Gradient(bar,g.Low,g.Mid,g.High);
            }else{
                DrawRect(bar,Surface);
                for(int i=0;i<Math.Min(11,W.Bodies.Count);i++)
                    DrawCircle(bar.Position+new Vector2(8+23*i,6),5,W.Bodies[i].Ink());
            }
            Hit(R(x,y+145,w,23),"gradientBar",()=>Modal("palette"),GradientHints[View.ColorBy]);
            Row(x,y+191,w,"留存时长",View.TrailTime==0?"全部采样":Clock(View.TrailTime),"trail",()=>Numeric("留存时长  ·  "+Units.Time,
                View.TrailTime*Units.TimeFactor,v=>{View.TrailTime=v/Units.TimeFactor;View.ShowTracks=true;ArtEdit();},0,1e12,ParameterHint("trail")),plain:View.TrailTime==0);
            Segments(R(x,y+221,w,39),"blend",["柔墨","叠光","星点"],art.Enabled?art.Blend:-1,n=>{art.Blend=n;View.ShowTracks=true;ArtEdit();});
            Tune(289,"线宽","lineWidth",View.TrackWidth,.12,5,v=>View.TrackWidth=v,Blue);
            Tune(347,"不透明度","alpha",View.TrackAlpha,.01,1,v=>View.TrackAlpha=v,Sky);
            Tune(405,"尾部淡出","fade",art.Fade,0,1,v=>art.Fade=v,Lilac);
            Switch(x,y+465,"showTracks","显示已走轨迹",View.ShowTracks,()=>{View.ShowTracks=!View.ShowTracks;ArtEdit();},w);
            Switch(x,y+504,"soloTrack","仅看选中天体的轨迹",art.Isolate,()=>{
                if(!art.Isolate&&W.Tracks.All(t=>t.BodyId!=View.Selected)){Notice("请先选中有采样的天体，最多记录前 128 颗。");return;}
                art.Isolate=!art.Isolate;View.ShowTracks=true;ArtEdit();
            },w);
        }else if(_studioPage==1){
            Row(x,y+121,w,"星云背景",Skies[art.Sky],"skyKind",()=>{art.Sky=(art.Sky+1)%Skies.Length;ArtEdit();},plain:true);
            Tune(159,"天空总亮度","sky",View.Brightness,0,3,v=>View.Brightness=v,Sky);
            Tune(207,"背景星光","starlight",art.Stars,0,3,v=>art.Stars=v,Sky);
            Tune(255,"天体亮度","bodyLight",art.Light,0,4,v=>art.Light=v,Gold);
            Tune(303,"粒子光点","particleLight",art.ParticleLight,0,3,v=>art.ParticleLight=v,Blue);
            Tune(351,"辉光强度","glow",View.Glow,0,3,v=>View.Glow=v,Lilac);
            Tune(399,"视觉尺寸","bodyScale",View.BodyScale,.05,3,v=>{View.TrueSize=false;View.BodyScale=v;},Gold);
            Switch(x,y+452,"orbitCamera","相机环绕",View.AutoOrbit&&!View.Ortho,()=>{
                bool next=!View.AutoOrbit||View.Ortho;
                if(View.Ortho)CameraMode(false);
                View.AutoOrbit=next;ArtEdit();
            },w);
            Tune(494,"环绕角速度  rad/s","orbitRate",art.OrbitRate,-1,1,v=>art.OrbitRate=v,Blue);
        }else{
            ExportPanel(x,y,w);return;
        }
        Stroke(x,y+535,x+w,y+535,Line);
        Button(R(x,y+550,w*.48f,38),"expose","长曝光",()=>{
            View.TrailTime=0;View.ShowTracks=true;View.ShowPrediction=false;View.ShowGrid=false;
            View.TrackWidth=1.18;View.Glow=1.55;View.ColorBy=1;View.TrackAlpha=.57;art.Blend=1;art.Fade=.28;
            ArtEdit();Notice("正在显示全部已留存采样。「导出」也可以让副本向前曝光。",4);
        },icon:"clock");
        Button(R(x+w*.52f,y+550,w*.48f,38),"watch","沉浸",Immersive,icon:"eye");
    }
    private void ExportPanel(float x,float y,float w)
    {
        var f=Sizes[_photoSize];
        Row(x,y+132,w,"画幅",f.Caption,"sizePhoto",PreviewPhoto,plain:true);
        Right(f.Width+" × "+f.Height+"   PNG",x+w,y+162,13,Sky,w,_mono);
        Row(x,y+201,w,"向前曝光",_exposure==0?"仅当前帧":Clock(_exposure),"advanceStill",()=>Numeric("向前曝光   ·   "+Units.Time,
            _exposure*Units.TimeFactor,z=>_exposure=z/Units.TimeFactor,0,2000000*W.Dt*Units.TimeFactor,
            "仅静帧。让副本按当前步长向前演化，最多 200 万步，叠加全部已留存的轨迹。0 表示当前画面。"),plain:_exposure==0);
        Button(R(x,y+231,w,39),"previewFrame","预览画幅与曝光",PreviewPhoto,true,"eye");
        Stroke(x,y+292,x+w,y+292,Line);
        Row(x,y+318,w,"视频时长",_seconds+" s","duration",()=>Numeric("视频时长  ·  秒",_seconds,v=>_seconds=(int)Math.Round(v),1,60,"每秒 30 帧。按 Esc 或文件达到 2.1 GB 时提前结束并保留已录帧。"));
        var size=FilmSize();
        Switch(x,y+353,"nativePixels","按图片原尺寸录制",_nativePixels,()=>_nativePixels=!_nativePixels,w);
        Switch(x,y+390,"filmLoop","定格环绕一整圈",_filmLoop,()=>_filmLoop=!_filmLoop,w);
        Right(size.X+" × "+size.Y+"   ·   30 fps   AVI",x+w,y+424,13,Sky,w,_mono);
        string mode=_filmLoop?"冻结副本，首尾衔接。":"副本每秒演化 "+Clock(_sim.Speed,4)+"。";
        TextBlock(mode+"静音 MJPEG。按 Esc 或达到 2.1 GB 时提前停止并保留已录帧。",x,y+456,w,13,Soft,21,4);
        Button(R(x,y+534,w*.48f,40),"still","导出图片",Photo,primary:true);
        Button(R(x+w*.52f,y+534,w*.48f,40),"film","录制视频",Record,icon:"camera");
        if(Hover(R(x,y+583,w,21)))DrawLine(new(x+77,y+600),new(x+w-77,y+600),Sky,1);
        var link=R(x,y+578,w,23);
        Mid("打开导出文件夹",link,13,Sky);Hit(link,"artFiles",()=>Reveal(Exports));
    }
    private void FrameDialog()
    {
        var (x,y,w)=Dialog("取景与曝光",998,690,"取景框直接显示独立相机的缩略图。返回后可用滚轮调节远近，按住 Shift 拖动调整位置。");
        const int side=214;
        float cw=w-side-30,top=y+99;
        var f=Sizes[_photoSize];
        float scale=Math.Min(cw/f.Width,481f/f.Height);
        var region=R(x+(cw-f.Width*scale)/2,top+(481-f.Height*scale)/2,f.Width*scale,f.Height*scale);
        Box(R(x,top,cw,481),new Color("060c17"),11,Edge);
        if(_framePreview!=null)DrawTextureRect(_framePreview,region,false);
        DrawRect(region,Alpha(Sky,.24f),false,1);
        if(_thirds)for(int k=1;k<3;k++){
            float a=region.Position.X+region.Size.X*k/3,b=region.Position.Y+region.Size.Y*k/3;
            Stroke(a,region.Position.Y,a,region.End.Y,Alpha(Starlight,.54f));
            Stroke(region.Position.X,b,region.End.X,b,Alpha(Starlight,.54f));
        }
        float right=x+w-side;
        for(int i=0;i<Sizes.Length;i++){
            int n=i;
            Button(R(right,top+i*45,side,38),"frame"+i,Sizes[i].Caption,()=>{_photoSize=n;PreviewPhoto();},i==_photoSize);
        }
        Switch(right,top+Sizes.Length*45+21,"portraitFit","竖幅拉远镜头",_portraitFit,()=>{_portraitFit=!_portraitFit;PreviewPhoto();},side);
        Switch(right,top+Sizes.Length*45+62,"thirds","九宫格辅助线",_thirds,()=>_thirds=!_thirds,side);
        TextBlock("辅助线只在预览中显示。竖幅拉远镜头可为轨道留出空间。",right,y+520,side,13,Dim,21,3);
        Txt(f.Width+" × "+f.Height+"    ·    "+(_exposure==0?"当前帧":"曝光至 "+Clock(_previewEnd,8)),x,y+629,15,Soft,cw-168);
        Button(R(x+cw-142,y+607,142,43),"backToArt","返回调整",Dismiss);
        Button(R(right,y+607,side,43),"saveFrame","导出这张图片",Photo,primary:true);
    }
}
