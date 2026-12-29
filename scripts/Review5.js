"use strict";
// Standalone document. No request is made for files, fonts, telemetry or libraries.
const D=JSON.parse(document.getElementById("evidence").textContent);
const $=id=>document.getElementById(id), all=(q,root=document)=>Array.from(root.querySelectorAll(q));
const txt=(id,t)=>$(id).textContent=t, html=(id,t)=>$(id).innerHTML=t;
const int=x=>Number(x).toLocaleString("zh-CN",{maximumFractionDigits:0});
const dec=(x,n=3)=>Number(x).toFixed(n), pct=(x,n=3)=>dec(100*x,n)+"%";
const tiny=x=>x===0?"0":Math.abs(x)>=.001&&Math.abs(x)<1e4?dec(x,5):x.toExponential(3);
const count=(i,n)=>String(i+1).padStart(2,"0")+" / "+String(n).padStart(2,"0");
const clamp=(n,a,b)=>Math.min(Math.max(n,a),b);
const stamp=s=>Math.floor(s/60)+":"+String(Math.floor(s%60)).padStart(2,"0");
const by=(rows,k)=>rows.map(r=>r[k]);
const esc=t=>String(t).replaceAll("&","&amp;").replaceAll("<","&lt;").replaceAll(">","&gt;").replaceAll('"',"&quot;");
const el=(name,props)=>Object.assign(document.createElement(name),props);
const teal="#80e0d4", peach="#f3bb88", dim="#9aaec3", muted="#22354a";
function group(id,items,selected,action){
 const box=$(id);box.replaceChildren();
 for(const [key,caption] of items){
  const b=el("button",{textContent:caption});
  b.dataset.key=key;b.setAttribute("aria-pressed",String(key===selected));
  b.onclick=()=>{pressed(id,key);action(key)};box.append(b);
 }
}
function pressed(id,val){
 for(const b of $(id).children)b.setAttribute("aria-pressed",String(b.dataset.key===String(val)));
}
function stats(id,rows){
 html(id,rows.map(([label,value,unit="",hint=""])=>'<div class="stat"><label>'+esc(label)+'</label><span class="value">'+
 esc(value)+(unit?'<span class="unit">'+esc(unit)+'</span>':"")+'</span><small>'+esc(hint)+'</small></div>').join(""));
}
// Keep short row identifiers visible when a comparison is wider than the screen.
const tableQueue=new Set();
// An exposed suffix such as "16" from a clipped "0.16" can be misread as a value.
function markTableEdges(box,wide,pin){
 const grid=box.querySelector("table");
 if(!grid?.rows.length||!box.clientWidth)return;
 const bounds=box.getBoundingClientRect(),headers=Array.from(grid.rows[0].cells);
 const start=pin?headers[0].getBoundingClientRect().right:bounds.left;
 const cuts=headers.map((column,i)=>{
  if(!wide||(pin&&i===0))return null;
  const {left,right,width}=column.getBoundingClientRect();
  const x=Math.max(start,left),visible=Math.min(bounds.right,right)-x;
  if(visible<=0||visible>=width-1||width>bounds.right-start+1)return null;
  return {mid:x-left+visible/2,mark:visible>=13?"…":""};
 });
 for(const [i,cut] of cuts.entries()){
  if(!cut&&!headers[i].hasAttribute("data-edge"))continue;
  for(const row of grid.rows){
   const cell=row.cells[i];
   if(!cell||cell.querySelector("button,a,input"))continue;
   if(cut){cell.dataset.edge=cut.mark;cell.style.setProperty("--edge",cut.mid+"px")}
   else{delete cell.dataset.edge;cell.style.removeProperty("--edge")}
  }
 }
}
function measureTable(box){
 if(!box.classList.contains("tablebox")||tableQueue.has(box))return;
 tableQueue.add(box);
 requestAnimationFrame(()=>{
  tableQueue.delete(box);
  const head=box.querySelector("th"),width=box.clientWidth;
  const wide=width>0&&box.scrollWidth>width+1;
  box.classList.toggle("wide",wide);
  const pin=wide&&head?.offsetWidth<width*.46;
  box.classList.toggle("pin",pin);
  markTableEdges(box,wide,pin);
  if(wide&&!box.hasAttribute("tabindex")){box.tabIndex=0;box.dataset.autoTab="1"}
  if(!wide&&box.dataset.autoTab){box.removeAttribute("tabindex");delete box.dataset.autoTab}
 });
}
const tableSizes=new ResizeObserver(entries=>entries.forEach(item=>measureTable(item.target)));
for(const box of all(".tablebox")){
 tableSizes.observe(box);
 box.addEventListener("scroll",()=>measureTable(box),{passive:true});
}
function table(id,cols,rows,active=[],label=""){
 html(id,"<table"+(label?' aria-label="'+esc(label)+'"':"")+"><thead><tr>"+cols.map(v=>"<th>"+esc(v)+"</th>").join("")+
 "</tr></thead><tbody>"+rows.map((row,i)=>'<tr data-active="'+active.includes(i)+'">'+row.map(cell=>"<td>"+cell+"</td>").join("")+"</tr>").join("")+"</tbody></table>");
 measureTable($(id));
}
let page="", art=3, format="large", shot=0;
const palettes=["#f2bc8f","#90e1d6","#f1b7e8","#a2dafa","#f7bd81","#e9c6ad"];
const works=D.art, names=Object.fromEntries(works.map(w=>[w.meta.Id,w.meta.Title]));
group("artFormats",[["large","桌面"],["portrait","手机"],["panorama","超宽"]],format,key=>{format=key;work(art)});
for(const [i,w] of works.entries()){
 const b=el("button",{onclick:()=>work(i)});
 b.dataset.key=i;
 b.append(el("img",{alt:"",src:w.files.large.data}),el("span",{textContent:w.meta.Title}));
 $("artRail").append(b);
}
function work(n){
 art=(n+works.length)%works.length;
 const current=works[art], m=current.meta, file=current.files[format], v=m.view, style=v.Art;
 $("album").style.setProperty("--sky",palettes[art]);
 $("plate").src=file.data;$("plate").alt=m.Title+" · "+file.title;
 $("plateOpen").className=format==="portrait"?"tall":format==="panorama"?"wide":"";
 txt("artTitle",m.Title);txt("artNote",current.text);txt("artHint",current.hint);
 txt("artNum","作品　"+count(art,works.length));txt("artSub",m.Physics);
 html("artMeta","<span>"+dec(m.Time,4)+" T</span><span>"+int(m.Steps)+" 步</span><span>"+file.width+" × "+file.height+"</span>");
 pressed("artRail",art);
 const map=["天体原色","时间","速率","加速度","相对比能","距首星距离","循环色"][v.ColorBy];
 html("artSpecs",'<div class="stats" id="specStats"></div><p id="specText" class="note"></p><code class="tiny" id="plateHash"></code>');
 stats("specStats",[["引力源",int(m.sources),"颗"],["测试粒子",int(m.count-m.sources),"颗"],["固定步长","1/"+Math.round(1/m.Dt),"T"],["留存采样",int(m.points),"点"]]);
 txt("specText",map+"着色　·　线宽 "+dec(v.TrackWidth,2)+"　·　轨迹不透明度 "+pct(v.TrackAlpha,0)+"　·　光晕 "+dec(v.Glow,2)+"　·　增益 "+dec(style.Gain,2)+"　·　天体亮度 "+dec(style.Light,2)+"　·　原图 "+dec(file.size/1048576,1)+" MiB");
 txt("plateHash","PNG SHA-256　"+file.sha256);
}
$("prevWork").onclick=()=>work(art-1);$("nextWork").onclick=()=>work(art+1);
work(art);
const loop=D.clips.orbitloop.encoded;
stats("videoStats",[["完整环绕",loop.frames,"帧"],["时长",loop.frames/loop.fps,"秒"],["转码后不同画面",loop.unique,"帧"],["首尾差 / 相邻差中位数",dec(loop.seamRatio,3),"倍"]]);
html("filmIndex",D.chapters.map(c=>'<div><span class="mono cyan">'+stamp(c.seconds)+'</span><span>'+esc(c.title)+'<small>'+esc(c.info)+'</small></span></div>').join(""));

