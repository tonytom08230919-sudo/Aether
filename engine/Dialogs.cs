using Godot;
using Aether.Physics;
using System.Globalization;
namespace Aether;
public partial class Main
{
    private LineEdit _entry=null!;
    private string _editTitle="",_editHelp="",_returnTo="",_error="";
    private Term? _editTerm;
    private bool _tryHint;
    private Action<string>? _accept;
    private bool _libPlanar;
    private int _seed=42,_particleCount=1024;
    private int _plane;
    private double _perturb=1e-7;
    private PerturbAxis _perturbAxis;
    private int _perturbId;
    private double[] _powers=[2,2.001,2.01,2.1];
    private string[] _fileList=[];
    private int _filePage,_branchPage;
    private int _eventPage;
    private string Saves=>Path.Combine(_root,"Universes");
    private string Exports=>Path.Combine(_root,"Exports");
    private string Stamp=>DateTime.Now.ToString("yyyyMMdd-HHmmss-fff",CultureInfo.InvariantCulture);
    private void InitEditor()
    {
        _entry=new LineEdit{Visible=false,SelectAllOnFocus=true,MaxLength=240,ContextMenuEnabled=true};
        _entry.AddThemeFontOverride("font",_normal);
        _entry.AddThemeColorOverride("font_color",TextInk);
        _entry.AddThemeColorOverride("caret_color",Blue);
        _entry.AddThemeColorOverride("font_selected_color",TextInk);
        _entry.AddThemeColorOverride("selection_color",new Color("b7d6ff"));
        var style=new StyleBoxFlat{BgColor=White,BorderColor=Alpha(Blue,.6f),ContentMarginLeft=15,ContentMarginRight=15};
        style.SetBorderWidthAll(1);style.SetCornerRadiusAll(9);
        _entry.AddThemeStyleboxOverride("normal",style);
        _entry.AddThemeStyleboxOverride("focus",style);
        _entry.AddThemeColorOverride("font_placeholder_color",Dim);
        _entry.TextChanged+=_=>{lock(_gate)FilterResults();};
        _entry.TextSubmitted+=_=>{lock(_gate)AcceptText();};
        AddChild(_entry);
        Directory.CreateDirectory(Saves);Directory.CreateDirectory(Exports);
    }
    private void Modal(string id)
    {
        if(_modal=="")_resume=!_paused;
        if(_hide)_hide=false;
        Pause();_keys.Clear();_drag="";_error="";_modal=id;_entry.Hide();_inModal=false;
        _hits.Clear();_dirty=true;_toast="";
        if(id=="library"){_libPlanar=W.Planar;_shelf=0;}
        if(id=="help"){_lawHelp=false;GuideHome();}
        if(id=="rules")OpenRules();
        if(id=="dimension")_plane=0;
        if(id=="compare"){
            _perturbId=W.PairTarget?.Id??-1;
            _powers=[2,2.001,2.01,2.1];
        }
        if(id=="compare"&&W.Planar&&_perturbAxis is PerturbAxis.Z or PerturbAxis.Vz)_perturbAxis=PerturbAxis.X;
        if(id=="open")OpenShelf();
        if(id=="timeline")OpenHistory();
        if(id=="export")OpenInterval();
        if(id=="challenge")StartGoalDialog();
    }
    private void Dismiss()=>Dismiss(true);
    private void Dismiss(bool resume)
    {
        if(_modal=="busy")return;
        if(_modal=="revision"){ReturnRevision();return;}
        if(_modal=="find"){CloseFinder();return;}
        if(_modal=="trackPair"){_hits.Clear();_modal="observe";return;}
        _entry.Hide();_error="";_hits.Clear();_drag="";
        if(_modal=="help"&&_lawHelp){_modal="rules";_lawHelp=false;_dirty=true;return;}
        if(_modal=="readingHelp"){_modal=_readingReturn;_readingReturn="";_answer=-1;_dirty=true;return;}
        if(_modal=="trialPaths"){_modal="challenge";_dirty=true;return;}
        if(_modal=="class"){
            StopDiagram();
            if(_classReturn!=""){_modal=_classReturn;_classReturn="";return;}
        }
        if(_modal=="edit"&&_returnTo!=""){_modal=_returnTo;_returnTo="";return;}
        _modal="";
        if(resume&&_resume&&_creating==null)_paused=false;
        _resume=false;_dirty=true;
    }
    private void EditText(string title,string text,Action<string> fn,string help="",int max=160)
    {
        _tryHint=false;_editTerm=null;
        if(UnderMouse() is {} zone)Glossary.TryGetValue(zone.Name,out _editTerm);
        _returnTo=_modal;Modal("edit");_editTitle=title;_accept=fn;_editHelp=help;
        _entry.MaxLength=max;
        _entry.Text=text;_entry.Show();PlaceEntry();_entry.GrabFocus();_entry.SelectAll();
    }
    private void PlaceEntry()
    {
        var sz=(int)Math.Round(_ui*18);
        if(_entry.GetThemeFontSize("font_size")!=sz)_entry.AddThemeFontSizeOverride("font_size",sz);
        if(_modal=="find"){
            _entry.Position=new Vector2(CX-313,CY-246)*_ui;_entry.Size=new Vector2(626,51)*_ui;return;
        }
        _entry.Position=new Vector2(CX-233,CY-49-(_tryHint?56:0))*_ui;_entry.Size=new Vector2(466,47)*_ui;
    }
    private void ToggleExample()
    {
        _tryHint=!_tryHint;PlaceEntry();_entry.GrabFocus();_dirty=true;
    }
    private void AcceptText()
    {
        if(_modal!="edit")return;
        try{
            var val=_entry.Text.Trim();
            _accept?.Invoke(val);
            if(_returnTo=="rules")_lawError="";
            if(_modal=="edit")Dismiss();
        }catch(SimulationFault ex)when(ex.Kind=="改写确认"){AskRevision(AcceptText);}
        catch(Exception e){_error=e.Message;_entry.GrabFocus();}
        _dirty=true;
    }
    private void Numeric(string title,double number,Action<double> fn,double min=-1e32,double max=1e32,string help="")
    {
        if(help==""&&UnderMouse() is {} hit)help=ParameterHint(hit.Name);
        EditText(title,number.ToString("R",CultureInfo.InvariantCulture),s=>{
            // Accept the minus sign printed by the guide and full-width IME
            // input. Keep ambiguous grouping separators and units invalid.
            s=string.Create(s.Length,s,(span,text)=>{
                for(int i=0;i<text.Length;i++)span[i]=text[i] switch{
                    '−' or '－'=>'-', '＋'=>'+', '．' or '。'=>'.', 'Ｅ' or 'ｅ'=>'e',
                    >= '０' and <= '９'=>(char)('0'+text[i]-'０'),_=>text[i]
                };
            });
            if(!double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out var n)||!double.IsFinite(n)||n<min||n>max)
                throw new ArgumentException($"请输入 {Num(min)} 至 {Num(max)} 之间的有限数值。");
            fn(n);
        },help==""?"可用小数或科学记数法，如 0.001 或 1e-3。":help,40);
    }
    private (float X,float Y,float W) Dialog(string title,float width,float height,string? sub=null)
    {
        var x=CX-width*.5f;var y=CY-height*.5f;
        Card(R(x,y,width,height),20,true);
        Box(R(x+28,y+26,4,20),Sun,2);
        Txt(title,x+43,y+36,21,TextInk,width-109,HorizontalAlignment.Left,_bold);
        Symbol(R(x+width-53,y+18,35,35),"close","close","返回   ·   Esc",Dismiss);
        if(sub!=null)Txt(sub,x+29,y+69,13,Dim,width-57);
        return (x+28,y,width-56);
    }
    private void Dialogs()
    {
        switch(_modal){
            case "edit":{
                var (x,y,w)=Dialog(_editTitle,522,_tryHint?358:246);
                TextBlock(_error!=""?_error:_editHelp,x,y+148,w,13,_error!=""?Rose:Dim,20,2);
                if(_tryHint&&_editTerm is {} term){
                    Box(R(x,y+190,w,92),Highlight,12);
                    Txt("试一试",x+15,y+211,14,Blue,115,HorizontalAlignment.Left,_bold);
                    Right(term.Unit,x+w-16,y+211,13,Sky,w-132);
                    TextBlock(term.Try,x+15,y+240,w-30,14,TextInk,21,2);
                    y+=112;
                }
                if(_editTerm!=null)Button(R(x,y+186,148,38),"tryHint",_tryHint?"收起示例":"怎么调   F1",ToggleExample,icon:"book");
                Button(R(x+w-210,y+186,94,38),"cancel","取消",Dismiss);
                Button(R(x+w-105,y+186,105,38),"apply","确定",AcceptText,primary:true);
                break;
            }
            case "library":Library();break;
            case "class":ClassBook();break;
            case "results":LabResults();break;
            case "readingHelp":ReadingHelp();break;
            case "open":Gallery();break;
            case "body":BodyDialog();break;
            case "observe":PairDialog();break;
            case "trackPair":TrackPairDialog();break;
            case "find":FinderDialog();break;
            case "compute":ComputeDialog();break;
            case "plates":PlateBrowser();break;
            case "palette":PaletteDialog();break;
            case "frame":FrameDialog();break;
            case "add":AddDialog();break;
            case "assemble":Builder();break;
            case "rules":RuleDialog();break;
            case "compare":CompareDialog();break;
            case "dimension":DimensionDialog();break;
            case "precision":PrecisionDialog();break;
            case "timeline":TimelineDialog();break;
            case "units":UnitsDialog();break;
            case "help":Help();break;
            case "challenge":GoalDialog();break;
            case "trialPaths":TrialPaths();break;
            case "export":ExportDialog();break;
            case "busy":{
                var rr=R(CX-240,CY-72,480,144);Card(rr,15,true);
                Mid(_workLabel,rr,17,TextInk);break;
            }
            case "quit":{
                var (x,y,w)=Dialog("关闭 Aether",520,210);
                Txt("保存一份当前实验，之后可从收藏中继续演化。",x,y+87,15,Soft);
                Button(R(x,y+142,121,40),"quitNow","直接退出",()=>GetTree().Quit());
                Button(R(x+w-245,y+142,90,40),"cancelQuit","取消",Dismiss);
                Button(R(x+w-142,y+142,142,40),"thenQuit","保存并退出",()=>SaveAs(_sim.Title,()=>GetTree().Quit()),primary:true);
                break;
            }
            case "revision":RevisionDialog();break;
        }
    }
    private int _shelf;
    private static readonly string[][] Shelves=[
        ["blank","haven","impact","ellipse","binary","precession"],
        ["launch","eight","triangle","lagrange","slingshot","resonance"],
        ["random","belt","solar","chaos"]
    ];
    private void Library()
    {
        var (x,y,w)=Dialog("新建宇宙",970,688,"选择物理维度和起点。切换实验前会保留当前的未保存修改。");
        Button(R(x+w-285,y+24,102,38),"lib2","二维运动",()=>_libPlanar=true,_libPlanar,hint:"所有天体在同一个平面内运动");
        Button(R(x+w-173,y+24,102,38),"lib3","三维运动",()=>_libPlanar=false,!_libPlanar,hint:"允许天体有高度和垂直速度");
        Segments(R(x,y+103,498,45),"shelf",["入门推荐","轨道实验","更多星系"],_shelf,n=>_shelf=n);
        Button(R(x+516,y+106,207,39),"classicBook","十组经典实验",()=>OpenClass("ellipse",_libPlanar),true,"book");
        Button(R(x+w-160,y+106,160,39),"gallery","我的收藏",()=>Modal("open"),icon:"open");
        string[] list=Shelves[_shelf];
        var rw=(w-28)/3;
        for(int i=0;i<list.Length;i++){
            var (id,name,detail)=Presets.Library.First(e=>e.Id==list[i]);
            float a=x+i%3*(rw+14),t=y+170+i/3*201;
            var r=R(a,t,rw,187);bool hover=Hover(r);
            var col=id switch{"blank"=>Blue,"impact"=>Gold,"precession"=>Lilac,_=>Sky};
            Box(r,hover?Highlight:Sheet,16,hover?Alpha(col,.66f):Edge);
            var c=new Vector2(a+rw*.5f,t+48);
            if(id=="blank"){
                DrawCircle(c,25,Alpha(col,.09f),true,-1,true);
                DrawCircle(c,25,Alpha(col,.29f),false,1,true);
                Icon("plus",c,21,col);
            }else MiniOrbit(c,1.18f,id switch{"impact"=>2,"precession" or "chaos"=>3,"belt" or "random"=>4,"binary" or "eight"=>1,_=>0},col);
            if(id=="impact")Tag("新",a+14,t+22,Gold);
            Txt(name,a+18,t+100,17,hover?col:TextInk,rw-57,HorizontalAlignment.Left,_bold);
            Icon("right",new(a+rw-24,t+100),16,hover?col:Dim);
            TextBlock(detail,a+18,t+130,rw-36,13,Soft,19,3);
            Hit(r,"preset_"+id,()=>NewScene(id));
            if(Laboratory.Cards.Any(c0=>c0.Id==id))
                Button(R(a+rw-98,t+10,88,28),"about_"+id,"原理与操作",()=>OpenClass(id,_libPlanar),sz:12);
        }
        Stroke(x,y+581,x+w,y+581,Line);
        if(_shelf==2){
            Row(x,y+629,218,"随机种子",_seed.ToString(),"seed",()=>WholeNumber("生成种子",_seed,0,int.MaxValue,n=>_seed=n,"seed"));
            Row(x+270,y+629,260,"星尘环测试粒子",_particleCount.ToString(),"particles",()=>WholeNumber("星尘环测试粒子数",_particleCount,1,60000,n=>_particleCount=n,"particles"));
        }else{
            Icon("book",new(x+13,y+629),21,Sky);
            Txt("第一次使用可以跟着引导，亲手搭起一条圆轨道。",x+38,y+629,15,Soft,w-240);
        }
        Button(R(x+w-172,y+608,172,42),"libGuide","开始新手引导",()=>BeginLesson(Lesson.Orbit),true,"book");
    }
    private void NewScene(string id)
    {
        if(id=="impact"){BeginLesson(Lesson.Impact,_libPlanar);return;}
        void Go(){
            if(id is "cluster" or "belt"){
                Experiment? next=null;bool planar=_libPlanar;
                AsyncFile("正在生成天体和第一份快照…",()=>{
                    next=id=="cluster"?Presets.Cluster(_members,_seed,planar):Presets.Make(id,planar,_seed,_particleCount);
                },()=>Load(next!,false));
                return;
            }
            var s=Presets.Make(id,_libPlanar,_seed,_particleCount);
            Load(s,id=="blank");
            if(id=="blank")Notice("点击「添加天体」，或按 B 放置第一颗恒星。",5);
        }
        if(NeedsSave(replacing:true))AutoSaveThen(Go);else Go();
    }
    private Task? _fileWork;
    private string _workLabel="";
    private Action? _afterWork;
    private void AsyncFile(string label,Action fn,Action after)
    {
        if(_fileWork!=null)return;
        Modal("busy");_workLabel=label;_afterWork=after;
        _fileWork=Task.Run(fn);
    }
    private void FinishFile()
    {
        if(_fileWork==null||!_fileWork.IsCompleted)return;
        var t=_fileWork;_fileWork=null;_modal="";
        var action=_afterWork;_afterWork=null;
        var cancel=_intervalCancel;_intervalCancel=null;cancel?.Dispose();
        var study=_studyStop;_studyStop=null;study?.Dispose();
        var plate=_plateStop;_plateStop=null;plate?.Dispose();
        var solution=_solutionStop;_solutionStop=null;solution?.Dispose();
        try{t.GetAwaiter().GetResult();action?.Invoke();}
        catch(Exception ex)when(solution!=null){
            _modal="challenge";Notice(ex is OperationCanceledException?"已停止复算，原分支未改变。":ex.GetBaseException().Message,7);
        }
        catch(Exception ex)when(plate!=null){
            _modal="plates";Notice(ex is OperationCanceledException?"已停止演化，原实验保持不变。":ex.GetBaseException().Message,6);
        }
        catch(Exception ex)when(study!=null){
            _modal="compute";
            Notice(ex is OperationCanceledException?"已取消复算。原实验未改变。":ex.GetBaseException().Message,6);
        }
        catch(Exception ex)when(cancel!=null){
            _modal="export";
            _intervalMessage=ex is OperationCanceledException?"已取消。原实验保持不变。":ex.GetBaseException().Message;
        }
        catch(Exception ex){Notice("未能完成操作  ·  "+ex.GetBaseException().Message,7);Pause();}
        _dirty=true;
    }
    private void SaveDialog()=>EditText("保存到我的收藏",_sim.Title,s=>SaveAs(s), "每次都保留独立版本，保留回放位置、全部时间线、定律与视角。",70);
    private string SafeName(string title)
    {
        if(string.IsNullOrWhiteSpace(title))throw new ArgumentException("请填写工程名称。");
        var invalid=Path.GetInvalidFileNameChars();
        var result=new string(title.Trim().Take(60).Select(c=>invalid.Contains(c)?'_':c).ToArray()).TrimEnd('.');
        return result==""?"Aether":result;
    }
    private string[] Examples()
    {
        var bin=Path.GetDirectoryName(OS.GetExecutablePath())??"";
        var dir=OS.GetName()=="macOS"?Path.GetFullPath(Path.Combine(bin,"..","..","..","Examples")):Path.Combine(bin,"Examples");
        return Directory.Exists(dir)?Directory.GetFiles(dir,"*.aether"):[];
    }
    private void Reveal(string path)
    {
        if(_demo!="")return;
        if(OS.ShellOpen(path)!=Error.Ok)Notice(path,8);
    }
    private void SaveAs(string title,Action? after=null,bool auto=false)
    {
        var file=LocalVersion(Saves,(auto?"续存 · ":"")+title);
        _returnTo="";
        AsyncFile("正在保存并验证工程…",()=>ProjectFile.Save(file,_sim,title),()=>{
            _sim.Title=title;RememberSaved();_resume=_resume&&_creating==null;
            Dismiss();Notice("已保存到我的收藏    "+Path.GetFileName(file),4);after?.Invoke();
        });
    }
    private void AutoSaveThen(Action after)=>SaveAs(_sim.Title,after,true);
    private void ReadSaved(string path)
    {
        void Open(){
            Experiment? target=null;
            AsyncFile("正在读取并校验存档…",()=>target=ProjectFile.Read(path),()=>{
                Load(target!);Notice("已打开  "+_sim.Title+"   ·   空格继续");
            });
        }
        if(NeedsSave(replacing:true))AutoSaveThen(Open);else Open();
    }
    private void Pages(float x,float y,int now,int count,Action<int> change)
    {
        count=Math.Max(1,count);
        Symbol(R(x,y,33,34),"prev","left","上一页",()=>change(Math.Max(0,now-1)));
        Mid($"{now+1} / {count}",R(x+34,y,72,34),13,Soft,_mono);
        Symbol(R(x+108,y,33,34),"next","right","下一页",()=>change(Math.Min(count-1,now+1)));
    }
    private void UnitsDialog()
    {
        var (x,y,w)=Dialog("单位与参考系",670,611,"显示单位不改变内部位置或速度。计算始终使用 L、M、T。");
        Button(R(x,y+105,w/2-6,40),"natural","无量纲  ·  L  M  T",()=>Units.Real=false,!Units.Real);
        Button(R(x+w/2+6,y+105,w/2-6,40),"physical","千米  ·  千克  ·  天",()=>Units.Real=true,Units.Real);
        Row(x,y+185,w,"1 L  对应米数",Num(Units.Meters,12),"metres",()=>Numeric("每个 L 对应多少米",Units.Meters,q=>Units.Meters=q,1e-22,1e40));
        Row(x,y+221,w,"1 M  对应千克数",Num(Units.Kilograms,12),"kg",()=>Numeric("每个 M 对应多少千克",Units.Kilograms,q=>Units.Kilograms=q,1e-22,1e50));
        Row(x,y+257,w,"1 T  对应秒数",Num(Units.Seconds,12),"seconds",()=>Numeric("每个 T 对应多少秒",Units.Seconds,q=>Units.Seconds=q,1e-22,1e32));
        Row(x,y+294,w,"对应 G  ·  m³/(kg s²)",Num(W.Law.G*Math.Pow(Units.Meters,3)/Units.Kilograms/Units.Seconds/Units.Seconds,9),"");
        Stroke(x,y+322,x+w,y+322,Line);
        Txt("观察参考系",x,y+351,16,TextInk);
        Right("当前   ·   "+FrameLabel,x+w,y+351,13,Blue,256);
        for(int i=0;i<Frames.Length;i++){
            int n=i;
            Button(R(x+i%3*(w+8)/3,y+376+i/3*45,(w+8)/3-8,36),"frame"+i,Frames[i],()=>{
                var proposed=View.Copy();proposed.Frame=n;
                if(n==4){
                    if(_sim.Selected==null){Notice("请先选择要作为原点的天体。");return;}
                    if(!W.Tracks.Any(t=>t.BodyId==View.Selected)){Notice("暂无该天体的轨迹采样。请先在观测台跟踪它。");return;}
                    proposed.ReferenceId=View.Selected;
                }
                if(ReferenceFrame.Resolve(W,proposed).Kind!=n){
                    Notice(n==0?"尚无参与双向引力的天体。":n==3?"需要两颗位置不同且能确定共转方向的天体。":"请先添加相应天体。");return;
                }
                View.Frame=n;View.ReferenceId=proposed.ReferenceId;
                View.Center=View.PlaneCenter=default;View.Follow=-1;_wantZoom=0;
            },View.Frame==i);
        }
        TextBlock("主、次星按列表顺序。指定天体系使用选中天体。共转系以观测台的参照天体为原点，X 轴指向目标，按段初轨道法向确定其余轴。",x,y+489,w,13,Soft,21,2);
        Txt("速度箭头随参考系变化，金色加速度箭头表示惯性加速度。",x,y+563,12,Dim,w-128);
        Button(R(x+w-110,y+544,110,39),"finishUnits","完成",Dismiss,primary:true);
    }
    private V PlaneNormal()=>_plane switch{
        1=>V.J,2=>V.I,3=>_q.Basis.Untwist(_q.Back),4=>W.Orbit.Normal.Unit(V.K),_=>V.K
    };
    private void DimensionDialog()
    {
        var (x,y,w)=Dialog(W.Planar?"创建三维物理副本":"创建二维物理副本",640,470,"当前宇宙将保留在时间线中。副本从同一物理时刻开始，初始状态暂停。");
        bool collision=false;
        if(W.Planar){
            Section(x,y+132,"让天体离开原平面","cube",Blue);
            TextBlock("原有位置、速度与物理定律保持不变。创建后，打开天体编辑器，设置高度 z 或垂直速度 vz 即可产生空间轨道。",x,y+188,w,16,Soft,28);
        }else{
            string[] planes=["XY 平面","XZ 平面","YZ 平面","镜头平面","轨道平面"];
            for(int i=0;i<planes.Length;i++){
                int n=i;Button(R(x+(w+8)/5*i,y+104,(w+8)/5-8,39),"plane"+i,planes[i],()=>_plane=n,_plane==i);
            }
            var norm=PlaneNormal();
            var all=_sim.Worlds.SelectMany(z=>z.Bodies).ToArray();
            Row(x,y+179,w,"将丢弃的最大法向距离",Dist(all.Select(b=>Math.Abs(b.R.Dot(norm))).DefaultIfEmpty().Max()),"");
            Row(x,y+220,w,"将丢弃的最大法向速度",Vel(all.Select(b=>Math.Abs(b.U.Dot(norm))).DefaultIfEmpty().Max()),"");
            string conflict="";
            foreach(var world in _sim.Worlds){
                var sources=world.Bodies.Where(b=>b.Mode==Gravity.Mutual).ToArray();
                for(int i=0;i<sources.Length&&!collision;i++)for(int j=0;j<i;j++){
                    V gap=sources[i].R-sources[j].R;
                    if((gap-norm*gap.Dot(norm)).Length<=sources[i].Radius+sources[j].Radius){
                        collision=true;conflict=world.Name+" 组  ·  "+sources[i].Name+" 与 "+sources[j].Name+" 投影后重叠";break;
                    }
                }
            }
            Row(x,y+261,w,"投影检查",collision?conflict:"双向引力天体未重叠","",ink:collision?Rose:Blue,plain:true);
            TextBlock("所有组都投影到所选平面。垂直于它的位置、速度与外加速度分量将从副本中去除。二维继续使用相同的引力幂律。",x,y+309,w,14,Soft,23);
        }
        Button(R(x+w-272,y+400,112,40),"cancelPlane","取消",Dismiss);
        Button(R(x+w-148,y+400,148,40),"project","创建独立分支",()=>{
            _sim.ConvertDimension(!W.Planar,PlaneNormal());OnBranch();Notice(_sim.Message,5);
        },primary:true);
    }
    private void CompareDialog()
    {
        var (x,y,w)=Dialog("平行宇宙对照",734,Multi?696:586,"下方方案会创建对照分支并保留原时间线。各组从同一快照开始，共用模拟时钟和步长。");
        Txt("幂律指数  p",x,y+115,16,TextInk,136,HorizontalAlignment.Left,_bold);
        Txt("点各组数值单独编辑",x+121,y+115,13,Dim,170);
        Button(R(x+w-266,y+99,126,32),"usePower","填入当前 p",()=>Array.Fill(_powers,W.Law.P),sz:13);
        Button(R(x+w-130,y+99,130,32),"resetPowers","恢复预设",()=>_powers=[2,2.001,2.01,2.1],icon:"reset",sz:13);
        for(int i=0;i<4;i++){
            float left=x+i*(w+10)/4;
            int n=i;
            var r=R(left,y+141,(w+10)/4-10,71);
            Box(r,Hover(r)?Highlight:Sheet,11,Hover(r)?SelectedEdge:Edge);
            Mono("ABCD"[i].ToString(),left+15,y+162,16,Groups[i]);
            KeyLine(left+43,y+162,72,Groups[i],i);
            Mono("p = "+Num(_powers[i],8),left+15,y+192,15,TextInk,r.Size.X-20);
            Icon("edit",new(r.End.X-20,y+162),15,Groups[n]);
            Hit(r,"compareP"+n,()=>Numeric("组 "+"ABCD"[n]+"  ·  幂律指数 p",_powers[n],v=>_powers[n]=v,-100,100,
                "只更改这个对照组的引力指数。输入 2 使用平方反比。"),"设置 "+"ABCD"[n]+" 组指数");
        }
        Button(R(x,y+230,w,40),"fourDifferent","创建对照分支    ·    按以上指数分出四组",()=>CompareFrom(_powers,0),icon:"branch",primary:true);
        Button(R(x,y+283,w,37),"fourSame", "创建相同四组分支    ·    p = "+Num(W.Law.P),()=>CompareFrom(Enumerable.Repeat(W.Law.P,4).ToArray(),0));
        Stroke(x,y+344,x+w,y+344,Line);
        Txt("初态微扰",x,y+372,16,TextInk,101,HorizontalAlignment.Left,_bold);
        var subject=W.Bodies.Find(b=>b.Id==_perturbId);
        if(subject!=null)Button(R(x+100,y+354,246,36),"perturbBody","选择对象   ·   "+subject.Name+"   #"+subject.Id,
            ()=>PickFromList("选择微扰对象",id=>_perturbId=id),icon:"target",sz:13);
        else Txt("请先添加两颗天体",x+100,y+372,13,Dim,239);
        Right("A   0      B   δ      C   2δ      D   3δ",x+w,y+372,13,Blue,213);
        bool velocity=_perturbAxis>=PerturbAxis.Vx;
        string unit=velocity?Units.Speed:Units.Distance;
        double factor=velocity?Units.SpeedFactor:Units.DistanceFactor;
        var axes=Enum.GetValues<PerturbAxis>().Where(z=>!W.Planar||z is not (PerturbAxis.Z or PerturbAxis.Vz)).ToArray();
        for(int j=0;j<axes.Length;j++){
            var axis=axes[j];
            float cell=(w+8)/axes.Length;
            string title=(axis>=PerturbAxis.Vx?"速度 ":"位置 ")+Axes[(int)axis%3];
            Button(R(x+cell*j,y+398,cell-8,35),"perturb"+axis,title,()=>_perturbAxis=axis,axis==_perturbAxis,sz:13);
        }
        Row(x,y+464,w,"微扰量 δ   ·   支持正负方向",Num(_perturb*factor,10)+" "+unit,"delta",()=>
            Numeric("微扰量  δ  ·  "+unit,_perturb*factor,v=>{
                if(v==0||v/factor==0)throw new ArgumentException("请输入非零微扰量，或使用上方的相同四组。");
                _perturb=v/factor;
            },-1e20,1e20));
        Button(R(x,y+501,w,40),"fourDelta","创建微扰分支    ·    保持四组定律相同",()=>{
            if(W.Bodies.Count<2){Notice("微扰需要至少两颗天体。");return;}
            CompareFrom(Enumerable.Repeat(W.Law.P,4).ToArray(),_perturb);
        },true,"compare");
        if(Multi){
            Stroke(x,y+564,x+w,y+564,Line);
            Txt("当前主宇宙  "+W.Name,x,y+591,14,Soft);
            Button(R(x,y+617,w/2-6,38),"alone","创建分支，仅保留当前组",()=>{_sim.Isolate();OnBranch();});
            Button(R(x+w/2+6,y+617,w/2-6,38),"exclude","从新分支中移除当前组",()=>{_sim.Exclude(_sim.Active);OnBranch();});
        }
    }
    private void CompareFrom(double[] p,double delta)
    {
        _sim.Compare(p,delta,_perturbAxis,_perturbId);OnBranch();View.ShowTracks=true;
        Notice(delta==0?"四组已就绪。空格同步运行。点击编号切换主宇宙。":
            "微扰对照已就绪。空格同步运行，在「实验分析」查看位置差和速度差。",5);
    }
}
