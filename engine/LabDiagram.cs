using Aether.Physics;
using Godot;
namespace Aether;

public partial class Main
{
    private sealed record Diagram(V[][] Lines,int[] BodyIndices,int[] GroupIndices,double Duration);
    private Task<Diagram>? _diagram;
    private CancellationTokenSource? _diagramCancel;
    private float _diagramAt=.72f;
    private void StopDiagram()
    {
        _diagramCancel?.Cancel();_diagramCancel?.Dispose();_diagramCancel=null;_diagram=null;
    }
    private void PrepareDiagram()
    {
        StopDiagram();
        var card=_card;int choice=_choice;bool planar=_classPlanar;_diagramAt=.72f;
        var token=(_diagramCancel=new()).Token;
        _diagram=Task.Run(()=>ComputeDiagram(card,choice,planar,token),token);
    }
    // Thumbnails come from the actual fixed-step experiments in a private copy.
    // No Godot scene or live history is accessed on the worker.
    private static Diagram ComputeDiagram(LabCard card,int choice,bool planar,CancellationToken token)
    {
        var e=Laboratory.Create(card.Id,choice,planar,true);
        var indices=new List<(int Group,int Body)>();
        for(int j=0;j<e.Worlds.Length;j++){
            var g=e.Worlds[j];
            for(int i=0;i<g.Bodies.Count;i++){
                if(card.Id=="solar"&&i>5||card.Id=="slingshot"&&i==0)continue;
                if(j>0&&i!=1)continue;
                indices.Add((j,i));
            }
        }
        const int points=361;
        var lines=indices.Select(i=>new V[points]).ToArray();
        long steps=e.Lab!.Target;
        for(int k=0;k<points;k++){
            long goal=(long)Math.Round((double)k*steps/(points-1));
            while(e.Main.Steps<goal){
                if((e.Main.Steps&127)==0)token.ThrowIfCancellationRequested();
                Timeline.Advance(e.Worlds,false);
            }
            var basis=ReferenceFrame.Resolve(e.Worlds[0],e.View);
            for(int i=0;i<indices.Count;i++){
                var (j,b)=indices[i];
                var g=e.Worlds[j];
                lines[i][k]=basis.Point(g.Bodies[b].R);
            }
        }
        return new(lines,indices.Select(i=>i.Body).ToArray(),indices.Select(i=>i.Group).ToArray(),e.Main.Time);
    }
    private void DrawDiagram(Rect2 r)
    {
        Box(r,Surface,14,Edge);
        float x=r.Position.X,y=r.Position.Y,w=r.Size.X;
        for(int k=0;k<42;k++)
            DrawCircle(new(x+9+((k*113)%299),y+14+((k*k*19)%135)),k%5==0?.95f:.65f,Alpha(Sky,.35f),true,-1,true);
        if(_diagram is not {IsCompletedSuccessfully:true} task){
            Mid(_diagram?.IsFaulted==true?"未能计算预览":"正在计算轨迹…",r,14,Dim);return;
        }
        var d=task.Result;
        double minX=double.MaxValue,maxX=double.MinValue,minY=double.MaxValue,maxY=double.MinValue;
        foreach(var line in d.Lines)foreach(var p in line){
            minX=Math.Min(minX,p.X);maxX=Math.Max(maxX,p.X);
            minY=Math.Min(minY,p.Y);maxY=Math.Max(maxY,p.Y);
        }
        int number=d.Lines[0].Length;
        int at=(int)MathF.Round(_diagramAt*(number-1));
        double scale=Math.Min((w-52)/Math.Max(1e-9,maxX-minX),120/Math.Max(1e-9,maxY-minY));
        Vector2 PointAt(V p)=>new(x+w/2+(float)((p.X-(maxX+minX)/2)*scale),y+79-(float)((p.Y-(maxY+minY)/2)*scale));
        Color Tone(int i)=>d.GroupIndices[i]>0?Groups[d.GroupIndices[i]]:
            (d.BodyIndices[i]%5) switch{0=>Gold,1=>Sky,2=>Blue,3=>Lilac,_=>Rose};
        Span<Vector2> path=stackalloc Vector2[number];
        for(int i=0;i<d.Lines.Length;i++){
            var line=d.Lines[i];
            for(int j=0;j<number;j++)path[j]=PointAt(line[j]);
            var tone=Tone(i);
            DrawPolyline(path,Alpha(tone,.3f),1,true);
            if(at>=1)DrawPolyline(path[..(at+1)],Alpha(tone,.82f),1.4f,true);
        }
        if(_card.Id=="triangle")
            for(int i=0;i<3;i++)DrawLine(PointAt(d.Lines[i][at]),PointAt(d.Lines[(i+1)%3][at]),Alpha(Sky,.45f),1,true);
        if(_card.Id is "ellipse" or "binary" or "launch")
            DrawLine(PointAt(d.Lines[0][at]),PointAt(d.Lines[1][at]),Alpha(TextInk,.51f),1,true);
        for(int i=0;i<d.Lines.Length;i++){
            var p=PointAt(d.Lines[i][at]);var tone=Tone(i);
            float radius=d.BodyIndices[i]==0?6:_card.Id=="lagrange"&&i>1?2.6f:4;
            DrawCircle(p,radius*2.7f,Alpha(tone,.08f),true,-1,true);
            DrawCircle(p,radius*1.65f,Alpha(tone,.18f),true,-1,true);
            DrawCircle(p,radius,tone,true,-1,true);
            if(_card.Id=="lagrange"&&i>1)Txt("L"+(i-1),p.X-6,p.Y+(i==6?11:-11),11,TextInk);
        }
        Txt(_card.Id=="solar"?"水星至木星":"轨迹预览",x+13,y+16,12,Dim,108);
        Right(Num(_diagramAt*d.Duration,4)+" T",x+w-13,y+16,12,Sky,100,_mono);
        Slider(R(x+17,y+154,w-34,25),"scrubDiagram",_diagramAt,0,1,n=>_diagramAt=n,Blue,
            "拖动查看预演时刻。使用同一步长的独立副本，天体点径放大。");
    }
}