function context(id,desired=0){
 const a=$(id), w=Math.floor(a.clientWidth), h=desired||Math.round(w/1.52);
 if(!w)return null;
 const d=Math.min(3,window.devicePixelRatio||1);
 a.width=Math.round(w*d);a.height=Math.round(h*d);a.style.height=h+"px";
 const c=a.getContext("2d");c.scale(d,d);
 c.font="12px Consolas,monospace";c.textBaseline="middle";c.lineJoin="round";c.lineCap="round";
 return {c,w,h};
}
function line(c,coords,color,width=1){
 c.strokeStyle=color;c.lineWidth=width;c.beginPath();
 for(const [i,[x,y]] of coords.entries())i?c.lineTo(x,y):c.moveTo(x,y);
 c.stroke();
}
function circle(c,x,y,r,color,solid=true,width=1.5){
 c.beginPath();c.arc(x,y,r,0,Math.PI*2);
 if(solid){c.fillStyle=color;c.fill()}else{c.strokeStyle=color;c.lineWidth=width;c.stroke()}
}
function label(c,t,x,y,align="center",color=dim){
 c.textAlign=align;c.fillStyle=color;c.fillText(t,x,y);
}
function grid(c,left,top,right,bottom,max,format,steps=4){
 for(let i=0;i<=steps;i++){
  const y=bottom-(bottom-top)*i/steps;
  line(c,[[left,y],[right,y]],muted);
  label(c,format(i*max/steps),left-7,y,"right");
 }
}

