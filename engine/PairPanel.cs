using Aether.Physics;
using Godot;
namespace Aether;

public partial class Main
{
    private bool _allPairs;
    private static string PairLabel(World w)=>w.PairOrigin is {} a&&w.PairTarget is {} b?
        b.Name+"  相对  "+a.Name:"至少需要两颗天体";
    private void ShowPair()
    {
        Readings();
        if(W.PairOrigin is {} a&&W.PairTarget is {} b){_station=a.Id;_observed=b.Id;}
    }
    private void SelectPairBody(bool target,int id)
    {
        if(target){if(id==_station)_station=_observed;_observed=id;}
        else{if(id==_observed)_observed=_station;_station=id;}
        _causePage=0;
    }
    private void ReviewPair()
    {
        if(_sim.Challenge!=null||_sim.Lab!=null){
            Notice("当前任务使用指定的天体。可查看其他天体的瞬时读数。");return;
        }
        _allPairs=Multi&&_sim.Worlds.All(g=>g.HasPair(_station,_observed));
        Modal("trackPair");
    }
    private void CommitPair(bool reset)
    {
        if(reset)_sim.DefaultPair(_allPairs);
        else _sim.TrackPair(_station,_observed,_allPairs);
        _welcome=false;_resume=false;
        if(W.PairTarget is {} target)SelectBody(target.Id,false);
        if(View.ShowGeometry&&W.PairOrigin!=null)View.ReferenceId=W.PairOrigin.Id;
        AfterChange("观测  ·  "+PairLabel(W));
        _modal="";Dismiss(false);_wantZoom=0;_graph=0;
    }
    private void TrackPairDialog()
    {
        var (x,y,w)=Dialog("跟踪相对运动",646,Multi?462:410,"从当前计算步开始一段新观测。之前的结果可以在时间线上回看。");
        var a=W.Bodies.First(b=>b.Id==_station);var b=W.Bodies.First(g=>g.Id==_observed);
        Box(R(x,y+102,w,106),Highlight,15);
        void Planet(Body body,string role,float u){
            Disc(body,new(u+23,y+155),19);
            Txt(role+"    #"+body.Id,u+59,y+139,13,Dim,166);
            Txt(body.Name,u+59,y+169,16,TextInk,168,HorizontalAlignment.Left,_bold);
        }
        Planet(a,"参照",x+24);Planet(b,"目标",x+w/2+54);
        Icon("arrow",new(x+w*.5f,y+156),25,Blue);
        TextBlock("曲线、近远心、整圈事件、共转参考系和导出都使用这两个编号。位置和速度按目标减参照计算，天体排列和受力保持不变。",x,y+242,w,14,Soft,23,3);
        if(Multi){
            Txt("应用范围",x,y+318,14,TextInk);
            Segments(R(x+114,y+296,w-114,43),"pairScope",["仅 "+W.Name+" 组","所有组"],_allPairs?1:0,n=>_allPairs=n==1);
        }
        float bottom=y+(Multi?386:334);
        if(W.Watch!=null||_allPairs&&_sim.Worlds.Any(g=>g.Watch!=null))
            Button(R(x,bottom,146,43),"defaultPair","恢复默认",()=>CommitPair(true),icon:"reset",hint:"重新使用列表前两颗天体");
        Button(R(x+w-292,bottom,96,43),"pairBack","返回",Dismiss);
        Button(R(x+w-184,bottom,184,43),"commitPair",_allPairs?"所有组开始跟踪":"从这里开始跟踪",()=>CommitPair(false),icon:"target",primary:true);
    }
    private void PairCard(float x,float y,float w)
    {
        var a=W.PairOrigin;var b=W.PairTarget;
        if(a==null||b==null)return;
        var r=R(x,y,w,139);Card(r,15);
        Icon("target",new(x+25,y+25),18,Blue);
        Txt(PairLabel(W),x+44,y+25,14,TextInk,w-83,HorizontalAlignment.Left,_bold);
        Icon("right",new(x+w-22,y+25),15,Blue);
        V delta=b.R-a.R;
        Txt("间距",x+18,y+58,13,Dim);
        Right(Dist(delta.Length,7),x+w-18,y+58,14,Blue,w-76,_mono);
        Txt("径向速度",x+18,y+83,13,Dim);
        Right(delta.L2>0?Vel((b.U-a.U).Dot(delta.Unit())):"—",x+w-18,y+83,13,TextInk,w-102,_mono);
        var series=W.Orbit.Series;
        int start=Math.Max(0,series.Count-148);
        if(series.Count-start>1){
            double low=double.MaxValue,high=0;
            for(int i=start;i<series.Count;i++){double d=series[i].R.Length;low=Math.Min(d,low);high=Math.Max(d,high);}
            var left=x+18;var right=x+w-18;
            Stroke(left,y+124,right,y+124,Line);
            Vector2 prev=default;
            double range=Math.Max(high-low,high*1e-10);
            for(int i=start;i<series.Count;i++){
                float f=range>0?(float)((series[i].R.Length-(low+high)*.5)/range):0;
                var point=new Vector2(left+(right-left)*(i-start)/(series.Count-1-start),y+112-22*f);
                if(i>start)DrawLine(prev,point,ActionBlue,1.7f,true);
                prev=point;
            }
            DrawCircle(prev,3.6f,Sun,true,-1,true);
        }else Txt("运行后显示间距变化",x+18,y+112,12,Dim,w-36);
        Hit(r,"pairCard",ShowPair,"最近 148 个间距采样   ·   打开观测台");
    }
}
