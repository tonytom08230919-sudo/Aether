using Aether.Physics;
using Godot;
namespace Aether;

public partial class Main
{
    private void Segments(Rect2 bounds,string key,string[] labels,int selected,Action<int> choose)
    {
        Box(bounds,Desk,12,Edge);
        float cell=(bounds.Size.X-8)/labels.Length;
        for(int i=0;i<labels.Length;i++){
            int n=i;var r=R(bounds.Position.X+4+cell*i,bounds.Position.Y+4,cell,bounds.Size.Y-8);
            bool on=selected==i;
            if(on||Hover(r))Box(r,on?White:Surface,9,on?Alpha(Blue,.18f):default);
            Mid(labels[i],r,15,on?Blue:Soft,on?_bold:_normal);
            Hit(r,key+i,()=>choose(n));
        }
    }

    private void ParameterRow(float x,float top,float width,string name,string value,string hint,string key,
        Action? edit,Color? accent=null)
    {
        var r=R(x-6,top,width+12,60);
        if(edit!=null&&Hover(r))Box(r,Surface,10);
        Txt(name,x+4,top+17,15,edit==null?Dim:TextInk,width-192,HorizontalAlignment.Left,_bold);
        Txt(hint,x+4,top+41,13,Dim,width-8);
        Right(value,x+width-24,top+17,15,edit==null?Dim:accent??Sky,200);
        if(edit!=null)Icon("edit",new(x+width-9,top+17),15,Soft);
        Hit(r,key,edit,ParameterHint(key) is {Length:>0} note?note:hint);
    }
    private void Tag(string text,float x,float y,Color color)
    {
        float width=TextSize(text,12)+20;
        var r=R(x,y-12,width,24);
        Box(r,Alpha(color,.105f),8);Mid(text,r,12,color,_bold);
    }

    private void OrbitCurve(Vector2 center,float a,float b,float angle,Color ink,float from=0,float to=Mathf.Tau)
    {
        Span<Vector2> points=stackalloc Vector2[65];
        for(int i=0;i<points.Length;i++){
            float t=from+(to-from)*i/64;
            points[i]=center+new Vector2(a*Mathf.Cos(t),b*Mathf.Sin(t)).Rotated(angle);
        }
        DrawPolyline(points,ink,1.2f,true);
    }
    // Compact diagrams, drawn at the same scale as the controls.
    private void MiniOrbit(Vector2 c,float scale,int style,Color accent)
    {
        Vector2 Pt(float x,float y)=>c+new Vector2(x,y)*scale;
        void Dot(float x,float y,float radius,Color color){
            color=color==Gold?Sun:color==Sky?ActionBlue:color;
            var p=Pt(x,y);
            DrawCircle(p,radius*scale*1.95f,Alpha(color,.075f),true,-1,true);
            DrawCircle(p,radius*scale*1.32f,Alpha(color,.17f),true,-1,true);
            Globe(p,radius*scale,color==Sun?Kind.Star:Kind.Ocean,color);
        }
        void LineOfOrbit(float r,float a,Color color)=>OrbitCurve(c,r*scale,r*.36f*scale,a,color);
        if(style==1){
            LineOfOrbit(46,-.32f,Alpha(accent,.66f));
            Dot(-34,19,9,Gold);Dot(34,-19,7,Sky);
        }else if(style==2){
            Stroke(Pt(-57,17).X,Pt(-57,17).Y,c.X,c.Y,Alpha(Sky,.65f),1.5f);
            DrawLine(Pt(58,-18),c,Alpha(Gold,.65f),1.5f,true);
            Dot(-24,7,9,Sky);Dot(24,-7,8,Gold);
            Icon("impact",c,15*scale,TextInk);
        }else if(style==3){
            for(int i=0;i<4;i++)LineOfOrbit(52,-.6f+i*.37f,Alpha(Groups[i],.72f));
            Dot(0,0,6,Gold);
        }else if(style==4){
            Dot(0,0,8,Gold);
            for(int i=0;i<61;i++){
                float t=i*2.3999f,r=36+i%5*4;
                var point=new Vector2(r*Mathf.Cos(t),r*.46f*Mathf.Sin(t)).Rotated(-.32f);
                DrawCircle(c+point*scale,scale*(i%3==0?1.6f:.9f),i%5==0?Gold:accent,true,-1,true);
            }
        }else{
            LineOfOrbit(53,-.35f,Alpha(accent,.65f));
            LineOfOrbit(31,-.35f,Alpha(accent,.3f));
            Dot(0,0,9,Gold);Dot(-25,15,4,Lilac);Dot(47,-22,6,accent);
        }
    }
    private void ShowFacts(float x,float y,float w,string title,string text,Color? tint=null)
    {
        var color=tint??Blue;
        Icon("info",new(x+9,y),17,color);
        Txt(title,x+26,y,15,color,w-27,HorizontalAlignment.Left,_bold);
        TextBlock(text,x,y+32,w,14,Soft,23,6);
    }
}