// Long-horizon study. The same reference arrays are used for every opening.
const clusters=D.angles.groups;
let current=clusters.findIndex(g=>g.n===6000&&g.dim===3),choice=3,field="Position",dimension=3;
const normKey=()=>field+"Relative";
const unitsFor=()=>field==="Position"?"L":"L/T";
const fieldLabel=()=>field==="Position"?"位置":"速度";
const source=()=>$("accuracyRef").value, selectedEpoch=()=>Number($("epoch").value);
const reference=()=>D.horizon.rows.find(g=>g.dim===clusters[current].dim&&g.n===clusters[current].n);
group("clusterSelect",clusters.map((g,i)=>[i,g.dim+"D · "+int(g.n)]),current,i=>{current=i;accuracy()});
group("quantity",[["Position","位置"],["Speed","速度"]],field,k=>{field=k;accuracy()});
$("epoch").oninput=$("accuracyRef").onchange=()=>accuracy();
function drawGrowth(){
 const ctx=context("growth",288);if(!ctx)return;
 const {c,w,h}=ctx, g=clusters[current], rows=g.angles[choice].points, ref=reference().times, k=normKey();
 const a=rows.map(p=>p[source()][k]),b=ref.map(p=>p.resolution[k]);
 const mx=Math.max(...a,...b)*1.13, l=64,r=w-21,t=29,base=h-36,x=s=>l+(r-l)*s/2,y=v=>base-(base-t)*v/mx;
 const digits=clamp(Math.ceil(-Math.log10(mx*100))+1,1,5);
 grid(c,l,t,r,base,mx,v=>v===0?"0":pct(v,digits));
 for(let i=0;i<=4;i++){
  const X=x(i/2);
  line(c,[[X,t],[X,base]],muted);label(c,i===4?"2 T":String(i/2),X,base+19);
 }
 const marker=x(rows[selectedEpoch()].time);
 line(c,[[marker,t-6],[marker,base]],"#8ca5bc");
 for(const [s,color] of [[b,peach],[a,teal]]){
  const pts=s.map((v,i)=>[x(rows[i].time),y(v)]);
  line(c,[[l,base],...pts],color,2);
  pts.forEach(([X,Y],i)=>circle(c,X,Y,i===selectedEpoch()?4.5:2.5,color));
 }
}
$("growth").onclick=e=>{
 const w=$("growth").clientWidth, value=clamp(2*(e.offsetX-64)/(w-85),0,2);
 const times=reference().times;
 $("epoch").value=times.reduce((best,x,i)=>Math.abs(x.time-value)<Math.abs(times[best].time-value)?i:best,0);
 accuracy();
};
function meter(v,limit,col){return '<span class="meter"><i style="--v:'+pct(v/limit)+';--c:'+col+'"></i></span>'}
function accuracy(){
 const row=clusters[current], index=selectedEpoch(), k=normKey(), ref=reference(), selected=row.angles[choice];
 const p=selected.points[index], u=p[source()], units=unitsFor(), what=fieldLabel();
 const pairError=source()==="combined"?ref.times[index].resolution[k]:0;
 const info=row.angles.map(x=>x.points[index][source()][k]), maxError=Math.max(Number.MIN_VALUE,pairError,...info);
 const cost=Math.max(row.direct.costMs,...by(row.angles,"costMs"));
 txt("thetaKey","树近似 θ = "+dec(selected.theta,2));txt("epochLabel",p.time+" T");
 txt("firstTime",row.angles[0].points[0].time+" T");$("epoch").setAttribute("aria-valuetext",p.time+" T");
 const costs=row.angles.map((a,i)=>[
  '<button type="button" data-angle="'+i+'" aria-pressed="'+(i===choice)+'">'+dec(a.theta,2)+'</button>',
  pct(info[i],info[i]<1e-5?6:4)+meter(info[i],maxError,teal),dec(a.costMs,3)+meter(a.costMs,cost,peach)
 ]);
 costs.push(["逐对",pct(pairError,6)+meter(pairError,maxError,teal),dec(row.direct.costMs,3)+meter(row.direct.costMs,cost,peach)]);
 table("angleCost",["算法 / θ",what+"相对 RMS","毫秒 / 步"],costs,[choice],"选择开角");
 const tree=selected.seconds,pair=row.direct.seconds;
 const overlap=Math.max(Math.min(...tree),Math.min(...pair))<=Math.min(Math.max(...tree),Math.max(...pair));
 const note=overlap?"两组耗时范围有重叠。建议在本机复测，能跟上目标时可优先逐对。":
  selected.costMs>=row.direct.costMs?"本次逐对计算更快，也省去开角近似。":"本次树近似更快。请结合当前时刻的偏差判断能否接受。";
 txt("costAdvice","本机三轮每步耗时范围　树近似 "+dec(Math.min(...tree)*1000/1024)+" – "+dec(Math.max(...tree)*1000/1024)+
  " ms，逐对 "+dec(Math.min(...pair)*1000/1024)+" – "+dec(Math.max(...pair)*1000/1024)+" ms。"+note);
 for(const b of all("[data-angle]"))b.onclick=()=>{choice=Number(b.dataset.angle);accuracy();all("[data-angle]")[choice].focus({preventScroll:true})};
 stats("errorStats",[
  [what+"相对均方根差",pct(u[k],u[k]<1e-5?6:4),"","除以当前参考解的均方根"],
  [what+"单体 P95",tiny(u[field+"P95"]),units,"按天体逐个排序"],
  [what+"最大差",tiny(u[field+"Max"]),units,"最偏离的一颗"],
  ["两种逐对解的差",pct(ref.times[index].resolution[k],6),"","相对半步长解"]]);
 const base=row.angles[3], ratio=base.points[index][source()][k]/u[k];
 const caption=choice===3?"这是新建星团的默认开角。试试 0.30，与 0.55 比较轨道偏差和每步耗时。":
  "相对开角 0.55，这个时刻的"+what+"相对均方根差为原来的 "+dec(1/ratio,3)+" 倍，平均每步耗时为原来的 "+dec(selected.costMs/base.costMs,2)+" 倍。";
 txt("physicsAdvice",caption+" 如果关心个别天体的近遇，还要看最大差，必要时改用逐对计算并减半步长复查。");
 table("measureTable",["时刻 T","树与逐对 "+units,"步长差 "+units,"树与半步长 "+units,"单体中位差 "+units],selected.points.map((t,i)=>[
  t.time,tiny(t.opening[field+"Rms"]),tiny(ref.times[i].resolution[field+"Rms"]),tiny(t.combined[field+"Rms"]),tiny(t[source()][field+"Median"])
 ]),[index]);
 table("invariants",["求解器","归一化能量差","动量 ML/T","角动量 ML²/T","质心 L"],ref.times[index].checks.map((t,i)=>[
  ["树近似 0.55","逐对","半步长逐对"][i],...["energy","momentum","angular","center"].map(k=>tiny(t[k]))
 ]));
 drawGrowth();inspectSystem();
}
// The end-state map uses the original 64-bit states. It always shows the
// 2 T endpoint so a user can examine a single body for all six openings.
let memberModel=-1, states=[], ranks=[], member=-1, plane="xy", mode="max", starView=null;
function decodeState(raw,n){
 const bytes=Uint8Array.from(atob(raw),s=>s.charCodeAt(0));
 if(bytes.byteLength!==48*n)throw Error("终点数据长度不符");
 const view=new DataView(bytes.buffer);
 return Float64Array.from({length:6*n},(_,i)=>view.getFloat64(i*8,true));
}
function loss(which,i,v=field){
 const k=6*i+(v==="Position"?0:3), a=states[which+2], b=states[source()==="opening"?0:1];
 return Math.hypot(a[k]-b[k],a[k+1]-b[k+1],a[k+2]-b[k+2]);
}
function inspectSystem(){
 if(!$("memberPanel").open||page!=="physics")return;
 const g=clusters[current];
 if(memberModel!==current){
  states=D.endpoints[current].map(b=>decodeState(b,g.n));memberModel=current;
  mode="max";plane="xy";
  const options=[["xy","XY"],["xz","XZ"],["yz","YZ"]];
  group("projection",g.dim===2?options.slice(0,1):options,plane,p=>{plane=p;drawField()});
 }
 ranks=Array.from({length:g.n},(_,i)=>({i,err:loss(choice,i)})).sort((a,b)=>a.err-b.err);
 const report=g.angles[choice].points.at(-1)[source()];
 if(Math.abs(ranks.at(-1).err-report[field+"Max"])>1e-12||
    Math.abs(ranks[Math.ceil(.95*g.n)-1].err-report[field+"P95"])>1e-12)throw Error("终点统计与原始轨道不符");
 txt("memberSetup",int(g.n)+" 体 "+g.dim+"D　·　2 T　·　θ = "+dec(g.angles[choice].theta,2)+"　·　"+fieldLabel()+"差　·　对照"+$("accuracyRef").selectedOptions[0].textContent);
 $("memberIndex").max=g.n;
 focusMember(mode==="max"?ranks.at(-1).i:mode==="mid"?ranks[Math.floor(ranks.length/2)].i:member,mode);
}
function focusMember(i,kind="manual"){
 mode=kind;member=i;
 $("memberIndex").value=i+1;
 $("memberIndex").setAttribute("aria-valuetext","第 "+(i+1)+" 颗");
 $("worstBody").setAttribute("aria-pressed",String(mode==="max"));
 $("medianBody").setAttribute("aria-pressed",String(mode==="mid"));
 const g=clusters[current], pos=ranks.findIndex(p=>p.i===member);
 txt("memberTitle","天体 #"+(i+1));
 stats("memberStats",[
  ["位置差",tiny(loss(choice,i,"Position")),"L"],["速度差",tiny(loss(choice,i,"Speed")),"L/T"],
  [fieldLabel()+"差从大到小",int(g.n-pos),"名"],["全体中位差",tiny((ranks[g.n/2].err+ranks[g.n/2-1].err)/2),unitsFor()]]);
 const values=g.angles.map((_,j)=>loss(j,i));
 table("starAngles",["同一颗星",fieldLabel()+"差 "+unitsFor(),"相对 0.55"],g.angles.map((a,j)=>[
  "θ = "+dec(a.theta,2),tiny(values[j]),values[3]>0?dec(values[j]/values[3],3)+" ×":"—"
 ]),[choice]);
 txt("memberNote","表中固定天体编号和终点时刻。上方曲线的时间滑杆只控制各时刻的统计。星图使用二维投影，差值使用全部三个坐标分量。");
 drawField();
}
function drawField(){
 if(!$("memberPanel").open||page!=="physics"||memberModel!==current)return;
 const ctx=context("starfield",clamp(Math.floor($("starfield").clientWidth*.72),274,560));
 if(!ctx)return;
 const {c,w,h}=ctx,base=states[source()==="opening"?0:1],sim=states[choice+2];
 const [p,q]=plane==="xy"?[0,1]:plane==="xz"?[0,2]:[1,2];
 let left=0,right=0,top=0,bottom=0;
 for(const state of [base,sim])for(let k=0;k<state.length;k+=6){
  left=Math.min(left,state[k+p]);right=Math.max(right,state[k+p]);
  bottom=Math.min(bottom,state[k+q]);top=Math.max(top,state[k+q]);
 }
 const unit=Math.min((w-38)/Math.max(.001,right-left),(h-38)/Math.max(.001,top-bottom));
 const x=v=>w/2+(v-(left+right)*.5)*unit,y=v=>h/2-(v-(top+bottom)*.5)*unit;
 starView={base,x,y,p,q};
 const interval=unit>85?.5:1;
 for(let k=Math.floor(left/interval);k<=Math.ceil(right/interval);k++)
  line(c,[[x(k*interval),0],[x(k*interval),h]],k?"#142033":"#23344a");
 for(let k=Math.floor(bottom/interval);k<=Math.ceil(top/interval);k++)
  line(c,[[0,y(k*interval)],[w,y(k*interval)]],k?"#142033":"#23344a");
 const r=Math.max(.75,Math.min(1.3,w/500));
 for(let j=0;j<ranks.length;j++){
  const k=ranks[j].i*6, rank=(j+1)/ranks.length;
  const color=rank>.95?"#ffc58c":rank>.5?"#74ded690":"#7ca8d05f";
  const radius=rank>.95?r*1.8:r;
  circle(c,x(base[k+p]),y(base[k+q]),radius,color);
 }
 const offset=member*6,bx=x(base[offset+p]),by=y(base[offset+q]),sx=x(sim[offset+p]),sy=y(sim[offset+q]);
 line(c,[[bx,by],[sx,sy]],"#fff",1.4);circle(c,bx,by,8,"#ffffff",false,1.5);
 circle(c,sx,sy,4,"#fead76");circle(c,sx,sy,2,"#ffffff");
 label(c,plane.toUpperCase()+" / t = 2 T",12,14,"left");
 const name="#"+(member+1);
 c.fillStyle="#07121fe8";
 const xx=clamp(bx+12,5,w-60),yy=clamp(by<40?by+21:by-19,14,h-12);
 c.fillRect(xx-3,yy-10,53,20);label(c,name,xx+3,yy,"left","#fff");
 line(c,[[12,h-14],[12+unit*interval,h-14]],dim,2);label(c,interval+" L",19+unit*interval,h-14,"left");
}
$("memberPanel").ontoggle=inspectSystem;
$("worstBody").onclick=()=>focusMember(ranks.at(-1).i,"max");
$("medianBody").onclick=()=>focusMember(ranks[Math.floor(ranks.length/2)].i,"mid");
$("memberIndex").oninput=e=>focusMember(Number(e.target.value)-1);
$("starfield").onclick=e=>{
 if(!starView)return;
 const {base,x,y,p,q}=starView;
 let best=Infinity,chosen=0;
 for(let k=0;k<base.length;k+=6){
  const d=(e.offsetX-x(base[k+p]))**2+(e.offsetY-y(base[k+q]))**2;
  if(d<best){best=d;chosen=k/6}
 }
 focusMember(chosen);
};
function snapshot(){
 const rows=D.scale.groups.filter(x=>x.dim===dimension);
 table("initialForces",["天体数","单极 RMS","四极 RMS","复核后 RMS","单体 P95","峰值 · 前","峰值 · 后","收紧开角","最大绝对差 L/T²"],rows.map(g=>{
  const f=g.force;
  return [int(g.n),pct(g.monopole,4),pct(f.InitialRelativeRms,4),pct(f.RelativeRms,4),pct(f.P95Relative,4),
   pct(f.InitialPeakRelative,3),pct(f.PeakRelative,3),int(f.Refined),tiny(f.PeakAbsolute)];
 }));
 table("shortTable",["天体数","时长 T","步长 T","树与逐对 L","步长差 L","树与半步长 L","粗步长差 L"],rows.map(g=>[
  int(g.n),g.end,"1/"+(1/g.h),...[g.step.OpeningGap,g.step.StepGap,g.step.CombinedGap,g.oldGap].map(x=>tiny(x.PositionRms))
 ]));
 const dop=rows.find(x=>x.n===64).dop853;
 table("dop",["64 体 · 相对 DOP853","位置 RMS · L","速度 RMS · L/T"],[
  ["逐对　1/128","old"],["逐对　1/2048","direct"],["逐对　1/4096","half"],["树近似　1/2048","tree"]].map(([a,k])=>[a,tiny(dop[k].PositionRms),tiny(dop[k].SpeedRms)]));
}
group("dimSelect",[[2,"二维盘"],[3,"三维星团"]],dimension,k=>{dimension=k;snapshot()});
function scan(){
 const a=Number($("rmsLimit").value)/100,b=Number($("p95Limit").value)/100;
 txt("rmsOutput",pct(a,2));txt("p95Output",pct(b,2));
 const rows=D.scan.scan, pass=r=>r.RelativeRms<=a&&r.P95Relative<=b;
 const pick=rows.filter(pass).at(-1);
 txt("decision",pick?"在这份快照中，满足两项上限的最大开角是 "+dec(pick.Opening,2)+"。再用短程轨道检查后决定是否应用。":"六档均未达标。可以改用逐对计算，或重新考虑所需的误差上限。");
 table("scanTable",["开角","相对 RMS","单体 P95","最大相对差","单次耗时 ms","满足两项"],rows.map(r=>[
  dec(r.Opening,2),pct(r.RelativeRms,5),pct(r.P95Relative,5),pct(r.PeakRelative,4),dec(r.TreeMs),pass(r)?"是":"否"
 ]),[rows.indexOf(pick)]);
}
$("rmsLimit").oninput=$("p95Limit").oninput=scan;
snapshot();scan();
const paired=D.scan.benchmark;
txt("solverTrial",int(paired.Targets)+" 体三维星团，开角 "+dec(paired.Theta,2)+"，两路均忽略接触。每轮预热 "+paired.Warmup+" 步，再计时 "+paired.Steps+" 步，终点的位置均方根差为 "+tiny(paired.Gap.PositionRms)+" L。");
table("pairedSolvers",["方法","试跑 ms","第 1 轮 ms","第 2 轮 ms","第 3 轮 ms","中位 ms","波动","物理速度 T/s"],
 [["逐对计算",paired.Direct],["树近似",paired.Tree]].map(([name,m])=>[name,dec(m.RehearsalMs,4),...m.Milliseconds.map(x=>dec(x,4)),dec(m.Median,4),pct(m.Spread,2),dec(m.SimulatedPerSecond,5)]));
