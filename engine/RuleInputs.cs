using Godot;
using Aether.Physics;
namespace Aether;

public partial class Main
{
    private int _subject,_source;
    private double _probeR,_probeV,_probeT;
    private void ReadInputs()
    {
        _probeT=W.Time;_probeR=1;_probeV=0;_lawError="";
        if(W.Bodies.Count<2)return;
        var a=W.Bodies[_subject];var b=W.Bodies[_source];
        _probeR=(a.R-b.R).Length;_probeV=(a.U-b.U).Length;
    }
    private static string NormalizeFormula(string s)
    {
        return s.Replace("²","^2").Replace("³","^3").Normalize(System.Text.NormalizationForm.FormKC).Replace('−','-')
            .Replace('×','*').Replace('÷','/').Replace("π","pi");
    }
    private void FormulaEditor(float x,float t,float w)
    {
        var q=_rules;
        Section(x,t,"径向力 × f","edit",Blue);
        Right($"p = {Num(q.P)}      r₀ = {Num(q.R0)} L",x+w,t,15,Gold,400);
        var r=R(x,t+25,w,52);
        Box(r,Hover(r)?Highlight:Sheet,11,Alpha(Blue,.45f));
        Mono("f = "+(q.Formula==""?"1":q.Formula),x+18,r.GetCenter().Y,17,q.Formula==""?Dim:TextInk,w-151);
        Right("编辑公式",x+w-42,r.GetCenter().Y,14,Blue);
        Icon("edit",new(x+w-22,r.GetCenter().Y),16,Blue);
        Hit(r,"expression",()=>EditText("输入无量纲乘子 f",q.Formula,s=>{
            string expression=NormalizeFormula(s);
            if(expression.Length>0)_=new ScalarFormula(expression);
            q.Formula=expression;q.LegacyVelocity=false;
        },ParameterHint("expression"),320));
        void Set(string formula){q.LegacyVelocity=false;q.Formula=formula;_lawError="";}
        Button(R(x,t+90,170,38),"newtonFormula","重建牛顿力",()=>{Set("(r0/r)^2");q.P=0;},true,"reset",
            "同时设 p = 0。保留当前 G、参考距离、软化及其他修正。");
        Button(R(x+182,t+90,141,38),"speedFormula","速率示例",()=>Set("1/(1+0.1*v^2)"),hint:"仅替换乘子 f，保留当前 p");
        Button(R(x+335,t+90,141,38),"timeFormula","时间示例",()=>Set("1+0.1*cos(t)"),hint:"仅替换乘子 f，保留当前 p");
        Button(R(x+488,t+90,141,38),"massFormula","质量示例",()=>Set("m1/(m1+m2)"),hint:"仅替换乘子 f，保留当前 p");
        Button(R(x+641,t+90,135,38),"clearFormula","清空公式",()=>Set(""),hint:"保持当前指数 p 不变");
        Button(R(x+w-184,t+90,184,38),"testFormula","代入数值核对",()=>_ruleTab=6,true,"chart");
        float right=x+502;
        Txt("变量    /    内部单位",x,t+161,16,TextInk,480,HorizontalAlignment.Left,_bold);
        Txt("r   真实距离      v   相对速率      t   模拟时刻",x,t+198,15,Soft);
        Txt("m1、m2   依天体编号从小到大排列的质量",x,t+230,15,Soft);
        Txt("r0   参考距离      p   指数      g   调制前的 G",x,t+262,15,Soft);
        Txt("pi、e   常量       三角函数使用弧度",x,t+294,15,Soft);
        Stroke(right-28,t+154,right-28,t+319,Line);
        Txt("运算    /    请显式写出乘号",right,t+161,16,TextInk,460,HorizontalAlignment.Left,_bold);
        Mono("+  -  *  /  ^  ( )     min(a,b)   max(a,b)",right,t+198,15,Sky);
        Mono("sin  cos  exp  log  abs  sqrt  tanh",right,t+230,15,Sky);
        TextBlock("f 与手绘值相乘。重建牛顿力会将 p 设成 0，需另行关闭软化和其他修正。清空公式后记得把 p 改回 2。",right,t+271,w-503,14,Gold,22,3);
    }
    private void RuleSelector(float x,float y,float w,bool subject)
    {
        int i=subject?_subject:_source;
        string key=subject?"ruleTarget":"ruleSource";
        Txt(subject?"受力对象":"引力源",x,y,14,Soft,88);
        if(W.Bodies.Count==0||!subject&&W.Bodies.Count==1){
            Txt("请先添加天体",x+105,y,14,Dim);return;
        }
        void Select(int n){
            if(subject){if(_source==n)_source=_subject;_subject=n;}
            else{if(_subject==n)_subject=_source;_source=n;}
            ReadInputs();
        }
        var b=W.Bodies[i];
        Symbol(R(x+83,y-18,35,36),key+"Left","left","上一个",()=>Select((i+W.Bodies.Count-1)%W.Bodies.Count));
        var r=R(x+120,y-19,w-161,38);
        Box(r,Hover(r)?Highlight:Surface,10,Edge);
        Disc(b,new(x+142,y),9);
        Txt($"#{b.Id}  {b.Name}",x+163,y,14,TextInk,r.Size.X-146);
        Right(b.Mode switch{Gravity.Mutual=>"双向",Gravity.Passive=>"仅受力",_=>"无引力"},r.End.X-12,y,13,b.Mode==Gravity.Mutual?Blue:Gold,85);
        Hit(r,key,()=>WholeNumber("输入天体编号",b.Id,1,W.NextId-1,id=>{
            int n=W.Bodies.FindIndex(v=>v.Id==id);
            if(n<0)throw new ArgumentException("此编号在当前宇宙中不存在。");
            Select(n);
        },key));
        Symbol(R(x+w-36,y-18,35,36),key+"Right","right","下一个",()=>Select((i+1)%W.Bodies.Count));
    }
    private void PairEditor(float x,float t,float w)
    {
        var q=_rules;float col=w/2-27,a=x+w-col;
        RuleSelector(x,t+10,col,true);RuleSelector(a,t+10,col,false);
        Stroke(x,t+51,x+w,t+51,Line);
        Section(x,t+82,"配对方向","compare",Blue);
        Switch(x,t+124,"signed","所有天体使用引力符号",q.SignedPairs,()=>q.SignedPairs=!q.SignedPairs,col);
        if(W.Bodies.Count>=2){
            int id=W.Bodies[_subject].Id,j=W.Bodies[_source].Id;
            int? factor=q.PairOverride(id,j);
            Segments(R(x,t+153,col,43),"pair",["沿用","+1","−1","屏蔽"],factor switch{1=>1,-1=>2,0=>3,_=>0},i=>{
                try{q.SetPair(id,j,i switch{1=>1,2=>-1,3=>0,_=>(int?)null});_lawError="";}
                catch(ArgumentException ex){_lawError=ex.Message;}
            });
            int sign=q.Sign(W.Bodies[_subject],W.Bodies[_source]);
            Txt($"#{id} 与 #{j}   ·   当前符号乘积 {(sign>0?"+1":sign<0?"−1":"0")}",x,t+221,14,Blue,col);
            TextBlock("沿用时取双方符号乘积，开关关闭则取 +1。指定后会覆盖这对的乘积，仍要乘 G 和其他修正。屏蔽不影响碰撞。",x,t+250,col,14,Soft,21,3);
            Button(R(x,t+298,180,36),"testPair","核对这对的力",()=>_ruleTab=6,true,"chart");
            if(q.Pairs.Length>0)Button(R(x+196,t+298,180,36),"nextPair",$"查看配对  ·  {q.Pairs.Length}",()=>{
                var k=Array.FindIndex(q.Pairs,p=>p.A==Math.Min(id,j)&&p.B==Math.Max(id,j));
                var pair=q.Pairs[(k+1)%q.Pairs.Length];
                _subject=W.Bodies.FindIndex(b=>b.Id==pair.A);
                _source=W.Bodies.FindIndex(b=>b.Id==pair.B);ReadInputs();
            });
        }else TextBlock("至少需要两颗天体才可指定配对。",x,t+175,col,15,Dim);
        Section(a,t+82,"单体额外加速度    /    L/T²","arrow",Gold);
        if(W.Bodies.Count==0){Txt("请先添加一颗天体。",a,t+127,15,Dim);return;}
        int target=W.Bodies[_subject].Id;
        Txt($"仅施加到 #{target}。与均匀外场、阻力叠加。",a,t+124,14,Soft,col);
        var v=q.Extra(target);
        for(int i=0;i<(W.Planar?2:3);i++){
            int n=i;var value=Component(v,i);
            Row(a,t+167+40*i,col,"惯性系  a"+Axes[i],Num(value,9),"extra"+i,
                ()=>Numeric("单体加速度  a"+Axes[n],value,m=>q.SetExtra(target,Component(v,n,m)),-1e24,1e24));
        }
        Button(R(a,t+298,180,36),"removeExtra","清除此天体的加速",()=>q.SetExtra(target,V.Zero));
        if(q.Extras.Length>0)Button(R(a+196,t+298,180,36),"nextExtra",$"查看单体  ·  {q.Extras.Length}",()=>{
            int i=Array.FindIndex(q.Extras,d=>d.Id==target);int id=q.Extras[(i+1)%q.Extras.Length].Id;
            int j=W.Bodies.FindIndex(b=>b.Id==id);if(j==_source)_source=_subject;_subject=j;ReadInputs();
        });
    }
}
