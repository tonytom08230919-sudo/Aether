using Godot;
using Aether.Physics;

namespace Aether;

public partial class Main
{
    private readonly Dictionary<string,ImageTexture> _thumbnails=[];
    private CancellationTokenSource? _plateStop;
    private int _plate;
    private ViewSettings? _artBefore;
    private Plate? CurrentPlate=>Presets.Plates.FirstOrDefault(p=>_sim.Scenario=="art-"+p.Id);
    private static readonly string[] GradientHints=[
        "每条轨迹采用天体本色。多组对照时用组色区分。",
        "左边是留存窗口的起点，右边是现在。只改变着色，不改变时间。",
        "按惯性系速率着色。近心点通常更快。增益越高，越早到达亮端。",
        "按采样时的加速度大小着色。拉低增益可以看清强引力区的细节。",
        "相对首颗天体的单位质量动能与可用势能之和。无势能时仅有动能，不代表全系统总能量。",
        "按与首颗天体的三维距离着色。左近右远，改变增益可以突出内圈或外圈。",
        "按天体编号和时间循环取色，仅用于辨认轨迹。"];
    private ImageTexture Miniature(Plate plate)
    {
        if(_thumbnails.TryGetValue(plate.Id,out var tile))return tile;
        using var stream=typeof(Main).Assembly.GetManifestResourceStream("plates/"+plate.Id+".jpg")
            ??throw new IOException("作品预览未打包。");
        byte[] bytes=new byte[stream.Length];stream.ReadExactly(bytes);
        using var pic=new Image();
        if(pic.LoadJpgFromBuffer(bytes)!=Error.Ok)throw new IOException("作品预览不可用。");
        return _thumbnails[plate.Id]=ImageTexture.CreateFromImage(pic);
    }
    private void OpenPlates()
    {
        if(_creating!=null){Notice("请先完成放置。");return;}
        if(CurrentPlate is {} active)_plate=Array.IndexOf(Presets.Plates,active);
        Modal("plates");
    }
    private void PlateBrowser()
    {
        var (x,y,w)=Dialog("轨道作品集",1004,728,"每张图都从演化记录中绘制。选一幅作品，再决定从什么时候开始。打开新场景前会自动保存修改。");
        float card=(w-32)/3,photo=card*9/16;
        for(int i=0;i<Presets.Plates.Length;i++){
            var p=Presets.Plates[i];int n=i;
            float a=x+i%3*(card+16),b=y+102+i/3*229;
            var r=R(a,b,card,photo+42);
            bool on=_plate==i;
            Box(r.Grow(3),on?Highlight:Surface,6,on?Blue:Hover(r)?Sky:Edge);
            DrawTextureRect(Miniature(p),R(a,b,card,photo),false);
            Txt(p.Title,a+12,b+photo+21,16,on?Blue:TextInk,100,HorizontalAlignment.Left,_bold);
            Right(p.Planar?"二维":"三维",a+card-12,b+photo+21,13,Dim,68);
            Hit(r,"plate"+n,()=>_plate=n,p.Physics);
        }
        var choice=Presets.Plates[_plate];
        Txt(choice.Physics,x,y+576,16,Lilac,w-140,HorizontalAlignment.Left,_bold);
        Right("约 "+Num(choice.Exposure)+" T",x+w,y+576,14,Sky,140,_mono);
        Txt(choice.Note,x,y+610,15,Soft,w);
        Stroke(x,y+635,x+w,y+635,Line);
        Button(R(x,y+659,203,43),"styleOnly","只借用配色与光效",BorrowStyle,icon:"tune",hint:"应用到当前实验，保留相机、轨迹时长、天体与历史。");
        Button(R(x+w-338,y+659,148,43),"originArt","从起点观察",()=>LoadPlate(false),icon:"clock");
        Button(R(x+w-174,y+659,174,43),"openArt","打开这幅作品",()=>LoadPlate(true),icon:"arrow",primary:true);
    }
    private void BorrowStyle()
    {
        var sample=Presets.Art(Presets.Plates[_plate].Id,false).View;
        Dismiss(false);Navigate(Page.Studio);_artBefore=View.Copy();
        View.Art=sample.Art.Copy();View.ColorBy=sample.ColorBy;View.Glow=sample.Glow;
        View.TrackWidth=sample.TrackWidth;View.TrackAlpha=sample.TrackAlpha;View.Brightness=sample.Brightness;
        _changed=_dirty=true;
        Notice("已借用画面设置。点「还原画面」可撤回。");
    }
    private void LoadPlate(bool ready)
    {
        var plate=Presets.Plates[_plate];
        void Prepare(){
            Experiment? next=null;
            _plateStop=new();var token=_plateStop.Token;
            AsyncFile("正在演化「"+plate.Title+"」   ·   Esc 取消",()=>{
                next=Presets.Art(plate.Id,ready,token);token.ThrowIfCancellationRequested();
            },()=>{
                Load(next!);_hide=false;
                if(!ready)Notice("按空格开始演化。按 H 隐藏界面，按 F3 重选作品。",5);
            });
        }
        if(NeedsSave(replacing:true))AutoSaveThen(Prepare);else Prepare();
    }
    private void ArtCoach()
    {
        float x=22,y=82,w=LeftWidth;
        var p=CurrentPlate;
        Card(R(x,y,w,553));x+=16;w-=32;
        Section(x,y+30,"创作指南","book",Blue);
        Symbol(R(x+w-28,y+13,34,34),"foldCoach","left","收起指南",()=>_foldLeft=true);
        var tile=p??Presets.Plates[_plate];
        var r=R(x,y+60,w,w*9/16);
        DrawTextureRect(Miniature(tile),r,false);
        Hit(r,"sampleImage",OpenPlates,"查看原始作品集");
        Txt(p?.Title??"从一幅作品出发",x,y+196,16,TextInk,w,HorizontalAlignment.Left,_bold);
        TextBlock(p?.Note??"选一幅作品观察，或沿用它的色彩。也可以直接为当前实验着色。",x,y+224,w,13,Soft,21,3);
        Button(R(x,y+290,w,40),"artGallery","浏览作品集   F3",OpenPlates,true,"star");
        Stroke(x,y+349,x+w,y+349,Line);
        Txt("试一试",x,y+373,14,Lilac,w,HorizontalAlignment.Left,_bold);
        TextBlock(p?.Try??"按空格让轨迹生长。选「长曝光」保留所有已有采样，再试试换成速率着色。按 H 沉浸观看。",x,y+401,w,13,Soft,21,5);
        Button(R(x,y+498,w,37),"restoreVisual","还原画面",()=>{
            if(_artBefore==null)return;
            var orig=_artBefore.Copy();
            orig.Selected=View.Selected;
            if(W.Bodies.All(b=>b.Id!=orig.Follow))orig.Follow=-1;
            _sim.View=orig;_changed=_dirty=true;_wantZoom=0;
        },icon:"clock",hint:"恢复进入轨道艺术时的相机与光效。历史和天体不变。");
    }
    private void Gradient(Rect2 r,Color low,Color middle,Color high)
    {
        const int count=80;
        for(int j=0;j<count;j++){
            float u=j/(count-1f);
            var c=u<.5f?Mix(low,middle,u*2):Mix(middle,high,2*u-1);
            DrawRect(R(r.Position.X+r.Size.X*j/count,r.Position.Y,r.Size.X/count+.25f,r.Size.Y),c);
        }
    }
    private void ArtEdit()
    {
        View.Art.Enabled=true;_changed=_dirty=true;
    }
    private void PaletteDialog()
    {
        var a=View.Art;
        var (x,y,w)=Dialog("轨迹着色",856,636,"先选一个物理量，再选择渐变。选择「天体原色」会直接使用天体或对照组的颜色。");
        float col=233;
        for(int i=0;i<Mappings.Length;i++){
            int n=i;
            Button(R(x,y+106+48*i,col,39),"mapping"+i,Mappings[i],()=>{View.ColorBy=n;View.ShowTracks=true;ArtEdit();},View.ColorBy==n,hint:GradientHints[i]);
        }
        float X=x+col+31,Wd=w-col-31;
        for(int i=0;i<Palettes.Length;i++){
            var p=Palettes[i];int n=i;
            var r=R(X,y+106+i*42,Wd,36);
            bool selected=i==a.Palette;
            if(Hover(r)||selected)Box(r,selected?Highlight:Surface,8);
            Txt(p.Name,X+12,r.GetCenter().Y,14,selected?Blue:Soft);
            Gradient(R(X+83,r.Position.Y+11,Wd-119,14),new(i==6?a.Shadow:p.A),new(i==6?a.Middle:p.B),new(i==6?a.Highlight:p.C));
            if(selected)Icon("check",new(r.End.X-17,r.GetCenter().Y),16,Blue);
            Hit(r,"palette"+i,()=>{a.Palette=n;if(View.ColorBy==0)View.ColorBy=1;View.ShowTracks=true;ArtEdit();});
        }
        for(int i=0;i<3;i++){
            string name=new[]{"起点","中点","终点"}[i],rgb=new[]{a.Shadow,a.Middle,a.Highlight}[i];int n=i;
            float span=(Wd-20)/3;
            var rect=R(X+i*(span+10),y+408,span,36);
            Box(rect,Hover(rect)?Highlight:Surface,8,Edge);
            DrawCircle(rect.Position+new Vector2(17,18),7,new Color(rgb));
            Txt(name,rect.Position.X+31,rect.Position.Y+18,13,Soft);
            Right("#"+rgb.ToUpperInvariant(),rect.End.X-11,rect.Position.Y+18,13,TextInk,87,_mono);
            Hit(rect,"gradient"+n,()=>EditText("自选渐变   ·   "+name,"#"+rgb,v=>{
                if(v.StartsWith('#'))v=v[1..];
                if(v.Length!=6||!v.All(Uri.IsHexDigit))throw new ArgumentException("请输入六位十六进制颜色，如 #51D8E2。");
                if(n==0)a.Shadow=v;else if(n==1)a.Middle=v;else a.Highlight=v;
                a.Palette=6;if(View.ColorBy==0)View.ColorBy=1;View.ShowTracks=true;ArtEdit();
            },"请输入六位十六进制 RGB 颜色，如 #51D8E2。确定后自动切换到自选渐变。",16));
        }
        Stroke(x,y+466,x+w,y+466,Line);
        TextBlock(GradientHints[View.ColorBy],x,y+494,w,14,Soft,23,2);
        if(View.ColorBy is >=2 and <=5){
            Txt("颜色增益",x,y+562,14,Sky);
            Slider(R(x+93,y+548,w-371,28),"gain",Math.Log10(a.Gain),-2,2,u=>{a.Gain=Math.Pow(10,u*4-2);ArtEdit();},Sky);
            Button(R(x+w-251,y+543,94,38),"gainValue",Num(a.Gain,3),()=>Numeric("颜色增益",a.Gain,v=>{a.Gain=v;ArtEdit();},.01,100));
        }else Txt("色带表达相对变化。要读出具体数值，请看实验分析。",x,y+562,14,Dim,w-160);
        Button(R(x+w-132,y+540,132,43),"applyPalette","查看画面",Dismiss,primary:true);
    }
}