const cpu=D.direct, profiles=cpu.profiles;
txt("cpuChecks","同一台 Windows 电脑的 "+profiles.length+" 种运行配置，每种记录 "+int(cpu.states)+" 个天体步。各步位置和速度、事件、末态及采样摘要逐位一致。独立重算末态能量读数的最大归一化差为 "+tiny(cpu.maxRelative)+"。表头的处理器数为 .NET 可见的逻辑处理器数。");
table("directCPU",["规模","步数",...profiles.map(p=>p.bits?p.bits+" 位 · "+p.cores+" 处理器 ms":"标量 ms"),"能量读数差"],
 cpu.cases.map(row=>[int(row.n)+" · "+row.dim+"D",row.steps,...profiles.map(p=>dec(row.milliseconds[p.name],4)),tiny(row.relative)]));
if(D.change){
 const change=D.change;
 txt("changeNote","用同一个测试程序交替加载 0.5 早期候选版和本次发行版。运行时可见 "+change.cores+
  " 个逻辑处理器，向量宽度 "+change.bits+" 位。六组实验逐步核对位置、速度与事件，摘要一致。");
 table("changeTable",["规模","步数","候选 ms/步","发行 ms/步","耗时比","势能读数差"],change.cases.map(row=>
  [int(row.n)+" · "+row.dim+"D",row.steps,dec(row.before,4),dec(row.after,4),dec(row.factor,2)+" ×",tiny(row.potentialDelta)]));
 $("changePanel").hidden=false;
}
const belt=D.scale.belt;
stats("beltStats",[["受力粒子",int(belt.count),"颗"],["剔除粒子后对照",belt.noBackReactionSteps,"步","两颗引力源逐步完全一致"],
 ["原工程与重开后对照",belt.continuedSteps,"步","比较全部天体"],["高阶参考解位置 RMS",tiny(belt.dop853.PositionRms),"L",belt.probeSamples+" 颗粒子抽样"]]);
txt("probeNotes","固定步长 1/"+1/belt.Dt+" T。独立参考解仅覆盖抽样粒子。复核包中的分支存档大小为 "+dec(belt.bytes/1048576,2)+" MiB。");

