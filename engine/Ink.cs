using Godot;
using Aether.Physics;
using System.Globalization;

namespace Aether;

public partial class Main
{
    private Font _normal=null!,_bold=null!,_mono=null!;
    // The instrument palette is independent of scene lights, trails and exports.
    // Gold and Blue are text inks. Sun and ActionBlue are the saturated fills.
    private static readonly Color TextInk=new("122745"),Soft=new("384f6e"),Dim=new("536984"),
        Blue=new("1554bd"),Sky=new("06689f"),Gold=new("965900"),Rose=new("ac3644"),Lilac=new("534eaa"),
        Sun=new("dfa123"),ActionBlue=new("205ed9"),PressedBlue=new("124bbe"),
        White=new("ffffff"),Panel=new("fcfdff"),Surface=new("f1f5fb"),Highlight=new("e5efff"),
        Sheet=new("f7f9fd"),Desk=new("eaf0f9"),Edge=new("d0dded"),Line=new("dbe4f0"),
        SelectedEdge=new("adc9f6"),Cream=new("fff4d9"),TrackFill=new("c5d2e5");
    private static readonly Color[] Groups=[new("1661c8"),new("a65c00"),new("7547be"),new("007967")];
    private static readonly Color Starlight=new("f0f5ff"),CaptionInk=new("cedef4"),LightBlue=new("84c7ff"),
        LightGold=new("ffd082"),LightViolet=new("c9b9ff"),LightRed=new("ff9a94"),Night=new("0a1830ed");
    private static readonly Color[] TrailInks=[new("83ddff"),new("ffca7b"),new("c29bff"),new("68eabf")];
    private static Color TrailInk(World world)=>TrailInks[GroupId(world)];
    private readonly Dictionary<(Color Fill,Color Border,int Radius,int BorderSize),StyleBoxFlat> _styles=[];
    private readonly record struct Zone(Rect2 R,string Name,Action? Click,Action<float>? Slide,string Hint,bool ClickThrough=false);
    private readonly List<Zone> _hits=[];
    private Vector2 _mouse=new(-99,-99);
    private Vector2 _lastPointer;
    private double _idle;
    private string _hint="";
    private static Rect2 R(float x,float y,float w,float h)=>new(x,y,Math.Max(0,w),Math.Max(0,h));
    private static Color Alpha(Color a,float f)=>new(a.R,a.G,a.B,f);
    private static Color Mix(Color a,Color b,float f)=>a.Lerp(b,f);
    private void Fonts(){
        _normal=new SystemFont{FontNames=["Microsoft YaHei UI","Microsoft YaHei","PingFang SC","Noto Sans CJK SC","Segoe UI"],FontWeight=400};
        _bold=new SystemFont{FontNames=["Microsoft YaHei UI","Microsoft YaHei","PingFang SC","Noto Sans CJK SC","Segoe UI"],FontWeight=700};
        _mono=new SystemFont{FontNames=["Cascadia Mono","Consolas","Menlo","DejaVu Sans Mono"],FontWeight=500};
    }
    private void Box(Rect2 r,Color fill,int radius=10,Color outline=default,int thick=1)
    {
        if(r.Size.X<=0||r.Size.Y<=0)return;
        if(radius==0&&outline.A==0){DrawRect(r,fill);return;}
        var key=(fill,outline,radius,thick);
        if(!_styles.TryGetValue(key,out var style)){
            style=new StyleBoxFlat{BgColor=fill,BorderColor=outline,CornerDetail=8,AntiAliasing=true};
            style.SetCornerRadiusAll(radius);if(outline.A>0)style.SetBorderWidthAll(thick);
            if(_styles.Count<240)_styles.Add(key,style);
        }
        DrawStyleBox(style,r);
    }
    private void Stroke(float x,float y,float x2,float y2,Color color,float w=1)=>DrawLine(new(x,y),new(x2,y2),color,w,true);
    private void Txt(string s,float x,float y,int size,Color c,float width=-1,HorizontalAlignment align=HorizontalAlignment.Left,Font? font=null)
    {
        if(string.IsNullOrEmpty(s)||width==0)return;
        font??=_normal;
        var pos=new Vector2(Mathf.Round(x*_ui),Mathf.Round(_ui*(y+(font.GetAscent(size)-font.GetDescent(size))*.5f)))/_ui;
        DrawString(font,pos,s,align,width,size,c,oversampling:Math.Max(1.6f,_ui*1.2f));
    }
    private void Mid(string s,Rect2 r,int size,Color c,Font? f=null)=>Txt(s,r.Position.X,r.GetCenter().Y,size,c,r.Size.X,HorizontalAlignment.Center,f);
    private void Right(string s,float x,float y,int size,Color c,float w=140,Font? font=null)=>Txt(s,x-w,y,size,c,w,HorizontalAlignment.Right,font);
    private void Mono(string s,float x,float y,int size,Color c,float w=-1)=>Txt(s,x,y,size,c,w,HorizontalAlignment.Left,_mono);
    private float TextSize(string s,int size,Font? font=null)=>(font??_normal).GetStringSize(s,HorizontalAlignment.Left,-1,size).X;
    private float TextBlock(string s,float x,float y,float w,int size,Color c,float leading=24,int max=8)
    {
        float used=0;int first=0,count=0;
        const string closing="，。！？；、：）】」》.,!?)%°";
        static bool SymbolChar(char ch)=>char.IsAsciiLetterOrDigit(ch)||ch is '.' or '-' or '−' or '/' or '²' or '³' or '₀';
        for(int i=0;i<s.Length;i++){
            char ch=s[i];
            float cw=ch<128?size*.585f:size+.25f;
            float reserve=i+1<s.Length&&closing.Contains(s[i+1])?size+.25f:0;
            if(SymbolChar(ch)&&(i==0||!SymbolChar(s[i-1]))){
                int end=i+1;
                while(end<s.Length&&SymbolChar(s[end]))end++;
                float word=(end-i-1)*size*.585f+(end<s.Length&&closing.Contains(s[end])?size+.25f:0);
                if(word+cw<w)reserve=word;
            }
            if(ch=='\n'||used+cw+reserve>w&&i>first){
                Txt(s[first..i],x,y,size,c,w);
                first=i;used=0;y+=leading;
                if(++count>=max)return y;
            }
            if(ch=='\n'||ch==' '&&first==i)first=i+1;
            else used+=cw;
        }
        if(first<s.Length){Txt(s[first..],x,y,size,c,w);y+=leading;}
        return y;
    }
    private bool Hover(Rect2 r)=>r.HasPoint(_mouse)&&(_modal==""||_inModal);
    private void Hit(Rect2 rect,string key,Action? click=null,string hint="",Action<float>? slide=null)
    {
        if(_modal!=""&&!_inModal)return;
        _hits.Add(new(rect,key,click,slide,hint));
        if(rect.HasPoint(_mouse))_hint=hint.Length!=0?hint:ParameterHint(key);
    }
    private void Card(Rect2 rect,int corner=16,bool opaque=false)
    {
        Box(rect.Grow(1.5f),new Color("1637670d"),corner+2);
        Box(R(rect.Position.X-1,rect.Position.Y+4,rect.Size.X+2,rect.Size.Y),new Color("0b254b14"),corner+2);
        Box(rect,opaque?White:Panel,corner,Edge);
        Hit(rect,"panel");
    }
    private void Button(Rect2 r,string id,string label,Action fn,bool selected=false,string icon="",string hint="",bool primary=false,int sz=14)
    {
        var hover=Hover(r);
        var color=primary?White:selected||hover?Blue:Soft;
        var bg=primary?(hover?PressedBlue:ActionBlue):selected?(hover?new Color("d5e6ff"):Highlight):hover?Surface:White;
        int radius=r.Size.Y>=40?11:9;
        if(primary)Box(R(r.Position.X,r.Position.Y+2,r.Size.X,r.Size.Y),new Color("134cab29"),radius);
        Box(r,bg,radius,primary?default:hover||selected?SelectedEdge:Edge);
        var type=primary||selected?_bold:_normal;
        float room=r.Size.X-(icon==""?10:32);
        while(sz>11&&TextSize(label,sz,type)>room)sz--;
        if(icon!=""){
            float total=Math.Min(r.Size.X-6,TextSize(label,sz,type)+23);
            Icon(icon,r.GetCenter()+new Vector2(-total/2+8,0),16,color);
            Txt(label,r.GetCenter().X-total/2+23,r.GetCenter().Y,sz,color,r.Size.X-26,HorizontalAlignment.Left,type);
        }else Mid(label,r,sz,color,type);
        Hit(r,id,fn,hint);
    }
    private void Symbol(Rect2 r,string id,string icon,string hint,Action fn,bool on=false,float size=18)
    {
        bool hover=Hover(r);
        if(hover||on)Box(r,on&&icon=="star"?Cream:on?Highlight:Surface,9);
        Icon(icon,r.GetCenter(),size,on&&icon=="star"?Gold:on||hover?Blue:Soft);Hit(r,id,fn,hint);
    }
    private void Switch(float x,float y,string key,string text,bool on,Action fn,float width=260,string hint="")
    {
        var r=R(x-4,y-16,width+8,32);
        if(Hover(r))Box(r,Surface,6);
        Txt(text,x,y,14,on?TextInk:Soft,width-42);
        Box(R(x+width-34,y-10,34,20),on?ActionBlue:new Color("a3b4cd"),10);
        DrawCircle(new Vector2(x+width-(on?10:24),y),7.2f,White,true,-1,true);
        Hit(r,key,fn,hint);
    }
    private void Slider(Rect2 r,string key,double value,double lo,double hi,Action<float> fn,Color c,string hint="")
    {
        var u=(float)Math.Clamp((value-lo)/(hi-lo),0,1);
        float x=r.Position.X,x1=x+u*r.Size.X,h=r.GetCenter().Y;
        Box(R(x,h-2,r.Size.X,4),TrackFill,2);
        if(u>.002f)Box(R(x,h-2,x1-x,4),c,2);
        DrawCircle(new Vector2(x1,h),Hover(r)?9:7.5f,c,true,-1,true);
        DrawCircle(new Vector2(x1,h),4.8f,White,true,-1,true);
        Hit(r,key,null,hint,fn);
    }
    private void Icon(string name,Vector2 c,float scale,Color col)
    {
        float k=scale/24f,w=Math.Max(1.45f,k*1.8f);
        Vector2 Pt(float x,float y)=>c+new Vector2(x-12,y-12)*k;
        void P(params ReadOnlySpan<float> p){for(int i=2;i<p.Length;i+=2)DrawLine(Pt(p[i-2],p[i-1]),Pt(p[i],p[i+1]),col,w,true);}
        void O(float x,float y,float r,bool fill=false)=>DrawCircle(Pt(x,y),r*k,col,fill,fill?-1:w,true);
        void Tri(float x)=>DrawColoredPolygon([Pt(x,4),Pt(x+11,12),Pt(x,20)],col);
        switch(name){
            case "plus":P(4,12,20,12);P(12,4,12,20);break;
            case "minus":P(4,12,20,12);break;
            case "close":P(5,5,19,19);P(5,19,19,5);break;
            case "down":P(6,9,12,15,18,9);break;
            case "left":P(15,5,8,12,15,19);break;
            case "right":P(9,5,16,12,9,19);break;
            case "save":P(4,3,16,3,21,8,21,21,3,21,3,3);P(7,21,7,14,17,14,17,21);P(7,3,7,9,16,9,16,3);break;
            case "open":P(3,19,2,5,10,5,12,8,21,8,21,11);P(3,20,6,11,23,11,20,20,3,20);break;
            case "home":P(2,11,12,3,22,11);P(5,10,5,21,19,21,19,10);break;
            case "eye":P(2,12,6,7,12,5,18,7,22,12,18,17,12,19,6,17,2,12);O(12,12,3);break;
            case "hide":P(3,3,21,21);P(3,10,2,12,6,17,13,19,16,18);P(9,6,12,5,18,7,22,12,19,16);break;
            case "expand":P(3,9,3,3,9,3);P(15,3,21,3,21,9);P(21,15,21,21,15,21);P(9,21,3,21,3,15);break;
            case "target":O(12,12,8);O(12,12,2,true);P(1,12,6,12);P(18,12,23,12);P(12,1,12,6);P(12,18,12,23);break;
            case "clock":O(12,12,9);P(12,6,12,12,17,15);break;
            case "previous":P(6,5,6,19);DrawColoredPolygon([Pt(18,4),Pt(8,12),Pt(18,20)],col);break;
            case "step":Tri(5);P(19,4,19,20);break;
            case "play":Tri(7);break;
            case "pause":DrawRect(new Rect2(Pt(5,4),new Vector2(5,16)*k),col);DrawRect(new Rect2(Pt(14,4),new Vector2(5,16)*k),col);break;
            case "reset":DrawArc(c,8*k,-2.6f,2.3f,32,col,w,true);P(5,2,5,8,11,8);break;
            case "edit":P(4,16,16,4,20,8,8,20,3,21,4,16);P(13,7,17,11);break;
            case "cube":P(12,2,21,7,21,17,12,22,3,17,3,7,12,2);P(3,7,12,12,21,7);P(12,12,12,22);break;
            case "chart":P(3,4,3,21,22,21);P(6,16,11,10,15,13,21,5);break;
            case "galaxy":O(12,12,3,true);O(12,12,9);O(19,6,2.1f,true);break;
            case "star":P(10,3,12.5f,10.5f,20,13,12.5f,15.5f,10,23,7.5f,15.5f,1,13,7.5f,10.5f,10,3);P(19,1,19,7);P(16,4,22,4);break;
            case "compass":O(12,12,10);P(17,7,14,14,7,17,10,10,17,7);break;
            case "pin":P(8,3,16,3,16,10,20,14,4,14,8,10,8,3);P(12,14,12,22);break;
            case "flag":P(5,22,5,3,12,3,14,5,21,5,21,15,14,15,12,13,5,13);break;
            case "compare":O(8,12,6.5f);O(16,12,6.5f);break;
            case "tune":P(2,6,8,6);O(10,6,2);P(12,6,22,6);P(2,17,14,17);O(16,17,2);P(18,17,22,17);break;
            case "camera":P(2,8,7,8,9,5,15,5,17,8,22,8,22,20,2,20,2,8);O(12,14,4);break;
            case "download":P(12,2,12,15);P(6,10,12,16,18,10);P(3,15,3,21,21,21,21,15);break;
            case "list":P(7,5,22,5);P(7,12,22,12);P(7,19,22,19);O(2,5,1,true);O(2,12,1,true);O(2,19,1,true);break;
            case "branch":O(6,5,2.6f);O(18,5,2.6f);O(6,19,2.6f);P(6,8,6,16);P(6,14,14,14,18,10,18,8);break;
            case "check":P(3,13,9,19,21,5);break;
            case "info":O(12,12,9.4f);O(12,7,1.2f,true);P(12,11,12,18);break;
            case "book":P(12,6,8,4,2,4,2,19,8,19,12,21,16,19,22,19,22,4,16,4,12,6,12,21);break;
            case "search":O(10,10,6.9f);P(15,15,21,21);break;
            case "orbits":O(9,15,4);O(16,7,3);O(18,17,2);break;
            case "arrow":P(3,12,20,12);P(14,6,20,12,14,18);break;
            case "layers":P(2,8,12,3,22,8,12,13,2,8);P(2,12,12,17,22,12);P(2,16,12,21,22,16);break;
            case "history":DrawArc(c,8.4f*k,-2.64f,2.6f,32,col,w,true);P(2,2,2,9,8,9);P(12,7,12,12,16,14);break;
            case "up":P(6,15,12,9,18,15);break;
            case "impact":P(5,3,10,9,14,4,14,10,22,8,16,14,21,19,13,17,10,22,9,16,2,18,7,12,2,8,7,8,5,3);break;
            case "more":O(5,12,1.65f,true);O(12,12,1.65f,true);O(19,12,1.65f,true);break;
        }
    }
}
