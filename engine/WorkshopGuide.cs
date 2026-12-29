using Godot;
using Aether.Physics;
namespace Aether;

public partial class Main
{
    private int _route;
    private sealed record Route(string Goal,string Key,string Icon,int Category,string Title,string Context,
        string[] Steps,string Outcome,string Action);
    private static readonly Route[] Routes=[
        new("做一张壁纸","F3","star",11,"把一条椭圆变成花瓣","日冕花   ·   从积分轨迹到竖屏壁纸",
            ["在作品集中选「日冕花」，打开已演化的作品。按 H 看全幅，再按 H 返回。",
             "在「轨迹」里选择距首星距离着色。比较内圈和外圈，再换一组渐变。",
             "在「导出」中预览手机 4K 构图，确认花瓣完整后保存静帧。"],
            "导出时实验保持暂停。回到工作室，检查时刻没有改变。","选择日冕花"),
        new("测一次精度","K","chart",10,"给星团选开角","自引力星团   ·   先比较误差，再决定是否提速",
            ["在底部新建 768 颗的自引力星团。按空格暂停，再按 K。",
             "选「开角扫描」，扫描六档。一起看相对均方根和单体 P95，点开快照看单体最大差异。",
             "点一行，再选「短程轨道」做复算。对比树近似与缩短步长各带来多大变化。"],
            "再用「本机测速」比速度。确认误差可接受后才应用，播放时看实际 T/s。","进入算力与精度"),
        new("解一道挑战","F4","target",9,"试着穿过光环","限时抵达   ·   保持其他条件相同，只改次星速度",
            ["在入门挑战中选「穿过光环」。先看目标半径和允许进入的时间。",
             "把次星速度的 Y 分量改为 0.91，播放至暂停。重新尝试，再按提示换一个速度。",
             "在「比较与复算」中叠看两次轨迹，拖动时刻，观察哪次更接近目标球心。"],
            "相机投影可能让轨迹看似相交。判定使用三维距离和计算步。","选择穿过光环"),
        new("分享一个版本","Ctrl O","open",12,"留住原作，带走副本","收藏馆   ·   工程和空白题目分别导出",
            ["先用 Ctrl S 保存实验。在收藏馆点「复制」，输入新名字，给副本加星标。",
             "打开副本，按 Ctrl O 选「导出当前工程」。若只想出题，去 F4 导出空白题目。",
             "把 .aether 文件拖入另一份同版程序。按 L 看历史，按 F4 查看挑战。"],
            "完整工程带有尝试与解法。星标仅在本机可见，空白题目从零次干预开始。","打开收藏馆")
    ];
    private void WorkshopGuide(float x,float y,float w)
    {
        for(int i=0;i<Routes.Length;i++){
            int choice=i;var item=Routes[i];bool active=i==_route;
            var row=R(x,y+174+74*i,218,65);
            Box(row,active?Highlight:Hover(row)?Highlight:Surface,11,active?Blue:Edge);
            Icon(item.Icon,new(x+27,row.GetCenter().Y),21,active?Blue:Dim);
            Txt(item.Goal,x+52,row.Position.Y+21,16,active?Blue:TextInk,147);
            Mono(item.Key,x+52,row.Position.Y+44,13,active?Blue:Dim,147);
            Hit(row,"route"+i,()=>_route=choice);
        }
        var route=Routes[_route];
        DrawTextureRect(Miniature(Presets.Plates[new[]{0,4,3,1}[_route]]),R(x,y+471,218,122.625f),false);
        float left=x+250,width=w-250;
        Txt(route.Title,left,y+196,23,TextInk,width,HorizontalAlignment.Left,_bold);
        Txt(route.Context,left,y+231,14,Sky,width);
        Stroke(left,y+257,x+w,y+257,Line);
        for(int i=0;i<3;i++){
            float top=y+287+i*73;
            var disk=new Vector2(left+15,top);
            DrawCircle(disk,15,Alpha(Blue,.12f),true,-1,true);
            Mid((i+1).ToString(),R(left,top-15,30,30),14,Blue,_mono);
            TextBlock(route.Steps[i],left+47,top,width-51,16,TextInk,24,2);
        }
        TextBlock(route.Outcome,left,y+496,width,14,Gold,21,2);
        Button(R(left,y+543,184,41),"routeTerms","查相关参数",()=>{FilterGuide(route.Category);_guideTab=1;},icon:"book");
        Button(R(x+w-227,y+543,227,41),"startRoute",route.Action,()=>{
            switch(_route){
                case 0:OpenPlates();_plate=0;break;
                case 1:Processing();_reviewPage=2;break;
                case 2:Modal("challenge");_goalPage=0;_puzzle=2;break;
                case 3:Modal("open");break;
            }
        },icon:"arrow",primary:true);
    }
}