// Each curve is a sequence of actual callback intervals and committed fixed steps.
const boots=D.timings, meta=boots[0].meta, machine=(meta.gpu+" · "+D.driver+" · 2560 × 1440 · Forward+ · MSAA 2×");
const rowsOf=boot=>boot.systems.concat(boot.art);
const allRates=boots.flatMap(rowsOf);
function tierName(key){
 const [type,n]=key.split("-");
 return names[key]||({pair:"逐对",tree:"树近似 · 三维",disc:"树近似 · 二维",belt:"粒子环"}[type]+"　"+int(n));
}
let run=0,tier="tree-6000",tableSet="systems";
const rate=()=>rowsOf(boots[run]).find(r=>r.experiment===tier);
const trace=()=>D.raw[run][tier];
txt("machine",machine);
txt("throughput","Windows x64，显卡驱动 "+D.driver+"，.NET 可见 "+meta.cores+" 个逻辑处理器。"+meta.gpu+"。屏幕外绘制，客户端和渲染纹理均为 2560 × 1440，运行时系统报告的桌面尺寸为 "+meta.display+"。画质档 1，三维 MSAA 2×，应用限帧 120。星团和星尘环每档至少 30 秒，轨道作品每幅至少 18 秒，均带镜头运动。");
txt("overview","共 "+int(allRates.length)+" 次测试，记录 "+int(boots.reduce((s,g)=>s+g.frames,0))+" 个帧间隔和 "+int(boots.reduce((s,g)=>s+g.steps,0))+" 个物理步。"+allRates.filter(r=>r.meetsTarget).length+" 次同时通过帧时间与推进速度目标。");
for(const key of ["systems","art"]){
 const opt=el("optgroup",{label:key==="art"?"轨道作品":"规模测试"});
 for(const row of boots[0][key])opt.append(el("option",{textContent:tierName(row.experiment),value:row.experiment}));
 $("tier").append(opt);
}
group("runSelect",[[0,"第一轮"],[1,"第二轮"],[2,"第三轮"]],0,i=>{run=i;speed()});
group("rateRows",[["systems","规模测试"],["art","轨道作品"]],tableSet,k=>{tableSet=k;rateList()});
$("tier").onchange=()=>{tier=$("tier").value;speed()};
function chooseTier(key){
 tier=key;tableSet=names[key]?"art":"systems";pressed("rateRows",tableSet);
 if(page!=="speed")location.hash="speed";
 else{speed();window.scrollTo(0,0)}
}
function rateList(){
 const records=boots[0][tableSet].map((r,i)=>boots.map(d=>d[tableSet][i]));
 table("rateTable",["选择场景","步长 T","平均 FPS","最差 P95 ms","最慢 ms","目标 T/s","实际 T/s","最大速差"],records.map(series=>{
  const p=series[0], actual=by(series,"actual");
  return ['<button data-tier="'+p.experiment+'" aria-pressed="'+(tier===p.experiment)+'">'+esc(tierName(p.experiment))+"</button>",
   "1/"+(1/p.h),dec(by(series,"fps").reduce((a,b)=>a+b,0)/series.length,2),dec(Math.max(...by(series,"p95"))),
   dec(Math.max(...by(series,"max"))),p.requested,dec(Math.min(...actual),6)+" – "+dec(Math.max(...actual),6),
   pct(Math.max(...by(series,"relative")))];
 }),[records.findIndex(s=>s[0].experiment===tier)]);
 table("outliers",["测试","帧数",">16.7 ms",">33.34 ms","最差 P99 ms","最大时差 ms"],records.map(series=>[
  esc(tierName(series[0].experiment)),...["frames","over16","over33"].map(k=>int(by(series,k).reduce((a,b)=>a+b,0))),
  dec(Math.max(...by(series,"p99"))),dec(Math.max(...by(series,"maxGapMs")))
 ]));
}
table("legacyRates",["对照","帧数","P95 ms","最长 ms","实测 T/s"],D.legacy.accepted.map((k,i)=>{
 const info=D.legacy.runs[k];
 return [esc(D.traces.filter(t=>t.kind!=="earlier")[i].label),int(info.frames),dec(info.p95),dec(info.longest),dec(info.actual,6)];
}));
// Only a user-selected, size-limited JSON summary can enter this comparison.
// Summaries never become part of the built-in traces or measurements.
let deviceRequest=0;
function clearDevice(){
 deviceRequest++;
 $("trialTimes").open=false;
 for(const id of ["deviceStatus","deviceName","deviceSolvers","deviceTimes","deviceMotion","deviceAccuracy","deviceInterval","deviceScenes","deviceHint"])$(id).replaceChildren();
 for(const id of ["deviceStatus","deviceComparison","forgetDevice"])$(id).hidden=true;
 $("deviceFile").value="";
}
function deviceMessage(message,warn=false){
 txt("deviceStatus",message);$("deviceStatus").classList.toggle("warn",warn);$("deviceStatus").hidden=false;
}
function compareDevice(data,sample=false){
 const need=(v,msg)=>{if(!v)throw new Error(msg)};
 const positive=x=>Number.isFinite(x)&&x>0;
 const close=(a,b)=>Number.isFinite(a)&&Math.abs(a-b)<=1e-9*Math.max(1,Math.abs(b));
 const valid=n=>Number.isSafeInteger(n)&&n>0;
 need(data?.schema==="aether-device-v1"&&data.passed===true&&typeof data.includeFrames==="boolean",
  "请选择复核脚本完整运行后生成的 device.json。");
 need(data.binary===D.archives.binary&&data.project===D.restored.original,
  "程序或分享工程的版本不同。请用与本报告同时交付的两个 ZIP 重新测试。");
 const {portability,restore5,scale}=data.tests||{},b=data.benchmark,ref=D.scan.benchmark;
 need(portability?.observations===20&&portability.examples===4&&restore5?.checks===8&&data.rewind?.step===D.restored.firstHit&&
  data.rewind.count===D.restored.timelines&&data.rewind.goal===D.restored.newRadius&&scale?.checks>=27&&
  typeof scale.gpu==="string"&&scale.gpu.length>0&&scale.gpu.length<180&&typeof scale.renderer==="string"&&scale.renderer.length<=48&&
  /^\(\d+, \d+\)$/.test(scale.viewport),
  "工程复算或环境信息不完整。");
 need(b&&["Targets","Start","End","H","Theta","Quadrupole","Warmup","Steps"].every(k=>b[k]===ref[k]),
  "测速的初态、开角或积分步长不一致。");
 const differences=[["Position","位置差 L"],["Speed","速度差 L/T"]].map(([key,title])=>{
  const rms=key+"Rms",peak=key+"Max",gap=b.Gap;
  need(Number.isFinite(gap?.[rms])&&Number.isFinite(gap?.[peak])&&gap[rms]>=0&&gap[peak]>=gap[rms],
   "短程轨道记录不完整，或最大差小于均方根差。");
  return [title,tiny(ref.Gap[rms]),tiny(gap[rms]),tiny(ref.Gap[peak]),tiny(gap[peak])];
 });
 const solvers=["Direct","Tree"].map((id,i)=>{
  const t=b[id],ms=t?.Milliseconds;
  need(Array.isArray(ms)&&ms.length===3&&ms.every(positive),"缺少三轮物理计时。");
  const [fast,median,slow]=ms.slice().sort((a,b)=>a-b),span=slow/fast-1;
  need(close(t.Median,median)&&close(t.Spread,span)&&close(t.SimulatedPerSecond,1000*b.H/median),"三轮计时与摘要不一致。");
  return [i?"树近似 0.55":"逐对",dec(ref[id].Median,4),dec(median,4),dec(1000*b.H/median),
   pct(span,1)+(span>.3?" · 建议重测":"")];
 });
 const rows=[];
 let summary="",hint="只导入了物理计算和工程复核。加上 -IncludeFrames 再运行一次可查看画面和模拟推进实测。",passed=0;
 if(data.includeFrames){
  const {stress,artperf}=data.tests;
  for(const [test,key] of [[stress,"systems"],[artperf,"art"]]){
   const info=test?.surface;
   need(info?.resolution==="(2560, 1440)"&&info.quality===1&&test.gpu===scale.gpu&&test.renderer===scale.renderer&&
    valid(info.cores)&&Array.isArray(test.scenes)&&test.scenes.length===boots[0][key].length,
    "场景数量或采集环境不一致。请保持显示设置不变再测。");
   need(["display","resolution","dpi","scale","quality","cores"].every(k=>info[k]===stress.surface[k]),"两组测量中途改变了桌面设置。");
   test.scenes.forEach((r,i)=>{
    const all=boots.map(t=>t[key][i]),original=all[0];
    need(r?.scene===original.experiment&&r.h===original.h&&r.requested===original.requested&&
     [r.frames,r.steps].every(valid)&&[r.seconds,r.p95Ms,r.p99Ms,r.maxMs,r.peakMiB].every(positive)&&
     r.seconds>=(key==="systems"?30:18)&&r.p95Ms<=r.p99Ms&&r.p99Ms<=r.maxMs&&
     close(r.fps,r.frames/r.seconds)&&close(r.actual,r.steps*r.h/r.seconds),
     "有场景的计时、步数或推进速度不一致。");
    const meets=r.p95Ms<=16.7&&Math.abs(r.actual/r.requested-1)<=.01;
    need(meets===r.meetsTarget,"达标标记与记录不一致。");
    passed+=Number(meets);
    rows.push([esc(tierName(r.scene)),dec(Math.max(...by(all,"p95"))),dec(r.p95Ms),dec(r.fps,2),dec(r.maxMs),
     r.requested,dec(r.actual,6),meets?"达标":r.p95Ms>16.7?(Math.abs(r.actual/r.requested-1)>.01?"两项超限":"帧时超限"):"速差超限"]);
   });
  }
  summary="  本轮有 "+passed+" / "+rows.length+" 个场景同时达标。";
  hint="发行列取三轮中最差的 P95，复测列为一轮实测，均为 2560 × 1440。复测时 .NET 可见 "+stress.surface.cores+
   " 个逻辑处理器。帧间隔与实际推进速度需分别看，原始数据可用 scale_frames.py 逐帧复算。";
  table("deviceScenes",["场景","发行 P95 ms","复测 P95 ms","复测 FPS","最慢 ms","目标 T/s","实际 T/s","复测结果"],rows);
 }
 txt("deviceName",scale.gpu+" · "+scale.renderer);
 table("deviceSolvers",["2,048 体","发行 ms/步","复测 ms/步","复测 T/s","复测波动"],solvers);
 table("deviceTimes",["计算方式","第一轮","第二轮","第三轮","中位数"],["Direct","Tree"].flatMap((id,i)=>
  [[ref,"发行"],[b,"复测"]].map(([record,name])=>[name+(i?" · 树近似":" · 逐对"),
   ...record[id].Milliseconds.map(ms=>dec(ms,4)),dec(record[id].Median,4)])));
 txt("deviceMotion","算法复测的窗口视口为 "+scale.viewport.slice(1,-1).replace(", "," × ")+
  "。物理测速取三轮中位数，不含绘制和历史写入。最慢一轮耗时比最快一轮多出 30% 以上时，建议在电脑空闲时重测。");
 table("deviceAccuracy",["两种算法的终点差","发行均方根","复测均方根","发行单体最大","复测单体最大"],differences);
 txt("deviceInterval","逐对和树近似从同一初态走 "+(b.Warmup+b.Steps)+" 步，每步 1/"+Math.round(1/b.H)+
  " T。两列均方根各自比较同一台电脑上的两种算法。");
 txt("deviceHint",hint);
 $("deviceScenes").hidden=!rows.length;
 $("deviceComparison").hidden=false;
 const origin=sample?"同机复测示例来自同一台 Windows 测试机。发行三轮中 .NET 可见 "+boots[0].meta.cores+
  " 个逻辑处理器，本次独立复测可见 "+data.tests.stress.surface.cores+" 个。":"已读取所选文件并核对程序版本。";
 deviceMessage(origin+"工程保留 "+data.rewind.count+" 条时间线，首次达标为第 "+int(data.rewind.step)+" 步。"+summary,
  data.includeFrames&&passed<rows.length);
}
if(D.localRetest){
 $("sampleDevice").hidden=false;
 $("sampleDevice").onclick=()=>{
  clearDevice();$("forgetDevice").hidden=false;
  compareDevice(D.localRetest,true);
 };
}
$("solverHorizon").onclick=()=>{
 current=clusters.findIndex(g=>g.dim===3&&g.n===paired.Targets);
 choice=clusters[current].angles.findIndex(a=>a.theta===paired.Theta);
 field="Position";$("accuracyRef").value="opening";$("epoch").value=$("epoch").max;
 pressed("clusterSelect",current);pressed("quantity",field);
};
$("pickDevice").onclick=()=>$("deviceFile").click();
$("forgetDevice").onclick=()=>{clearDevice();$("pickDevice").focus()};
$("deviceFile").onchange=async event=>{
 const file=event.target.files[0];if(!file)return;
 clearDevice();
 const request=deviceRequest;
 $("forgetDevice").hidden=false;
 if(file.size>192*1024){deviceMessage("文件太大。请选择 device.json 摘要，原始帧数据另行核对。",true);return}
 try{
  const data=JSON.parse(await file.text());
  if(request===deviceRequest)compareDevice(data);
 }catch(err){
  if(request===deviceRequest)deviceMessage(err?.constructor===Error?err.message:"文件无法读取。请选择有效的 device.json。",true);
 }
};
function speed(){
 $("tier").value=tier;tableSet=names[tier]?"art":"systems";pressed("rateRows",tableSet);
 const r=rate(), [intervals]=trace();
 txt("runDetail",int(r.sources)+" 个引力源　·　"+int(r.passive)+" 颗测试粒子　·　末帧 "+int(r.batched)+" 个批绘点");
 stats("speedStats",[
  ["平均回调率",dec(r.fps,2),"FPS",int(r.frames)+" 帧 / "+dec(r.seconds,3)+" 秒"],
  ["P95 帧间隔",dec(r.p95),"ms","最长 "+dec(r.max)+" ms"],
  ["实际推进",dec(r.actual,5),"T/s","目标 "+r.requested+" T/s"],
  ["物理步数",int(r.steps),"步","步长 1/"+(1/r.h)+" T"]]);
 txt("paceAdvice",(r.meetsTarget?"本轮通过两项目标。":"本轮未同时满足两项目标。")+
 "速度相对目标相差 "+pct(r.relative)+"。最长一帧 "+dec(r.max)+" 毫秒，超过 16.7 毫秒的共有 "+r.over16+" 帧。末帧批绘点只统计视野内按点绘制的实例，离开视野和单独绘制的天体仍参加计算。");
 $("frameNumber").max=r.frames;
 $("frameNumber").value=intervals.indexOf(r.max)+1||1;
 drawSpeed();rateList();
}
function drawSpeed(){
 const [ms,steps]=trace(),n=ms.length,f=Number($("frameNumber").value)-1;
 txt("readFrame","第 "+int(f+1)+" 帧　"+dec(ms[f],4)+" ms　"+steps[f]+" 步");
 txt("frameNote","这一帧前进 "+tiny(steps[f]*rate().h)+" T，共有 "+int(rate().advancingFrames)+" 帧完成了物理步。");
 const ctx=context("timing",266);if(!ctx)return;
 const {c,w,h}=ctx,l=45,r=w-15,x=i=>l+(r-l)*i/(n-1),speedTop=Math.ceil(Math.max(...ms)/4)*4;
 grid(c,l,20,r,151,speedTop,v=>String(v));
 label(c,"ms",l,9,"left");label(c,"步",l,166,"left");line(c,[[l,234],[r,234]],muted);
 const maxSteps=Math.max(...steps,1);
 label(c,maxSteps,l-9,179,"right");label(c,0,l-9,234,"right");
 for(let j=0;j<5;j++){
  const i=Math.round((n-1)*j/4);
  label(c,String(i+1),x(i),251,j<4?"center":"right");
 }
 // Envelope per column retains the highest and lowest reading without aliasing spikes away.
 function series(values,y,color){
  const bins=Math.floor(r-l),points=[];
  for(let z=0;z<bins;z++){
   const start=Math.floor(z*n/bins),end=Math.max(start+1,Math.floor((z+1)*n/bins));let lo=Infinity,hi=-Infinity;
   for(let i=start;i<end;i++){lo=Math.min(lo,values[i]);hi=Math.max(hi,values[i])}
   points.push([l+z,y(lo)],[l+z,y(hi)]);
  }
  line(c,points,color);
  circle(c,x(f),y(values[f]),3.5,color);
 }
 series(ms,v=>151-v*131/speedTop,teal);series(steps,v=>234-v*55/maxSteps,"#db9762");
 line(c,[[x(f),16],[x(f),236]],"#e1f0ffbb");
}
$("frameNumber").oninput=drawSpeed;
$("timing").onclick=e=>{
 const n=trace()[0].length;
 $("frameNumber").value=1+Math.round((n-1)*clamp((e.offsetX-45)/($("timing").clientWidth-60),0,1));drawSpeed();
};
for(const [i,k] of ["slowest","largest"].entries())$(k).onclick=()=>{
 const a=trace()[i];$("frameNumber").value=a.indexOf(Math.max(...a))+1;drawSpeed()
};

