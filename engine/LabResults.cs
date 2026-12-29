using Aether.Physics;
using Godot;
namespace Aether;

public partial class Main
{
    private string _readoutPath="",_readingError="";
    private void LabResults()
    {
        if(_sim.Lab is not {} lab)return;
        var card=lab.Card;
        var (x,y,w)=Dialog("观测记录   /   "+card.Title,1050,684,"拖动曲线查看保留的采样点。采样用于读数，不会回溯或更改原实验。");
        Button(R(x+w-209,y+17,164,40),"explainReadings","读数说明   F1",ExplainReadings,icon:"book",hint:"读懂三项观测量，做一道小题");
        float col=637,left=x+col+28,rw=w-col-28;
        Segments(R(x,y+107,col,43),"labPlot",card.Quantities,_reading,n=>_reading=n);
        float top=y+183;
        int q=_reading;
        double ScaleTime(LabSession s)=>s.Samples[^1].Time;
        var prior=_previousLab is {Ready:true} last&&last.Id==lab.Id&&last.Choice!=lab.Choice?last:null;
        double end=Math.Max(ScaleTime(lab),prior==null?0:ScaleTime(prior));
        var graph=R(x+88,top+41,col-110,228);
        Box(R(x,top-15,col,335),Sheet,13,Edge);
        Txt(card.Quantities[q]+"   /   "+ReadingUnit(card.Units[q]),x+17,top+9,14,Blue,col-127);
        Right("时间   /   T",x+col-18,top+9,13,Dim,110);
        var all=prior==null?lab.Samples.AsEnumerable():lab.Samples.Concat(prior.Samples);
        double lo=all.Min(p=>p[q]),hi=all.Max(p=>p[q]);
        bool offset=Math.Abs(hi)>0&&hi-lo<Math.Abs(hi)*.001;
        double baseline=offset?lab.Samples[0][q]:0;
        double pad=Math.Max((hi-lo)*.08,Math.Max(Math.Abs(hi)*1e-12,1e-15));
        if(offset)Right("纵轴为相对初值 "+Num(baseline,9)+" 的变化",x+col-114,top+9,12,Gold,288);
        lo-=pad;hi+=pad;
        Vector2 Map(double t,double v)=>new(graph.Position.X+(float)(t/Math.Max(end,1e-30))*graph.Size.X,
            graph.End.Y-(float)((v-lo)/(hi-lo))*graph.Size.Y);
        for(int i=0;i<=4;i++){
            double time=i*end/4;double value=lo+i*(hi-lo)/4;
            var p=Map(time,value);
            Stroke(graph.Position.X,p.Y,graph.End.X,p.Y,Line);
            Stroke(p.X,graph.Position.Y,p.X,graph.End.Y,Line);
            Right(Num(value-baseline,5),graph.Position.X-10,p.Y,12,Dim,76,_mono);
            if(end>0||i==0)Mid(Num(time,4),R(p.X-35,graph.End.Y+11,70,23),12,Dim,_mono);
        }
        if(lo<baseline&&hi>baseline){float zero=Map(0,baseline).Y;Stroke(graph.Position.X,zero,graph.End.X,zero,Alpha(Soft,.42f));}
        void Trace(List<LabPoint> samples,Color color){
            Span<Vector2> path=stackalloc Vector2[samples.Count];
            for(int i=0;i<samples.Count;i++)path[i]=Map(samples[i].Time,samples[i][q]);
            if(path.Length>=2)DrawPolyline(path,color,1.9f,true);
            DrawCircle(path[^1],3.4f,color,true,-1,true);
        }
        if(prior!=null)Trace(prior.Samples,Gold);
        Trace(lab.Samples,Blue);
        var pos=_inspectionTime??ScaleTime(lab);
        var cur=lab.Samples.MinBy(p=>Math.Abs(p.Time-pos));
        var pt=Map(cur.Time,cur[q]);
        Stroke(pt.X,graph.Position.Y,pt.X,graph.End.Y,Alpha(Blue,.6f));
        DrawCircle(pt,7,Alpha(Blue,.35f),true,-1,true);
        DrawCircle(pt,4,TextInk,true,-1,true);
        Hit(graph.Grow(6),"labCursor",null,"",ratio=>_inspectionTime=Math.Clamp((_mouse.X-graph.Position.X)/graph.Size.X,0,1)*end);
        float ly=y+537;
        Box(R(x,ly-4,21,4),Blue,2);
        Txt("本次   "+card.Parameter+"   "+card.Choices[lab.Choice],x+31,ly,14,TextInk,col*.52f);
        if(_readingError!="")Txt(_readingError,x,ly+32,14,Rose,col);
        else if(prior!=null){
            float b=x+col*.57f;
            Box(R(b,ly-4,21,4),Gold,2);Txt("上次   "+card.Choices[prior.Choice],b+31,ly,14,Gold,220);
            var other=prior.Samples.MinBy(p=>Math.Abs(p.Time-cur.Time));
            Txt($"上次在最近的采样时刻 {Num(other.Time,7)} T 读数为 {WithUnit(other[q],9,card.Units[q])}。",x,ly+32,14,Soft,col);
        }else Txt("选择「更换参数」，用同一实验的另一组设置再次运行，可叠加上次曲线。",x,ly+32,14,Soft,col);
        Section(left,y+126,"选中采样点","target",Blue);
        var sample=R(left,y+168,rw,187);
        Box(sample,Sheet,13,Edge);
        Txt("t = "+Num(cur.Time,9)+" T",left+16,y+195,15,Sky,rw-33,HorizontalAlignment.Left,_bold);
        Stroke(left+16,y+218,left+rw-16,y+218,Line);
        for(int i=0;i<3;i++){
            int j=i;
            Row(left+16,y+244+39*i,rw-31,card.Quantities[i],WithUnit(cur[i],9,card.Units[i]),"value"+i,
                ()=>_reading=j,ink:i==q?Blue:TextInk,plain:true);
        }
        bool done=W.Steps==lab.Target;
        Section(left,y+390,done?"本次实验结果":"怎样解读","book",Gold);
        TextBlock(done?Laboratory.Interpret(lab):card.Watch,left,y+428,rw,14,TextInk,22,4);
        TextBlock(card.Caution,left,y+517,rw,13,Dim,20,4);
        Stroke(x,y+599,x+w,y+599,Line);
        Button(R(x,y+620,151,40),"classSave","保存实验",SaveDialog,icon:"save");
        Button(R(x+165,y+620,159,40),"classDetails","实验分析",()=>{Dismiss(false);Navigate(Page.Analysis);},icon:"chart");
        Button(R(x+338,y+620,171,40),"readoutCsv",_readoutPath==""?"导出读数 CSV":"查看读数文件",()=>{
            if(_readoutPath!=""){Reveal(Exports);return;}
            string path=Path.Combine(Exports,"lab-"+card.Id+"-"+Stamp+".csv");
            try{
                Laboratory.ExportReadings(path,lab,W.Planar,prior);_readoutPath=path;_readingError="";
            }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException){
                _readingError="读数导出失败。"+ex.Message;
            }
        },false,_readoutPath==""?"download":"open",_readoutPath==""?"导出三个物理量的采样时间与读数，叠图时保留两次记录。":Path.GetFileName(_readoutPath));
        Button(R(x+w-352,y+620,166,40),"changeChoice","更换参数",()=>OpenClass(card.Id),true,"tune");
        Button(R(x+w-172,y+620,172,40),"returnClass","返回实验",Dismiss,primary:true);
    }
}
