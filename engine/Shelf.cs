using Godot;
using Aether.Physics;

namespace Aether;
public partial class Main
{
    private sealed record Listing(string Path,string Label,DateTime Saved,string Size,ProjectCard? Card,bool Example,bool Auto)
    {
        public string Kind=>Card?.Category switch{
            "challenge"=>Card.Solved?"达标方案":"轨道挑战","art"=>"轨道艺术","lesson"=>"教学实验","experiment"=>"模拟实验",_=>"工程文件"};
        public string Icon=>Card?.Category switch{"challenge"=>"target","art"=>"star","lesson"=>"book",_=>"galaxy"};
    }
    private const int ShelfRows=6;
    private readonly Dictionary<string,Listing> _shelfItems=new(StringComparer.Ordinal);
    private readonly HashSet<string> _stars=new(StringComparer.Ordinal);
    private string StarFile=>Path.Combine(_root,"shelf-stars.txt");
    private string _shelfQuery="";
    private int _shelfGroup;
    private static string StarKey(Listing item)=>(item.Example?"E/":"U/")+Path.GetFileName(item.Path);
    private bool Starred(Listing item)=>_stars.Contains(StarKey(item));
    private void OpenShelf()
    {
        _stars.Clear();_shelfItems.Clear();
        if(File.Exists(StarFile))foreach(string key in File.ReadLines(StarFile))_stars.Add(key);
        void Index(string file,bool example){
            try{
                var meta=new FileInfo(file);
                if(!meta.Exists)return;
                var title=Path.GetFileNameWithoutExtension(file);bool auto=!example&&title.StartsWith("续存 · ",StringComparison.Ordinal);
                var card=ProjectFile.Peek(file);
                var label=string.IsNullOrWhiteSpace(card?.Title)?title:card.Title;
                var size=meta.Length<1048576?Math.Max(1,Math.Ceiling(meta.Length/1024d))+" KiB":(meta.Length/1048576.0).ToString("0.0")+" MiB";
                _shelfItems[file]=new(file,label,meta.LastWriteTime,size,card,example,auto);
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException){/* a file may have moved while enumerating */}
        }
        foreach(var file in Directory.EnumerateFiles(Saves,"*.aether"))Index(file,false);
        foreach(var file in Examples())Index(file,true);
        _shelfQuery="";FilterShelf(0);
    }
    private void FilterShelf(int group,bool reset=true)
    {
        _shelfGroup=group;
        bool Include(Listing item)=>group switch{
            1=>Starred(item),2=>!item.Auto&&!item.Example&&item.Card?.Category is not ("art" or "challenge"),
            3=>item.Card?.Category=="art",4=>item.Card?.Category=="challenge",5=>item.Example,6=>item.Auto,_=>true};
        _fileList=_shelfItems.Values.Where(item=>Include(item)&&(_shelfQuery==""||
            (item.Label+" "+item.Kind+" "+Path.GetFileName(item.Path)).Contains(_shelfQuery,StringComparison.OrdinalIgnoreCase)))
            .OrderBy(item=>item.Example).ThenByDescending(item=>item.Saved).ThenBy(item=>item.Path,StringComparer.Ordinal)
            .Select(item=>item.Path).ToArray();
        _filePage=reset?0:Math.Min(_filePage,Math.Max(0,_fileList.Length-1)/ShelfRows);
    }
    private void Star(Listing item)
    {
        string key=StarKey(item);
        if(!_stars.Remove(key))_stars.Add(key);
        string temp=StarFile+".tmp";
        File.WriteAllLines(temp,_stars.Order(StringComparer.Ordinal));File.Move(temp,StarFile,true);
        FilterShelf(_shelfGroup,false);
    }
    private string LocalVersion(string dir,string title)
    {
        string stem=Path.Combine(dir,SafeName(title)+"  "+Stamp);
        string path=stem+".aether";
        for(int n=2;File.Exists(path);n++)path=stem+"-"+n+".aether";
        return path;
    }
    private void Duplicate(Listing item)
    {
        EditText("复制为独立版本",item.Label[..Math.Min(54,item.Label.Length)]+" · 副本",s=>{
            string dest=LocalVersion(Saves,s);_returnTo="";
            AsyncFile("正在校验并创建新版本…",()=>{
                var project=ProjectFile.Read(item.Path);project.Title=s;ProjectFile.Save(dest,project);
            },()=>{
                _modal="open";OpenShelf();Notice("新版本已存入收藏，原文件与当前实验都未改动。",4);
            });
        },"保留全部时间线、定律、视角与挑战进度。新版本可以独立编辑，原文件不会被覆盖。",70);
    }
    private void ExportProject(bool question)
    {
        string prior=_modal;
        var source=_sim;
        string name=question?"题目 · "+source.Challenge!.Name:source.Title;
        string file=LocalVersion(Exports,name);
        AsyncFile(question?"正在生成不含答案的题目…":"正在写入并校验可移植工程…",()=>{
            ProjectFile.Save(file,question?source.Question():source);
        },()=>{
            _modal=prior;_lastShared=file;
            Notice(question?"空白题目已写入导出目录，只保留起点和规则。":"完整工程已写入导出目录，包含全部分支。",5);
        });
    }
    private string _lastShared="";
    private void Gallery()
    {
        var (x,y,w)=Dialog("收藏馆",1016,710,"点一行打开。点右侧的复制按钮为它另建版本。转交作品只需复制一个 .aether 文件，关闭此窗口后可拖入文件打开。");
        Segments(R(x,y+97,665,43),"shelfTab",["全部","星标","我的实验","轨道艺术","挑战","示例","续存"],_shelfGroup,n=>FilterShelf(n));
        var search=R(x+684,y+98,w-684,41);
        Box(search,Surface,10,Edge);
        Icon("search",search.Position+new Vector2(21,20),16,Soft);
        Txt(_shelfQuery==""?"搜索标题与文件名":_shelfQuery,search.Position.X+42,y+118,14,_shelfQuery==""?Dim:TextInk,search.Size.X-86);
        Hit(search,"shelfSearch",()=>EditText("搜索收藏",_shelfQuery,v=>{_shelfQuery=v;FilterShelf(_shelfGroup);},"按标题、类别或文件名匹配。清空后可查看当前分类的全部记录。",70));
        if(_shelfQuery!="")Symbol(R(x+w-37,y+102,33,33),"clearShelf","close","清除搜索",()=>{_shelfQuery="";FilterShelf(_shelfGroup);});
        if(_fileList.Length==0){
            Mid("这个分类里还没有匹配的作品",R(x,y+223,w,86),20,TextInk);
            Mid("按 Ctrl S 保存，或打开作品集和入门挑战开始实验。",R(x,y+291,w,56),14,Dim);
            Button(R(x+w/2-173,y+361,164,41),"emptyArt","轨道作品集",OpenPlates,true,"star");
            Button(R(x+w/2+9,y+361,164,41),"emptyGoal","入门挑战",()=>Modal("challenge"),icon:"target");
        }
        for(int i=0;i<ShelfRows;i++){
            int idx=_filePage*ShelfRows+i;if(idx>=_fileList.Length)break;
            var file=_fileList[idx];var item=_shelfItems[file];
            var r=R(x,y+158+i*66,w,59);var card=item.Card;
            var accent=item.Example?Sky:item.Auto?Dim:card?.Category=="challenge"?Gold:card?.Category=="art"?Lilac:Blue;
            float b=r.GetCenter().Y;
            Box(r,Hover(r)?Highlight:Surface,10,Edge);
            Icon(item.Icon,new(x+27,b),21,accent);
            Txt(item.Label,x+52,b-10,15,TextInk,367,HorizontalAlignment.Left,_bold);
            string category=(item.Example?"示例   ·   ":item.Auto?"续存   ·   ":"")+item.Kind;
            if(card?.Step!=null)category+=$"   ·   回看 {card.Step} / {card.EndStep} 步";
            Txt(category,x+52,b+12,13,card?.Step!=null?Gold:accent,352);
            Txt(card==null?"打开时校验版本":$"{(card.Planar?"二维":"三维")}   ·   {card.Bodies:N0} 颗   ·   {card.Timelines} 条时间线",x+418,b-10,13,Soft,222);
            Txt(card==null?"":"t = "+Num(card.Time,7)+" T",x+418,b+12,13,Dim,205,HorizontalAlignment.Left,_mono);
            Right(item.Saved.ToString("yyyy-MM-dd  HH:mm:ss"),x+w-143,b-10,13,Soft,192,_mono);
            Right(item.Size,x+w-143,b+12,13,Dim,144,_mono);
            Hit(r,"save"+idx,()=>ReadSaved(file),Path.GetFileName(file));
            Symbol(R(x+w-126,b-18,36,36),"starFile"+idx,"star",Starred(item)?"取消星标":"加入星标",()=>Star(item),Starred(item));
            Button(R(x+w-79,b-17,65,34),"copyFile"+idx,"复制",()=>Duplicate(item),sz:13,hint:"复制为独立版本");
        }
        int pages=Math.Max(1,(_fileList.Length+ShelfRows-1)/ShelfRows);
        Symbol(R(x,y+563,34,35),"prevFiles","left","上一页",()=>_filePage=Math.Max(0,_filePage-1));
        Mid($"{_filePage+1} / {pages}",R(x+37,y+563,78,35),14,Soft,_mono);
        Symbol(R(x+118,y+563,34,35),"nextFiles","right","下一页",()=>_filePage=Math.Min(pages-1,_filePage+1));
        Txt("共 "+_fileList.Length+" 个版本",x+177,y+581,13,Dim,w-556);
        Button(R(x+w-296,y+561,138,38),"saveDir","存档目录",()=>Reveal(Saves),icon:"open");
        Button(R(x+w-145,y+561,145,38),"exportDir","导出目录",()=>Reveal(Exports),icon:"download");
        Stroke(x,y+616,x+w,y+616,Line);
        Txt("当前实验   ·   "+_sim.Title,x,y+641,15,TextInk,w-380,HorizontalAlignment.Left,_bold);
        Txt("导出包含全部历史与解法，仅保存到本机。若只分享题目，请到 F4 导出空白题目。",x,y+668,13,Dim,w-379);
        Button(R(x+w-360,y+632,143,44),"saveNew","另存版本",SaveDialog,icon:"save");
        Button(R(x+w-203,y+632,203,44),"exportProject","导出当前工程",()=>ExportProject(false),icon:"download",primary:true);
    }
}