// Re-integrate this specific planar challenge. The browser solution is
// checked against every independent Python sample, including the last step.
const challenge=D.challenge, {dt,center,gate,attempts}=challenge, narrow=D.transfer.narrow;
let radius=challenge.radius;
function integrate(vy){
 let x0=-.1,y0=0,x1=.9,y1=0,v0=0,w0=-.1,v1=0,w1=vy;
 const points=[];let best=Infinity,bestStep=-1,won=false;
 function kick(){
  const dx=x1-x0,dy=y1-y0;
  const a=dt*.5/Math.pow(dx*dx+dy*dy,1.5);
  v0+=.1*dx*a;w0+=.1*dy*a;v1-=.9*dx*a;w1-=.9*dy*a;
 }
 for(let step=0;step<=Math.floor(gate[1]/dt)+1;step++){
  const t=step*dt,d=Math.hypot(x1-center[0],y1-center[1]);
  points.push([x1,y1,d,x0,y0]);
  if(t>=gate[0]&&t<=gate[1]&&d<best){best=d;bestStep=step}
  if(best<=radius){won=true;break}
  if(t>gate[1])break;
  kick();x0+=dt*v0;y0+=dt*w0;x1+=dt*v1;y1+=dt*w1;kick();
 }
 return {points,best,bestStep,won,vy,end:points.length-1};
}
let peak=0;
const stored=attempts.map(a=>{
 const sim=integrate(a.velocityY);
 if(sim.end!==a.stop||sim.won!==a.won||sim.bestStep!==a.closestStep)throw Error("轨迹终点与工程不符");
 for(const [s,x,y,d] of a.track){
  const q=sim.points[s];
  peak=Math.max(peak,Math.abs(q[0]-x),Math.abs(q[1]-y),Math.abs(q[2]-d));
 }
 if(peak>1e-10)throw Error("独立轨迹对照超限");
 return sim;
});
radius=narrow.radius;
const smaller=integrate(stored[1].vy);
if(smaller.end!==narrow.step||Math.abs(smaller.best-narrow.distance)>1e-10)throw Error("窄环命中不一致");
radius=challenge.radius;
let launch=stored[1], zoomPath=false, progress=0, raf=0;
const trialMax=()=>Math.min(stored[0].end,launch.end), defaultTrial=()=>launch===stored[1]||launch===smaller;
group("targetSize",[[challenge.radius,"原题 · 0.04 L"],[narrow.radius,"窄环 · 0.02 L"]],radius,r=>{
 radius=r;
 pickTrial(defaultTrial()?(r===challenge.radius?stored[1]:smaller):integrate(launch.vy));
});
group("trialView",[[false,"全程"],[true,"目标区"]],false,flag=>{zoomPath=flag;drawPaths()});
function drawPaths(){
 const q=context("path");if(!q)return;
 const {c,w,h}=q;
 const half=zoomPath?.15:1.43, scale=h/(2*half);
 const X=x=>w/2+(x-(zoomPath?center[0]:-.18))*scale,Y=y=>h/2-(y-(zoomPath?center[1]:.04))*scale;
 const spacing=zoomPath?.04:.5;
 const lineColor="#1a293d";
 for(let i=-6;i<=6;i++){
  const x=X(i*spacing+(zoomPath?center[0]:0)),y=Y(i*spacing+(zoomPath?center[1]:0));
  line(c,[[x,0],[x,h]],lineColor);line(c,[[0,y],[w,y]],lineColor);
 }
 const active=progress*dt>=gate[0]&&progress*dt<=gate[1];
 const cx=X(center[0]),cy=Y(center[1]),rr=radius*scale;
 circle(c,cx,cy,rr,active?"#cadf6f25":"#b6c4d914");
 circle(c,cx,cy,rr,active?"#dcf783":"#98a9bf",false,1.8);
 label(c,"目标",cx,cy-rr-14,"center",active?"#dcf783":dim);
 for(const [i,s] of [stored[0],launch].entries()){
  const color=i?teal:peach, pts=s.points, current=pts[progress];
  const path=[];
  for(let j=0;j<=s.end;j+=3)path.push([X(pts[j][0]),Y(pts[j][1])]);
  path.push([X(pts.at(-1)[0]),Y(pts.at(-1)[1])]);
  line(c,path,color+"46",1.2);
  const past=path.slice(0,Math.floor(progress/3)+1);
  past.push([X(current[0]),Y(current[1])]);line(c,past,color,2);
  const u=X(current[0]),v=Y(current[1]);
  circle(c,u,v,7,color+"35");circle(c,u,v,3.9,color);circle(c,u,v,1.7,"#fff");
  const starX=X(current[3]),starY=Y(current[4]);
  circle(c,starX,starY,8,color+"25");circle(c,starX,starY,4.7,color+"c5");circle(c,starX,starY,2.3,"#fff");
  if(zoomPath&&(u<0||v<0||u>w||v>h)){
   const f=Math.min((w/2-10)/Math.max(1,Math.abs(u-cx)),(h/2-10)/Math.max(1,Math.abs(v-cy)));
   const ox=cx+f*(u-cx), oy=cy+f*(v-cy);
   circle(c,ox,oy,4,color,false);line(c,[[ox,oy],[cx+(f*.94)*(u-cx),cy+(f*.94)*(v-cy)]],color);
  }
 }
 const leg=spacing*scale;
 line(c,[[14,h-17],[14+leg,h-17]],dim,1.5);label(c,spacing+" L",21+leg,h-17,"left");
 label(c,zoomPath?"边缘空心点表示方向":"XY",w-10,h-17,"right");
}
function pauseTrial(){
 if(raf)cancelAnimationFrame(raf);raf=0;txt("trialPlay",progress>=trialMax()?"重播":"播放");
}
function showStep(step){
 progress=clamp(step,0,trialMax());
 $("trialStep").value=progress;
 const [a,b]=[stored[0].points[progress],launch.points[progress]];
 txt("trialClock",int(progress)+" 步　·　"+dec(progress*dt,6)+" T");
 txt("gate",progress*dt<gate[0]?"尚未开窗":progress*dt>gate[1]?"时间已过":"时间窗内");
 txt("trialPlay",raf?"暂停":progress>=trialMax()?"重播":"播放");
 txt("secondLabel",defaultTrial()?"第二次":"自选初速");
 stats("trialStats",[
  ["第一次",dec(a[2],5),"L","初速 0.91 L/T"],
  [defaultTrial()?"第二次":"自选初速",dec(b[2],5),"L","初速 "+dec(launch.vy,7)+" L/T"],
  ["两次位置相距",dec(Math.hypot(a[0]-b[0],a[1]-b[1]),5),"L","同一物理步"],
  ["目标球半径",dec(radius,2),"L","4.25 – 4.55 T"]]);
 const result=launch.won?(progress===launch.end?"本步首次进入目标球。":"这条轨道将在第 "+int(launch.end)+" 步首次进入目标球。"):
  "窗口内没有进入目标球，最近距离为 "+dec(launch.best,5)+" L。";
 txt("moveResult",(defaultTrial()?"第二次尝试，":"自选轨道，")+result+(launch.won?"上一物理步距球心 "+dec(launch.points[launch.end-1][2],6)+" L，命中步为 "+dec(launch.points[launch.end][2],6)+" L。":""));
 $("trialBack").disabled=!progress;drawPaths();
}
function pickTrial(choice){
 pauseTrial();launch=choice;
 $("trialStep").max=trialMax();
 txt("launchV",dec(launch.vy,9)+" L/T");
 $("launch").value=Math.round(launch.vy*10000);
 $("launch").setAttribute("aria-valuetext",dec(launch.vy,9)+" L/T");
 showStep(trialMax());
}
$("trialStep").oninput=e=>{pauseTrial();showStep(Number(e.target.value))};
$("launch").oninput=e=>pickTrial(integrate(Number(e.target.value)/10000));
 $("trialReset").onclick=()=>{radius=challenge.radius;pressed("targetSize",radius);pickTrial(stored[1])};
