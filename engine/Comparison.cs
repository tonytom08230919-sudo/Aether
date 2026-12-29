using Aether.Physics;
using Godot;

namespace Aether;

public partial class Main
{
    private sealed record PanelViewport(SubViewport Port,Main Child,ViewportTexture Texture);
    private readonly List<PanelViewport> _panes=[];
    private bool _mini;
    private World? _paneReference;
    private bool Split=>!_hide&&_page==Page.Compare&&Multi&&View.Split&&_creating==null;
    private Rect2 Tile(int i)
    {
        int rows=_sim.Worlds.Length<=2?1:2;
        float w=(_width-56)/2,h=(_height-264-(rows-1)*12)/rows;
        return R(22+i%2*(w+12),128+i/2*(h+12),w,h);
    }
    private void UpdatePanes()
    {
        int count=Split?_sim.Worlds.Length:0;
        while(_panes.Count>count){
            var pane=_panes[^1];_panes.RemoveAt(_panes.Count-1);
            pane.Port.RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled;pane.Port.QueueFree();
        }
        for(int i=0;i<count;i++){
            var tile=Tile(i);
            var size=new Vector2I(Math.Max(12,Mathf.RoundToInt(tile.Size.X*_ui)),Math.Max(12,Mathf.RoundToInt(tile.Size.Y*_ui)));
            var group=_sim.Worlds[i];
            if(_panes.Count<=i){
                var viewport=new SubViewport{Name="Universe"+i,Size=size,OwnWorld3D=true,RenderTargetUpdateMode=SubViewport.UpdateMode.Always};
                AddChild(viewport);
                var image=new Experiment{Now=new(){Worlds=[group]},View=View.Copy(),Scenario=_sim.Scenario};
                var child=new Main{_slave=true,_mini=true,_gate=_gate,_sim=image,_hide=true,Size=size};
                viewport.AddChild(child);
                _panes.Add(new(viewport,child,viewport.GetTexture()));
            }
            var item=_panes[i];
            if(item.Port.Size!=size){item.Port.Size=size;item.Child.Size=size;}
            var childView=item.Child;
            childView._ui=Math.Clamp(_ui*.94f,.74f,2);
            childView._width=size.X/childView._ui;childView._height=size.Y/childView._ui;
            childView._sim.Now.Worlds[0]=group;
            childView._sim.Scenario=_sim.Scenario;
            childView._sim.View=View.Copy();
            childView.View.Visible[0]=View.Visible[i];
            childView._paneReference=View.LocalFrames?group:W;
            childView.View.ShowPeri=false;
            childView.RedrawExport();
        }
    }
    private void SplitPanel()
    {
        Box(R(0,62,_width,_height-62),Desk,0);
        Section(23,96,"同步分屏","compare",Blue);
        Txt("各组同步推进，单击切换主宇宙。",156,97,13,Dim,318);
        Button(R(CX+90,78,176,35),"splitFrame",View.LocalFrames?"各组独立参考系":"共用主组参考系",
            ()=>View.LocalFrames=!View.LocalFrames,View.LocalFrames,"target","在统一坐标和各组自身坐标之间切换",sz:13);
        Button(R(CX-83,78,74,35),"split2","2D",()=>CameraMode(true),View.Ortho);
        Button(R(CX-2,78,74,35),"split3","3D",()=>CameraMode(false),!View.Ortho);
        Button(R(_width-311,78,131,35),"splitAll","全景",Fit,icon:"home");
        Button(R(_width-169,78,147,35),"toOverlay","轨迹叠加",()=>View.Split=false,true,"compare");
        int n=SelectedPeri();
        for(int i=0;i<_sim.Worlds.Length;i++){
            int index=i;var g=_sim.Worlds[i];var r=Tile(i);
            var color=GroupColor(g);
            if(i<_panes.Count)DrawTextureRect(_panes[i].Texture,r,false);
            DrawRect(r,i==_sim.Active?color:Hover(r)?Dim:Line,false,i==_sim.Active?1.8f:1,true);
            var title=R(r.Position.X+14,r.Position.Y+14,162,36);
            Box(title,Panel,9,Edge);
            Mono(g.Name,title.Position.X+15,title.GetCenter().Y,17,color);
            Txt(LawLabel(g.Law),title.Position.X+47,title.GetCenter().Y,14,TextInk,108);
            if(n>=0){
                var tag=R(r.Position.X+14,r.End.Y-43,193,30);
                Box(tag,Panel,8,Edge);Mid("#"+n+"     "+DriftText(g,n),tag,13,color);
            }
            Hit(r,"pane"+i,()=>ChooseWorld(index),"选择主宇宙 "+g.Name+"    "+ShortLaw(g.Law));
            Box(R(r.End.X-52,r.Position.Y+11,40,38),Panel,9,Edge);
            Symbol(R(r.End.X-52,r.Position.Y+11,40,38),"paneVisible"+i,View.Visible[i]?"eye":"hide","仅切换这一组的拖尾",()=>View.Visible[index]=!View.Visible[index]);
        }
        if(_sim.Worlds.Length==3){
            var r=Tile(3);Mid("当前只显示保留的三组",r,16,Dim);
        }
        Txt("主宇宙  "+W.Name,25,_height-75,15,GroupColor(W));
        Txt(FrameLabel+"   ·   "+(W.Planar?"二维物理":"三维物理"),25,_height-47,13,Dim);
        Right("右键旋转  ·  中键平移  ·  滚轮缩放",_width-22,_height-58,13,Soft,245);
    }
}
