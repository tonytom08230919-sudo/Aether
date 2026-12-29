using Godot;

namespace Aether;

public partial class Main
{
    private int _guideTab,_guideTopic,_termPage,_termIndex;
    private string _query="";
    private Term[] _filtered=[];
    private void GuideHome(){_guideTab=0;FilterGuide(0);}
    private void FilterGuide(int topic,string query="")
    {
        _query=query.Trim();_guideTopic=topic;_termPage=_termIndex=0;
        string token=_query.Replace('₀','0');
        _filtered=Terms.Where(t=>_query.Length==0?t.Group==topic:
            (t.Name+" "+t.Unit+" "+t.Meaning+" "+t.Try).Replace('₀','0').Contains(token,StringComparison.OrdinalIgnoreCase)
            ||t.Keys.Split(' ').Any(k=>string.Equals(k,_query,StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(t=>token.Length>0&&t.Name.Replace('₀','0').Contains(token,StringComparison.Ordinal))
            .ThenByDescending(t=>token.Length>0&&t.Name.Replace('₀','0').Contains(token,StringComparison.OrdinalIgnoreCase)).ToArray();
    }
    private void Help()
    {
        var (x,y,w)=Dialog(_lawHelp?"定律参数手册":"探索指南",1000,688,_lawHelp?"切换分类或搜索符号。关闭手册后返回原来的草稿。":"随时按 F1 回到这里。练习使用独立场景，开始前会自动保存当前实验的未保存修改。");
        if(_lawHelp)Section(x,y+126,"参数、单位与建议实验","book",Blue);
        else Segments(R(x,y+104,518,44),"guideTab",["动手练习","参数手册","快捷键","进阶实践"],_guideTab,n=>_guideTab=n);
        if(_guideTab!=1){
            Button(R(x+w-378,y+105,182,42),"classicBook","十组经典实验",()=>OpenClass(_sim.Lab?.Card.IsLaw==true?"ellipse":""),true,"galaxy");
            Button(R(x+w-183,y+105,183,42),"lawBook","定律入门",()=>OpenClass("formula"),true,"tune");
        }
        if(_guideTab==0)LessonChoices(x,y,w);
        if(_guideTab==1)ParameterGuide(x,y,w);
        if(_guideTab==2)KeyboardGuide(x,y,w);
        if(_guideTab==3)WorkshopGuide(x,y,w);
        Stroke(x,y+601,x+w,y+601,Line);
        Txt("模拟会在阅读时暂停。",x,y+643,14,Dim,220);
        if(!_lawHelp)Button(R(x+203,y+621,138,42),"helpPlates","作品集   F3",OpenPlates,icon:"star");
        if(!_lawHelp)Button(R(x+353,y+621,135,42),"helpPuzzles","挑战   F4",()=>Modal("challenge"),icon:"target");
        if(!_lawHelp)Button(R(x+500,y+621,130,42),"helpScale","算力   K",Processing,icon:"chart");
        if(!_lawHelp)Button(R(x+w-295,y+621,160,42),"helpPresets","打开实验库",()=>Modal("library"),icon:"galaxy");
        Button(R(x+w-117,y+621,117,42),"finishHelp",_lawHelp?"返回草稿":"返回",Dismiss,primary:true);
    }
    private void LessonChoices(float x,float y,float w)
    {
        for(int i=0;i<3;i++){
            var r=R(x+(w+16)/3*i,y+176,(w+16)/3-16,393);
            var tint=new[]{Blue,Gold,Sky}[i];int n=i;
            Box(r,Sheet,17,Edge);
            float a=r.Position.X+20,inner=r.Size.X-40;
            Tag(new[]{"第一次使用","回溯练习","随手查阅"}[i],a,r.Position.Y+35,tint);
            MiniOrbit(r.GetCenter()-new Vector2(0,84),1.73f,new[]{0,2,3}[i],tint);
            Txt(new[]{"搭起第一条轨道","改写一次相遇","看懂参数"}[i],a,y+371,20,TextInk,inner,HorizontalAlignment.Left,_bold);
            TextBlock(new[]{"从空白画布开始。亲手放一颗恒星和一颗行星，看它们怎样绕转。","让两颗行星相遇并合并。回到相遇前，只改一次速度，让它们擦肩而过。","查找一个参数，看看它控制什么、用什么单位，以及第一次该怎么调。"}[i],a,y+416,inner,15,Soft,25,4);
            Button(R(a,y+504,inner,43),"lesson"+i,new[]{"开始放置","进入合并实验","打开参数手册"}[i],()=>{
                if(n==2)_guideTab=1;else BeginLesson(n==0?Lesson.Orbit:Lesson.Impact);
            },i!=0,"arrow",primary:i==0);
        }
    }
    private void ParameterGuide(float x,float y,float w)
    {
        var search=R(x+w-350,y+105,350,42);
        Box(search,Hover(search)?Highlight:Surface,10,Edge);
        Icon("search",new(search.Position.X+21,y+126),17,Sky);
        Txt(_query==""?"搜索名称、符号或单位":_query,search.Position.X+43,y+126,14,_query==""?Dim:TextInk,262);
        Hit(search,"searchTerm",()=>EditText("搜索参数",_query,s=>FilterGuide(_guideTopic,s),
            "试试 vX、r0、γ、p、θ、四极矩、渐变、曝光或干预。清空后回到当前分类。",40));
        if(_query!="")Symbol(R(search.End.X-38,y+109,34,34),"clearSearch","close","清空搜索",()=>FilterGuide(_guideTopic));
        float top=y+176;
        for(int k=0;k<Topics.Length;k++){
            int j=k;var rr=R(x,top+k*31,159,29);
            bool on=_query==""&&k==_guideTopic;
            if(on||Hover(rr))Box(rr,on?Highlight:Surface,11);
            Icon(new[]{"galaxy","orbits","impact","cube","chart","camera","compare","edit","tune","target","chart","star","download"}[k],new(x+24,rr.GetCenter().Y),17,on?Blue:Dim);
            Txt(Topics[k],x+47,rr.GetCenter().Y,15,on?Blue:Soft);
            Hit(rr,"topic"+j,()=>FilterGuide(j));
        }
        Stroke(x+174,top,x+174,y+569,Line);
        float list=x+190;
        if(_filtered.Length==0){
            Mid("找不到相关参数，试试更短的词或左侧分类。",R(list,top,w-190,361),16,Dim);return;
        }
        for(int i=0;i<8;i++){
            int j=_termPage*8+i;if(j>=_filtered.Length)break;
            var q=R(list,top+44*i,274,40);bool on=j==_termIndex;
            if(on||Hover(q))Box(q,on?Highlight:Surface,10);
            Txt(_filtered[j].Name,list+14,q.GetCenter().Y,15,on?TextInk:Soft,231);
            if(on)Icon("right",new(list+253,q.GetCenter().Y),14,Sky);
            Hit(q,"term"+j,()=>_termIndex=j);
        }
        if(_filtered.Length>8)Pages(list,y+538,_termPage,(_filtered.Length+7)/8,n=>{_termPage=n;_termIndex=n*8;});
        Right(_filtered.Length+" 项",list+258,y+555,13,Dim,80);
        var term=_filtered[_termIndex];
        float a=x+482;var r=R(a,top,w-482,396);
        Box(r,Sheet,16,Edge);
        float col=r.Size.X-50;a+=25;
        Tag(Topics[term.Group],a,top+37,Sky);
        Txt(term.Name,a,top+84,21,TextInk,col,HorizontalAlignment.Left,_bold);
        Txt(term.Unit,a,top+120,14,Gold,col);
        TextBlock(term.Meaning,a,top+164,col,16,TextInk,26,4);
        Stroke(a,top+262,a+col,top+262,Line);
        Txt("试一试",a,top+290,15,Blue,col,HorizontalAlignment.Left,_bold);
        TextBlock(term.Try,a,top+325,col,14,Soft,22,3);
    }
    private void KeyboardGuide(float x,float y,float w)
    {
        (string Key,string Detail)[] keys=[
            ("左键 · 双击","选择天体 · 靠近表面"),("右键拖动","绕中心旋转，俯视时平移"),("滚轮 · 中键拖动","缩放 · 平移"),
            ("W A S D   Q E","飞行与升降，按住 Shift 加速"),("2 / 3 · Tab","俯视与空间镜头"),("Home · F · Z","全景 · 跟随 · 近观"),
            ("H · F11 · F12","沉浸 · 全屏 · 截图"),("Esc","取消放置、关闭窗口或退出沉浸"),
            ("空格 · ← · →","播放或暂停 · 后退与前进"),("[  /  ] · R · End","调速 · 回起点 · 回到最新"),
            ("N · B · C","新建 · 添加天体 · 平行对照"),("I · J · V","观测台 · 几何 · 矢量"),
            ("T · G · M","轨迹 · 网格 · 数学视图"),("K · L","计算设置 · 时间线"),
            ("Ctrl S / O / Z","保存 · 打开 · 回看修改前"),("Ctrl K · F1","快速查找 · 新手引导和手册"),
            ("拖动时间轴","左右回看，松手后暂停"),("时间轴滚轮 · 双击","缩放时间轴 · 恢复全段")];
        for(int i=0;i<keys.Length;i++){
            float a=x+(w+37)*.5f*(i/9),b=y+185+38*(i%9);
            Txt(keys[i].Key,a,b,15,Blue,154);
            Txt(keys[i].Detail,a+156,b,15,Soft,w/2-166);
            Stroke(a,b+18,a+w/2-17,b+18,Line);
        }
        Txt("F2 实验手册　 F3 轨道作品集　 F4 轨道挑战　 Mac 上可用 Command 代替 Ctrl。",x,y+556,14,Dim,w-182);
        Button(R(x+w-164,y+536,164,39),"helpChallenge","设计挑战",()=>Modal("challenge"),icon:"target");
    }
}