$("trialEnd").onclick=()=>{pauseTrial();showStep(trialMax())};
$("trialGate").onclick=()=>{pauseTrial();showStep(Math.ceil(gate[0]/dt))};
$("trialBack").onclick=()=>{pauseTrial();showStep(progress-1)};
$("trialPlay").onclick=()=>{
 if(raf){pauseTrial();return}
 const start=performance.now(), previous=progress===trialMax()?0:progress;
 const next=t=>{
  showStep(previous+Math.max(0,Math.floor((t-start)/3)));
  if(progress<trialMax())raf=requestAnimationFrame(next);else pauseTrial();
 };
 raf=requestAnimationFrame(next);
};
document.addEventListener("visibilitychange",()=>{if(document.hidden)pauseTrial()});
table("trialOriginal",["随附工程","次星 vᵧ L/T","终止步","时刻 T","窗内最小距离 L","结论"],attempts.map(a=>[
 "尝试 "+a.line,dec(a.velocityY,15),int(a.stop),a.time,dec(a.closest,7),a.won?"首次命中":"到期未达"]));
const clocksChecked=attempts.reduce((s,a)=>s+a.track.length,0);
txt("narrowStudy","缩小目标后，两次尝试的初速度保持不变。青色轨道到第 "+int(narrow.step)+" 步才首次进入窄环，比原题晚了 "+(narrow.step-stored[1].end)+" 步。窄环题只允许一次干预。复核包内附改题后返回的空白题目和完整解法。");
txt("trialVerify","本页对照了 "+int(clocksChecked)+" 个轨迹采样，坐标和距目标距离的最大绝对差为 "+tiny(peak)+" L。独立脚本还核对了 "+
 int(attempts.reduce((s,a)=>s+a.checkpoints,0))+" 个检查点，并拒绝 "+challenge.negative.length+" 种被改动的题目或记录。");
pickTrial(stored[1]);

// Screenshot index and provenance of the packaged release.
const pictures=D.photos, groups=Array.from(new Set(by(pictures,"group")));
for(const g of groups)$("shotGroup").append(el("option",{value:g,textContent:g}));
function showShot(index){
 shot=(index+pictures.length)%pictures.length;
 const p=pictures[shot];
 $("shotGroup").value=p.group;
 const items=pictures.map((x,i)=>[x,i]).filter(([x])=>x.group===p.group);
 $("shotChoice").replaceChildren(...items.map(([x,i])=>el("option",{value:i,textContent:x.title})));
 $("shotChoice").value=shot;
 $("picture").src=p.data;$("picture").alt=p.title;txt("shotDesc",p.detail);
 txt("shotNumber",count(shot,pictures.length));
}
$("shotGroup").onchange=e=>showShot(pictures.findIndex(p=>p.group===e.target.value));
$("shotChoice").onchange=e=>showShot(Number(e.target.value));
$("nextShot").onclick=()=>showShot(shot+1);$("prevShot").onclick=()=>showShot(shot-1);
showShot(0);
const archiveEntries=Object.entries(D.archives.ui);
stats("auditStats",[["核心用例",int(D.tests),"项"],["界面流程",Object.keys(D.ui).length,"组",int(D.assertions)+" 项检查"],
 ["解压后复测",archiveEntries.length,"组",int(archiveEntries.reduce((s,[_,r])=>s+r.count,0))+" 项检查"],
 ["作品原图",works.length*3,"张","横屏 · 竖屏 · 超宽"]]);
