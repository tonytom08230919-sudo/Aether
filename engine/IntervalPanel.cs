using Aether.Physics;
using Godot;

namespace Aether;

public partial class Main
{
    private IntervalStudy? _interval;
    private CancellationTokenSource? _intervalCancel;
    private int _spacing,_segment,_plottedSegment;
    private string _intervalMessage="";
    private bool _refineInterval=true;
    private ChartData[]? _replayed;
    private record ChartData(World World,List<Sample> Samples,List<Periapsis> Peri);
    private void ResetInterval()
    {
        _from=_until=null;
        _segment=_spacing=0;
        _refineInterval=true;
        InvalidateInterval();
    }
    private void InvalidateInterval()
    {
        _interval=null;_replayed=null;_intervalMessage="";_segment=0;
    }
    private void OpenInterval()
    {
        if(_from.HasValue&&_from<_sim.Now.Frames[0].Time||_until.HasValue&&_until<_sim.Now.Frames[0].Time)
            ResetInterval();
        if(_interval!=null&&(_interval.RequestedFrom!=(_from??_sim.Now.Frames[0].Time)||_interval.RequestedTo!=(_until??W.Time)))
            InvalidateInterval();
        _intervalMessage="";
    }
    private void StartInterval(double from,double to)
    {
        InvalidateInterval();
        var sim=_sim;
        var token=(_intervalCancel=new()).Token;
        IntervalStudy? report=null;
        AsyncFile("正在复算区间   ·   Esc 取消",()=>report=IntervalStudy.Run(sim,from,to,_spacing,_refineInterval,token),
            ()=>{_interval=report;_modal="export";_segment=0;});
    }
    private void ShowSegment(IntervalSegment s)
    {
        var data=s.Seed.Select((w,i)=>new ChartData(w,[],s.Events[i])).ToArray();
        foreach(var p in s.Points){
            var m=p.Totals;
            var series=data.First(d=>d.World.Name==p.Group);
            series.Samples.Add(new(p.Time,p.R??default,p.U??default,m.Energy,m.Angular.Length,m.Momentum.Length,
                p.Error,series.World.Dt,m.Center,m.Drift));
        }
        _replayed=data;
        _plottedSegment=s.Index;
        _resume=false;
        Dismiss();
    }
    private void SaveStudy(IntervalStudy study)
    {
        var dir=Path.Combine(Exports,SafeName(_sim.Title)+" "+Stamp);
        var token=(_intervalCancel=new()).Token;
        AsyncFile("正在写入复算数据   ·   Esc 取消",()=>IntervalExport.Write(dir,study,token),()=>{
            _modal="export";
            _intervalMessage="已导出   ·   "+Path.GetFileName(dir);
        });
    }
    private void ExportDialog()
    {
        var (x,y,w)=Dialog("区间复算与数据导出",790,667,"按原步长从历史快照重演。每次编辑或步长变化开启新段，复算不会改动当前宇宙。");
        double start=_sim.Now.Frames[0].Time,end=W.Time,from=_from??start,to=_until??end;
        double k=Units.TimeFactor;
        float half=(w-42)*.5f;
        void Bound(bool left){
            double prior=left?from:to;
            Numeric((left?"起始时刻":"结束时刻")+"  ·  "+Units.Time,prior*k,v=>{
                // Preserve exact endpoints even after a display unit round trip.
                double t=v==prior*k?prior:v==start*k?start:v==end*k?end:Math.Clamp(v/k,left?start:from,left?to:end);
                if(left)_from=t;else _until=t;
                InvalidateInterval();
            },(left?start:from)*k,(left?to:end)*k);
        }
        Row(x,y+115,half,"起始时刻",Clock(from,10),"from",()=>Bound(true));
        Row(x+w-half,y+115,half,"结束时刻",Clock(to,10),"until",()=>Bound(false));
        var bar=R(x,y+151,w,4);
        float BoundX(double t)=>x+w*(float)(end==start?0:(t-start)/(end-start));
        float lo=BoundX(from),hi=BoundX(to);
        Box(bar,Highlight,2);Box(R(lo,y+151,hi-lo,4),Blue,2);
        foreach(var f in _sim.Now.Frames)if(f.Edited)Stroke(BoundX(f.Time),y+145,BoundX(f.Time),y+161,Gold);
        DrawCircle(new(lo,y+153),4,Blue);DrawCircle(new(hi,y+153),4,Blue);
        Txt(Clock(start)+"    —    "+Clock(end)+"     ·     黄色刻度为编辑时刻",x,y+182,12,Dim,w-140);
        Button(R(x+w-104,y+167,104,31),"rangeAll","全部时间",ResetInterval,sz:13);
        Row(x,y+226,half,"每隔几步取样",_spacing==0?"跟随场景":_spacing+" 步","stride",()=>
            Numeric("采样间隔  ·  步",_spacing,v=>{
                if(v!=Math.Truncate(v))throw new ArgumentException("必须是整数。");
                _spacing=(int)v;InvalidateInterval();
            },0,IntervalStudy.MaxSteps,"0 跟随场景，1 保留每一步。每段首尾都会保留。最多 24 万行。"),plain:true);
        Switch(x+w-half,y+226,"refineInterval","同时用半步长复核终点",_refineInterval,()=>{_refineInterval=!_refineInterval;InvalidateInterval();},half);
        var panel=R(x,y+261,w,218);
        Box(panel,White,12,Edge);
        if(_interval is { } result){
            var s=result.Segments[_segment];
            Txt($"第 {_segment+1} 段    {Clock(s.FirstTime,9)}   —   {Clock(s.LastTime,9)}     ·     {s.LastStep-s.FirstStep} 步",x+18,y+289,14,TextInk,w-184);
            if(result.Segments.Length>1)Pages(x+w-154,y+272,_segment,result.Segments.Length,n=>_segment=n);
            string[] labels=["组别","步长 / T","观测行","近心点","最大位置差 / L","最大速度差 / (L/T)"];
            float[] columns=[18,98,235,326,421,564];
            for(int j=0;j<labels.Length;j++)Txt(labels[j],x+columns[j],y+326,12,Dim);
            Stroke(x+18,y+343,x+w-18,y+343,Line);
            for(int i=0;i<s.Seed.Length;i++){
                var g=s.Seed[i];var diff=s.Differences.ElementAtOrDefault(i);
                float t=y+361+31*i;
                string[] cells=[g.Name,Num(g.Dt,9),(s.Points.Count/s.Seed.Length).ToString(),s.Events[i].Count.ToString(),
                    Num(diff?.Position??double.NaN,7),Num(diff?.Velocity??double.NaN,7)];
                for(int j=0;j<cells.Length;j++)Mono(cells[j],x+columns[j],t,14,j==0?GroupColor(g):j>3?Blue:Soft);
            }
            Txt($"共 {result.Segments.Length} 段，{result.Rows} 行。表中为各天体在段末的 h 与 h/2 解之差，未复核时留空。",x,y+506,13,Soft,w);
            Txt("完整导出含观测表、近心表、可用的功与耗散记录 work.csv 及初态 replay.json。",x,y+531,13,Dim,w);
        }else{
            Icon("chart",new(CX,y+311),26,Blue);
            Mid("在区间内重新生成同步的观测序列",R(x,y+339,w,36),17,TextInk);
            Mid("取区间内首个至最后一个积分时刻。半步复核用来估计轨道对步长的敏感程度。",R(x,y+383,w,28),13,Soft);
            Mid("相对量为目标减参照。CSV 附两者编号，采用 L、M、T 并附换算系数。",R(x,y+411,w,28),13,Dim);
            Txt("复算可补齐已稀疏的历史。导出已有采样只使用当前保留的数据，编辑前的记录可能已清空。",x,y+506,13,Soft,w);
            Txt("图表按所选时间范围筛选。复算完成后，可单独查看任一分段。",x,y+531,13,Dim,w);
        }
        bool saved=_intervalMessage.StartsWith("已导出");
        Txt(_intervalMessage==""?Exports:_intervalMessage,x,y+565,13,_intervalMessage==""?Dim:saved?Blue:Gold,w);
        Button(R(x,y+598,122,40),"folder","导出目录",()=>Reveal(Exports),icon:"open");
        Button(R(x+134,y+598,146,40),"writeCsv","导出已有采样",()=>{
            if(!_sim.Worlds.Any(g=>g.Orbit.Series.Any(p=>p.Time>=from&&p.Time<=to))){
                _intervalMessage="当前区间没有保留采样。请先复算，或扩大区间。";return;
            }
            var file=Path.Combine(Exports,SafeName(_sim.Title)+" "+Stamp+".csv");
            AsyncFile("正在输出观测序列…",()=>ProjectFile.ExportCsv(file,_sim,from,to),()=>{
                Dismiss();Notice("已导出观测表和近心点表   ·   "+Path.GetFileName(file),6);
            });
        });
        if(_interval is { } report){
            Button(R(x+w-289,y+598,132,40),"plotSegment","图示本段",()=>ShowSegment(report.Segments[_segment]),icon:"chart");
            Button(R(x+w-145,y+598,145,40),"saveReplay","完整导出",()=>SaveStudy(report),primary:true);
        }else Button(R(x+w-174,y+598,174,40),"runReplay","复算所选区间",()=>StartInterval(from,to),primary:true);
    }
}
