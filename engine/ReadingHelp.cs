using Aether.Physics;
using Godot;

namespace Aether;

public partial class Main
{
    private string _readingReturn="";
    private int _answer=-1;
    private static string ReadingUnit(string unit)=>unit=="1"?"无量纲":unit;
    private static string WithUnit(double value,int digits,string unit)=>Num(value,digits)+
        (unit=="1"?"":unit=="°"?"°":" "+unit);

    private void ExplainReadings()
    {
        if(_modal is not ("class" or "results"))return;
        _readingReturn=_modal;_answer=-1;Modal("readingHelp");
    }
    private LabCard ReadingCard=>_readingReturn=="class"?_card:_sim.Lab!.Card;
    private void ReadingHelp()
    {
        var card=ReadingCard;
        var guide=card.Guide;
        var (x,y,w)=Dialog("读数说明   /   "+card.Title,1000,684,
            "每张图的横轴都是模拟时间。选中一项读数，就能查看它随时间的变化。");
        for(int i=0;i<3;i++){
            float top=y+102+89*i;
            Box(R(x,top,w,80),Sheet,11,Edge);
            Mono((i+1).ToString("00"),x+17,top+26,13,Dim,26);
            Txt(card.Quantities[i],x+51,top+26,16,Blue,170,HorizontalAlignment.Left,_bold);
            Txt(ReadingUnit(card.Units[i]),x+51,top+54,13,Sky,170);
            Stroke(x+226,top+14,x+226,top+66,Line);
            var detail=guide.Meanings[i];
            bool single=TextSize(detail,15)<=w-271;
            TextBlock(detail,x+249,top+(single?40:28),w-270,15,TextInk,24,2);
        }
        Section(x,y+399,"想一想","target",Gold);
        Txt(guide.Prompt,x+122,y+399,16,TextInk,w-126,HorizontalAlignment.Left,_bold);
        float half=(w-14)*.5f;
        for(int index=0;index<2;index++){
            int j=index;
            Button(R(x+j*(half+14),y+429,half,46),"answer"+j,(j==0?"A    ":"B    ")+guide.Answers[j],
                ()=>_answer=j,_answer==j,sz:15);
        }
        bool answered=_answer>=0,correct=_answer==guide.Correct;
        Box(R(x,y+490,w,102),correct?Highlight:answered?Cream:Surface,12);
        if(answered){
            Txt(correct?"答对了":"再对照一下",x+19,y+516,15,correct?Blue:Gold,w-40,HorizontalAlignment.Left,_bold);
            TextBlock(guide.Explanation,x+19,y+547,w-38,14,TextInk,22,2);
        }else{
            Txt("先选一个答案，再用观测结果验证。",x+20,y+526,15,Sky,w-40);
            Txt("你可以反复选择。这里的操作不会改变实验或时间。",x+20,y+557,14,Soft,w-40);
        }
        Txt("F1 或 Esc 返回。读数使用内部单位 L、M、T 或图中标注的单位。",x,y+638,13,Dim,w-220);
        Button(R(x+w-185,y+616,185,44),"backReading",_readingReturn=="class"?"返回实验手册":"返回观测曲线",Dismiss,primary:true);
    }
}