table("runList",["核对内容","流程数","检查项"],D.groups.map(g=>[esc(g.name),g.runs.length,g.count]));
table("videoChecks",["视频","分辨率","总帧数","不同帧数","接缝比"],[
 ["演示 · 原片",D.clips.artclip.source],["演示 · MP4",D.clips.artclip.encoded],
 ["环绕 · 原片",D.clips.orbitloop.source],["环绕 · MP4",D.clips.orbitloop.encoded],
 ["二维环绕",D.clips.flat]
 ].map(([name,item])=>[name,item.size,int(item.frames),int(item.unique),item.loop?dec(item.seamRatio,4):"—"]));
html("labCheck","<p>两档窗口的课堂 CSV 共 "+int(D.tables.rows)+" 行、"+int(D.tables.readings)+" 个读数，最大绝对差 "+tiny(D.tables.maxDifference)+
 "。手绘曲线复核 "+int(D.brushes.samples)+" 个采样，最大绝对差 "+tiny(D.brushes.maxAbsolute)+"。</p><p>双时间线合并时刻 "+dec(D.checks.mergeTime,8)+
 " T。复核脚本拒绝 "+D.checks.badContacts+" 个修改过的碰撞样本与 "+D.checks.negative+" 个异常区间。下表是按各自第 100 个近心点测得的累计进动，阈值为 "+dec(D.checks.tolerance,6)+"°。</p>");
table("apsides",["引力指数","应用累计角 °","独立参考 °","绝对差 °"],D.checks.angles.map(([p,a,b,e])=>[p,dec(a,7),dec(b,7),dec(e,7)]));
table("intervals",["复算区间","分段","观测","近心点","半步长核对","最大分量差 L"],D.checks.intervals.map(i=>[esc(i.name),i.segments,int(i.observations),int(i.periapses),i.half_step_checks,tiny(i.worstPosition)]));
html("transfer","<p>离线重建通过 "+D.archives.core+" 项核心检查。发行物理库重新生成了 8 份示例，核对了四份新增工程的续算结果。完整挑战里保留 "+D.shared.attempts.length+
 " 条尝试，空白题目无干预、结果和答案分支。</p><p>独立窗口重开分享工程，首次达标后再运行 "+D.restored.advanced+
 " 步。两次重演都在第 "+int(D.restored.firstHit)+" 步命中。将目标半径改为 "+D.restored.newRadius+
 " L 后，新题保留原有分支，成绩清空。返回的工程共 "+D.restored.timelines+" 条时间线，独立复算位置与速度的最大数值差为 "+tiny(D.restored.maxError)+
 "，并识别出 "+D.restored.rejected.length+" 种篡改。</p><p>Windows 与 Mac 包内的物理库 SHA-256 相同。</p><code>"+esc(D.mac.sharedCoreSha256)+"</code>");
table("transferChecks",["往返工程","天体数","核对轨迹点","位置最大差 L","速度最大差 L/T","轨迹最大差 L"],
 D.transfer.checks.map(row=>[({bloom:"日冕花",cluster:"星团",belt:"星尘环",shared:"完整挑战"})[row.id],int(row.bodies),
  int(row.after.points),tiny(Math.max(row.before.gap.PositionMax,row.after.gap.PositionMax)),
  tiny(Math.max(row.before.gap.SpeedMax,row.after.gap.SpeedMax)),tiny(Math.max(row.before.maxTrackGap,row.after.maxTrackGap))]));
const archiveNames={
 guide:"新手引导与参数手册",art:"轨道艺术与取景",scale:"大规模模拟与误差",sharing:"收藏、分享与出题",
 "solution-reopen":"重开分享的解法",restore5:"重开随包挑战",builder:"创建实验",history:"历史与分支",
 reopen:"重开分支工程",restore3:"重开合并示例",laws:"编辑定律",classroom:"经典实验课堂",
 lawlesson:"手绘力曲线","lesson-reopen":"重开手绘实验",restore4:"重开定律对照",compatibility:"读取前四版工程"
};
const dimensions=s=>esc(s.replace(/^\((\d+),\s*(\d+)\)$/,"$1 × $2"));
const fixedCount=archiveEntries.filter(([,r])=>r.fixedCanvas).length;
table("archiveUI",["解压复测","原包视口","核对画幅","检查项"],archiveEntries.map(([key,r])=>[
 '<span title="'+esc(key)+'">'+esc(archiveNames[key]||key)+'</span>',dimensions(r.nativeViewport),
 dimensions(r.viewport)+(r.fixedCanvas?" · 副本":""),r.count]));
txt("canvasNote",fixedCount?"原包先在系统允许的尺寸完成检查。"+fixedCount+
 " 组因视口与指定画幅不同，在独立副本中固定渲染尺寸后重跑。复测结果不重复计数，设置不会写入发行包。":
 "全部 "+archiveEntries.length+" 组均直接在解压后的原包中完成，实际视口与指定画幅一致。");
const modal=$("light");
function showZoom(){
 const isWork=page==="album", file=isWork?works[art].files[format]:pictures[shot];
 $("lightImage").src=file.data;
 $("lightImage").alt=isWork?works[art].meta.Title:file.title;
 txt("lightTitle",$("lightImage").alt+"　·　"+(isWork?file.title+"预览":count(shot,pictures.length)));
 $("zoomBox").scrollTop=$("zoomBox").scrollLeft=0;
}
function full(){
 $("zoomBox").classList.remove("native");txt("ratio","原像素");
 showZoom();modal.showModal();
}
function rotate(delta){
 if(page==="album")work(art+delta);
 if(page==="audit")showShot(shot+delta);
 if(modal.open)showZoom();
}
$("plateOpen").onclick=$("fullShot").onclick=full;
$("close").onclick=()=>modal.close();
$("lightLeft").onclick=()=>rotate(-1);$("lightRight").onclick=()=>rotate(1);
$("ratio").onclick=$("lightImage").onclick=()=>{
 const native=$("zoomBox").classList.toggle("native");txt("ratio",native?"适应窗口":"原像素")
};
document.addEventListener("keydown",e=>{
 if(e.ctrlKey||e.metaKey||e.altKey||["INPUT","SELECT","TEXTAREA"].includes(e.target.tagName))return;
 if(!["audit","album"].includes(page))return;
 if(e.key==="ArrowLeft"||e.key==="ArrowRight"){e.preventDefault();rotate(e.key==="ArrowLeft"?-1:1)}
});
let jump=false;
document.addEventListener("click",e=>{
 const a=e.target.closest("[data-shot],[data-tier]");
 if(!a)return;
 e.preventDefault();
 if(a.dataset.shot){
  const index=pictures.findIndex(p=>p.file===a.dataset.shot);
  if(index<0)throw Error("缺失截图");
  showShot(index);jump=true;
  if(page==="audit")navigate();else location.hash="audit";
 }else chooseTier(a.dataset.tier);
});
function navigate(){
 const hash=location.hash.slice(1), sections=all("main>section");
 page=sections.find(item=>item.id===hash)?.id||"album";
 for(const item of sections)item.hidden=item.id!==page;
 for(const a of all("nav a")){
  if(a.hash==="#"+page)a.setAttribute("aria-current","page");else a.removeAttribute("aria-current");
 }
 if(modal.open)modal.close();
 if(page!=="puzzle")pauseTrial();
 if(page==="speed")speed();
 if(page==="physics")accuracy();
 if(page==="puzzle")showStep(progress);
 if(page==="audit"&&jump)$("shots").scrollIntoView({block:"start"});
 else window.scrollTo(0,0);
 jump=false;
}
$("backTop").onclick=e=>{e.preventDefault();window.scrollTo(0,0)};
for(const a of all("nav a,.brand"))a.addEventListener("click",e=>{
 if(a.hash===location.hash){e.preventDefault();window.scrollTo(0,0)}
});
window.addEventListener("hashchange",navigate);
window.addEventListener("resize",()=>{
 if(page==="physics"){drawGrowth();drawField()}
 if(page==="speed")drawSpeed();
 if(page==="puzzle")drawPaths();
});
navigate();
