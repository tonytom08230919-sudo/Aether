using Aether.Physics;
using Godot;

namespace Aether;

public partial class Main
{
    private readonly record struct ResultRow(string Title,string Detail,string Icon,Action Action,Body? Body=null);
    private readonly List<ResultRow> _results=[];
    private string[] _exampleResults=[];
    private string _findTitle="",_findReturn="";
    private int _selectedResult,_firstResult;
    private Action<int>? _pickBody;
    private const int VisibleResults=8;
    private void QuickFind()
    {
        if(_creating!=null){Notice("请先完成或取消放置。");return;}
        _exampleResults=Examples();
        PickFromList("快速查找",null);
    }
    private void PickFromList(string title,Action<int>? pick)
    {
        _findTitle=title;_findReturn=_modal;_pickBody=pick;
        Modal("find");_entry.Text="";_entry.MaxLength=80;
        _entry.PlaceholderText=pick==null?"查工具、参数、示例、天体或 #编号":"按名称或 #编号筛选";
        _entry.Show();PlaceEntry();_entry.GrabFocus();FilterResults();
    }
    private void FilterResults()
    {
        if(_modal!="find")return;
        _results.Clear();_firstResult=_selectedResult=0;
        string q=_entry.Text.Trim();
        bool Match(string s)=>s.Contains(q,StringComparison.OrdinalIgnoreCase);
        if(_pickBody==null){
            void Item(string label,string icon,string shortcut,Action fn,string terms=""){
                if(Match(label+" "+shortcut+" "+terms))_results.Add(new(label,shortcut,icon,fn));
            }
            Item("时间线与事件","history","L",()=>Modal("timeline"),"历史 分支 回放 回溯 拖动 timeline");
            Item("自动暂停","clock","时间线",OpenAlarm,"定时 停止 接触 近心点 步数 alarm");
            Item("天体观测台","target","I",Readings,"跟踪 参照 配对 距离 速度");
            Item("平行对照","compare","C",()=>Modal("compare"),"微扰 指数 四组");
            Item("编辑定律","tune","物理",()=>Modal("rules"),"牛顿 手绘 曲线 公式 引力 碰撞");
            Item("实验分析","chart","图表",()=>Navigate(Page.Analysis),"误差 绘图 进动");
            Item("步长与精度","compass","分析",()=>Modal("precision"),"复核 收敛 dt");
            Item("区间复算与导出","download","CSV",()=>Modal("export"),"轨道 数据");
            Item("按步定位","step","时间线",JumpStepInput,"跳转 回看");
            Item("按时刻定位","clock","时间线",JumpTimeInput,"跳转 时间 回看");
            if(_sim.Reviewing)Item("回到最新","history","End",GoLatest);
            Item("回到起点","reset","R",JumpStart);
            Item("添加天体","plus","B",()=>Modal("add"),"新建 星球");
            Item("组合天体","orbits","探索",OpenBuilder,"生成 双星 星团 卫星");
            Item("单位与参考系","compass","显示",()=>Modal("units"),"共转 惯性 质心 坐标 米 千米");
            Item("视角复位","home","Home",Fit,"全景 镜头");
            Item("算力与算法","tune","K",Processing,"树近似 性能 测速");
            Item("轨道艺术","star","创作",()=>Navigate(Page.Studio),"曝光 壁纸 视频");
            Item("轨道作品集","star","F3",OpenPlates,"模板");
            Item("实验手册","book","F2",()=>OpenClass(),"课堂 教学");
            Item("挑战与解法","flag","F4",()=>Modal("challenge"),"题目");
            Item("新手引导与帮助","book","F1",()=>Modal("help"),"快捷键 参数");
            Item("打开收藏","open","Ctrl O",()=>Modal("open"),"读取 存档");
            Item("保存工程","save","Ctrl S",SaveDialog,"存档");
            if(q!="")foreach(string file in _exampleResults)
                Item(Path.GetFileNameWithoutExtension(file),"open","示例工程",()=>ReadSaved(file),"示例");
        }
        string idText=q.TrimStart('#','＃');
        bool numbered=int.TryParse(idText,out int number);
        foreach(var b in W.Bodies){
            if(numbered?b.Id!=number:!Match(b.Name)&&!Match(KindName(b.Kind)))continue;
            // Defer display strings until drawing the visible eight rows.
            _results.Add(new(b.Name,"","",static ()=>{},b));
            if(numbered)break;
        }
        if(_pickBody==null&&q!=""){
            foreach(var term in Terms){
                if(!Match(term.Name+" "+term.Unit+" "+term.Keys))continue;
                _results.Add(new(term.Name,"手册  ·  "+Topics[term.Group],"book",()=>{
                    Modal("help");_guideTab=1;FilterGuide(term.Group,term.Name);
                }));
            }
        }
        _dirty=true;
    }
    private void MoveResult(int delta)
    {
        _selectedResult=Math.Clamp(_selectedResult+delta,0,Math.Max(0,_results.Count-1));
        _firstResult=Math.Clamp(_firstResult,Math.Max(0,_selectedResult-VisibleResults+1),_selectedResult);
    }
    private void CloseFinder()
    {
        _entry.PlaceholderText="";_entry.Hide();_hits.Clear();_results.Clear();_dirty=true;
        _modal=_findReturn;_findReturn="";_pickBody=null;
        if(_modal=="")Dismiss();
    }
    private void PickResult(int index)
    {
        if(index<0||index>=_results.Count)return;
        var selected=_results[index];var pick=_pickBody;CloseFinder();
        if(selected.Body is {} body){
            if(pick!=null)pick(body.Id);
            else{Navigate(Page.Universe);_welcome=false;_foldLeft=_foldRight=false;SelectBody(body.Id,true);}
        }else RunCommand(selected.Action);
    }
    private void FinderDialog()
    {
        var (x,y,w)=Dialog(_findTitle,682,626);
        Txt(_results.Count==0?"没有找到匹配项":$"共 {_results.Count} 项",x,y+145,13,Dim,230);
        Right("↑ ↓ 选择     Enter 打开     Esc 返回",x+w,y+145,13,Dim,310);
        if(_results.Count==0){
            MiniOrbit(new(x+w*.5f,y+306),1.8f,3,ActionBlue);
            Mid("换个关键词，或试试天体编号",R(x,y+395,w,30),16,Soft);
            return;
        }
        for(int i=0;i<VisibleResults;i++){
            int n=_firstResult+i;if(n>=_results.Count)break;
            var item=_results[n];var r=R(x,y+167+52*i,w-10,48);var mid=r.GetCenter().Y;
            bool on=n==_selectedResult;
            if(on||Hover(r))Box(r,on?Highlight:Surface,11);
            if(item.Body!=null)Disc(item.Body,new(x+26,mid),11);
            else Icon(item.Icon,new(x+26,mid),19,on?ActionBlue:Soft);
            Txt(item.Title,x+53,mid,15,on?Blue:TextInk,w-290,HorizontalAlignment.Left,on?_bold:_normal);
            Right(item.Body is {} body?"#"+body.Id+"    "+KindName(body.Kind):item.Detail,r.End.X-44,mid,13,on?Blue:Dim,187);
            Icon(on?"arrow":"right",new(r.End.X-20,mid),16,on?Blue:Dim);
            Hit(r,"result"+n,()=>PickResult(n));
        }
        if(_results.Count>VisibleResults){
            float bar=Math.Max(16,412f*VisibleResults/_results.Count);
            Box(R(x+w-3,y+167,4,412),Surface,2);
            Box(R(x+w-3,y+167+(412-bar)*_firstResult/(_results.Count-VisibleResults),4,bar),SelectedEdge,2);
            Right($"{_firstResult+1} – {Math.Min(_results.Count,_firstResult+VisibleResults)}",x+w,y+601,12,Dim);
        }
    }
}
