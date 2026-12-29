"use strict";
const $=s=>document.getElementById(s), all=s=>Array.from(document.querySelectorAll(s)), set=(id,text)=>$(id).textContent=text;
const clamp=(x,a,b)=>Math.min(b,Math.max(a,x));
const fmt=(n,k=5)=>!Number.isFinite(n)?"—":n===0?"0":Math.abs(n)<1e-4||Math.abs(n)>=1e5?n.toExponential(Math.max(1,k-2)).replace(/\.?0+e/,"e"):String(+n.toPrecision(k));
const groupColor=["#85caff","#ffca70","#bcabff","#f690af"],mint="#1b5ce0",gold="#ae6b04",blue="#1958ca",rose="#b62c4c";
const media=matchMedia("(prefers-reduced-motion: reduce)");
let page="",card=DATA.cards[0],choice=0,dim=2,quantity=0,current=186,playing=false,baseTime=0,zoomed=true;
const cards=DATA.cards, run=(c=choice)=>DATA.series[`${card.Id}-${c}-${dim}`];
const button=(parent,label,click,on=false)=>{
    const b=document.createElement("button");b.textContent=label;b.onclick=click;
    b.setAttribute("aria-pressed",on);parent.append(b);return b;
};
function segments(parent,labels,pick,action){
    parent.replaceChildren();
    labels.forEach((label,i)=>button(parent,label,()=>action(i),pick===i));
}
function legend(name,color){
    return `<span><i style="background:${color}"></i>${name}</span>`;
}
function download(file,body){
    const url=URL.createObjectURL(new Blob(["\ufeff"+body],{type:"text/csv;charset=utf-8"}));
    const a=document.createElement("a");a.href=url;a.download=file;document.body.append(a);
    a.click();a.remove();setTimeout(()=>URL.revokeObjectURL(url),1000);
}
function surface(id){
    const canvas=$(id),ratio=Math.min(2.5,devicePixelRatio||1),w=canvas.clientWidth,h=canvas.clientHeight;
    if(w===0||h===0)return null;
    const px=Math.round(w*ratio),py=Math.round(h*ratio);
    if(canvas.width!==px||canvas.height!==py){canvas.width=px;canvas.height=py;}
    const c=canvas.getContext("2d");
    c.setTransform(ratio,0,0,ratio,0,0);c.clearRect(0,0,w,h);
    c.lineJoin="round";c.lineCap="round";c.textBaseline="middle";
    return {c,w,h};
}
function line(c,x,y,x2,y2,color,width=1){
    c.beginPath();c.moveTo(x,y);c.lineTo(x2,y2);c.lineWidth=width;c.strokeStyle=color;c.stroke();
}
function tag(c,label,x,y,color,align="left",font="12px Consolas, monospace"){
    c.fillStyle=color;c.font=font;c.textAlign=align;c.fillText(label,x,y);
}
function dot(c,x,y,r,color){c.fillStyle=color;c.beginPath();c.arc(x,y,r,0,2*Math.PI);c.fill();}
function canvasPlot(id,lines,xmin,xmax,ymin,ymax,marker,labels=fmt){
    const ctx=surface(id);if(!ctx)return;
    const {c,w,h}=ctx, l=w<360?69:77,r=w-19,t=18,b=h-30;
    const X=x=>l+(x-xmin)/(xmax-xmin)*(r-l),Y=y=>b-(y-ymin)/(ymax-ymin)*(b-t);
    for(let i=0;i<5;i++){
        const tx=xmin+(xmax-xmin)*i/4,v=ymin+(ymax-ymin)*i/4;
        line(c,l,Y(v),r,Y(v),"#dde6f0");
        tag(c,labels(v,4),l-9,Y(v),"#526a8b","right","11px Consolas, monospace");
        if(i%2===0||w>340){
            line(c,X(tx),t,X(tx),b,"#dde6f0");
            tag(c,fmt(tx,4),X(tx),b+17,"#526a8b",i===4?"right":i===0?"left":"center","11px Consolas, monospace");
        }
    }
    if(ymin<=0&&ymax>=0)line(c,l,Y(0),r,Y(0),"#a8bdd8");
    c.save();c.beginPath();c.rect(l-1,t-2,r-l+2,b-t+4);c.clip();
    for(const s of lines){
        c.beginPath();c.setLineDash(s.dash||[]);c.lineWidth=s.width||2;
        c.strokeStyle=s.color;
        let gap=true;
        for(const [x,y] of s.data){
            if(!Number.isFinite(y)){gap=true;continue;}
            const a=X(x),q=Y(y);
            if(gap)c.moveTo(a,q);else c.lineTo(a,q);
            gap=false;
        }
        c.stroke();
        if(s.nodes)for(const [x,y] of s.data)dot(c,X(x),Y(y),1.05,s.color);
    }
    c.restore();
    if(marker&&marker[0]>=xmin&&marker[0]<=xmax){
        let x=X(marker[0]),y=Y(marker[1]);
        line(c,x,t,x,b,"#c58a2bbd",1.2);dot(c,x,y,7,"#397bf630");dot(c,x,y,4.7,"#f6faff");dot(c,x,y,2.8,marker[2]||mint);
    }
    $(id).local=(x,y)=>[clamp((x-l)/(r-l),0,1)*(xmax-xmin)+xmin,clamp((b-y)/(b-t),0,1)*(ymax-ymin)+ymin];
}
function drag(id,start,move,end=()=>{}){
    let active=null;
    const cn=$(id);
    function data(e){
        const rect=cn.getBoundingClientRect();return cn.local(e.clientX-rect.left,e.clientY-rect.top);
    }
    cn.onpointerdown=e=>{
        if(!e.isPrimary||e.button!==0)return;
        active=e.pointerId;cn.setPointerCapture(active);start(...data(e));
    };
    cn.onpointermove=e=>{if(active===e.pointerId)move(...data(e));};
    cn.onlostpointercapture=cn.onpointerup=cn.onpointercancel=e=>{if(e.pointerId===active){active=null;end();}};
}
function initMenu(){
    for(const group of [false,true]){
        const label=group?"定律入门":"经典实验";
        const block=document.createElement("h3");block.textContent=label;
        $("experiments").append(block);
        const choices=document.createElement("optgroup");choices.label=label;$("chooser").append(choices);
        cards.filter(c=>c.IsLaw===group&&c.Id!=="triangle").forEach((c,i)=>{
            const name=c.Group===4?"三体的两种构型":c.Title;
            const el=button($("experiments"),name,()=>choose(c.Id));
            el.dataset.id=c.Id;el.innerHTML=`<span>${String(i+1).padStart(2,"0")}</span>${name}`;
            choices.append(new Option(name,c.Id));
        });
    }
    $("chooser").onchange=e=>choose(e.target.value);
}
function choose(id,variant=0,plot=null){
    stop();card=cards.find(c=>c.Id===id)||cards[0];choice=variant;quantity=plot??card.Plot;
    current=card.Id==="slingshot"?270:card.Id==="chaos"?510:card.Id==="binary"?100:card.Id==="ellipse"?148:342;
    $("compare").checked=false;zoomed=true;
    refresh();
    openPage("lab");
}
const unitName=s=>s==="1"?"无量纲":s;
let lastGuide="";
function buildGuide(){
    if(lastGuide===card.Id)return;
    lastGuide=card.Id;
    const guide=card.Guide;
    $("definitions").innerHTML=guide.Meanings.map((line,i)=>
        `<div><dt>${card.Quantities[i]}<small>${unitName(card.Units[i])}</small></dt><dd>${line}</dd></div>`).join("");
    set("thinking",guide.Prompt);set("feedback","先选一个答案，再用观测结果验证。你可以反复选择。");
    $("answers").replaceChildren();
    guide.Answers.forEach((answer,i)=>{
        button($("answers"),"AB"[i]+"　"+answer,()=>{
            const ok=guide.Correct===i;
            for(const [n,node] of Array.from($("answers").children).entries())node.setAttribute("aria-pressed",n===i);
            $("feedback").innerHTML=`<b class="${ok?"":"retry"}">${ok?"答对了":"再对照一下"}</b>${guide.Explanation}`;
        });
    });
}
function refresh(){
    buildGuide();
    const r=run(),activeId=card.Id==="triangle"?"eight":card.Id,group=card.IsLaw?"定律入门":"经典实验";
    $("chooser").value=activeId;
    for(const x of all("#experiments button"))x.setAttribute("aria-pressed",x.dataset.id===activeId);
    set("labNo",group+"　/　"+String(card.Group||cards.filter(c=>c.IsLaw).indexOf(card)+1).padStart(2,"0"));
    set("title",card.Title);set("question",card.Question);set("vary",card.Parameter);
    $("shape").hidden=card.Group!==4;
    segments($("shape"),["八字形","等边构型"],card.Id==="triangle"?1:0,i=>choose(i?"triangle":"eight",choice));
    segments($("choices"),card.Choices,choice,i=>{stop();choice=i;refresh();});
    segments($("dimension"),["二维","三维"],dim-2,i=>{stop();dim=i+2;refresh();});
    $("other").hidden=!$("compare").checked;
    const last=+$("other").value;$("other").replaceChildren();
    card.Choices.forEach((v,i)=>{if(i!==choice)$("other").add(new Option(v,String(i)));});
    $("other").value=String((last!==choice&&last<3)?last:(choice+1)%3);
    $("clock").max=r.points.length-1;
    $("zoom").hidden=!["solar","slingshot"].includes(card.Id);
    set("zoom",zoomed?"全景":"局部");
    set("basis",["质心系","主星系","次星系","共转系","指定天体系","惯性系"][r.frame]);
    set("projection",dim===2?"二维运动":"三维运动 · XY 投影");
    set("premise",card.Question);set("why",card.Principle);set("limit",card.Caution);
    set("goal",card.Watch);set("result",r.note);
    set("openPath",`按 F2 → ${group} → ${card.Group===4?"三体的两种构型 → ":""}${card.Title}。`);
    $("steps").replaceChildren();
    for(const key of ["First","Second","Third"]){
        const li=document.createElement("li");li.textContent=card[key];$("steps").append(li);
    }
    set("dt",`${r.steps.toLocaleString("en-US")} 步　·　h = ${fmt(r.dt,7)} T`);
    set("sceneHelp","手册回放已计算的实验采样。拖动时间或曲线可逐点读取，点击上方三项数值可换图。参数对照使用相同维度下的另一档初始设置。"+(dim===3?"三维模式允许垂直运动。初态共面且没有垂直分量时，轨道仍在原平面上。":"")+
        (card.Id==="slingshot"&&zoomed?"局部视野仅显示巨行星与探测器。":card.Id==="solar"&&zoomed?"局部视野显示太阳至木星。":""));
    $("metrics").replaceChildren();
    card.Quantities.forEach((name,i)=>{
        const b=button($("metrics"),name,()=>{quantity=i;update();});
        b.innerHTML=`<small>${name}</small><span class="num"></span><span>${unitName(card.Units[i])}</span>`;
        b.title=card.Guide.Meanings[i];
    });
    setupScene();update();
}
let scene;
function setupScene(){
    const r=run(),multi=r.bodies.some(b=>b[0]!=="A");
    let xmin=Infinity,ymin=Infinity,xmax=-Infinity,ymax=-Infinity;
    let parts=[];
    for(const [index,[group,indexInGroup,name,color]] of r.bodies.entries()){
        if(multi&&group!=="A"&&indexInGroup!==1)continue;
        if(zoomed&&((card.Id==="solar"&&indexInGroup>5)||(card.Id==="slingshot"&&indexInGroup===0)))continue;
        const start=3*index;
        for(const point of r.paths){
            xmin=Math.min(xmin,point[start]);xmax=Math.max(xmax,point[start]);
            ymin=Math.min(ymin,point[start+1]);ymax=Math.max(ymax,point[start+1]);
        }
        const tint=multi&&indexInGroup===1?groupColor[group.charCodeAt(0)-65]:"#"+color;
        const label=multi&&indexInGroup===1?group+" 组":name;
        parts.push({start,indexInGroup,group,label,tint});
    }
    scene={xmin,xmax,ymin,ymax,parts};
    $("names").innerHTML=parts.map(p=>legend(p.label,p.tint)).join("");
}
function orbit(){
    const ctx=surface("orbit");if(!ctx||!scene)return;
    const {c,w,h}=ctx,r=run(),{xmin,ymin,xmax,ymax,parts}=scene;
    const scale=.84*Math.min(w/Math.max(1e-9,xmax-xmin),h/Math.max(1e-9,ymax-ymin));
    const index=Math.round(current*(r.paths.length-1)/(r.points.length-1));
    const x=value=>w/2+(value-(xmin+xmax)/2)*scale;
    const y=value=>h/2-(value-(ymin+ymax)/2)*scale;
    const haze=c.createRadialGradient(w*.53,h*.52,2,w*.54,h*.48,w*.54);
    haze.addColorStop(0,"#20385677");haze.addColorStop(1,"#08132100");c.fillStyle=haze;c.fillRect(0,0,w,h);
    let s=74687351;
    const rand=()=>((s=Math.imul(48271,s)>>>0)/4294967296);
    for(let k=0;k<w*h/650;k++)dot(c,rand()*w,rand()*h,rand()*.74+.1,k%5?"#acccfa68":"#f1ffffac");
    const unit=10**Math.floor(Math.log10(w*.16/scale));
    const length=[5,2,1].map(k=>k*unit).find(u=>u*scale<w*.21)||unit;
    line(c,16,h-12,16+length*scale,h-12,"#93adc9");
    for(const i of [0,1])line(c,16+length*scale*i,h-15,16+length*scale*i,h-9,"#93adc9");
    tag(c,fmt(length)+" L",16,h-26,"#a5bace","left","11px Consolas, monospace");
    if(r.frame===0){
        line(c,x(0)-6,y(0),x(0)+6,y(0),"#fefdee85");line(c,x(0),y(0)-6,x(0),y(0)+6,"#fefdee85");
    }
    const where=(p,k)=>[x(r.paths[k][p.start]),y(r.paths[k][p.start+1])];
    const pos=p=>where(p,index);
    for(const p of parts){
        function trail(first,last,color,width){
            c.beginPath();
            for(let i=first;i<=last;i++){
                const pt=where(p,i);
                if(i===first)c.moveTo(...pt);else c.lineTo(...pt);
            }
            c.strokeStyle=color;c.lineWidth=width;c.stroke();
        }
        const left=card.Id==="resonance"?Math.max(0,index-107):0;
        const full=card.Id==="resonance"?Math.min(index+53,r.paths.length-1):r.paths.length-1;
        if(card.Id!=="lagrange")trail(left,full,p.tint+"46",1.2);
        trail(left,index,p.tint+"ce",1.75);
    }
    if(["ellipse","launch","binary","triangle"].includes(card.Id)){
        for(let i=0;i<(card.Id==="triangle"?3:1);i++)line(c,...pos(parts[i]),...pos(parts[(i+1)%parts.length]),"#cbdff89c",1.1);
    }
    if(card.Id==="ellipse"){
        const star=pos(parts[0]),planet=parts[1];
        for(let i=0;i<2;i++){
            c.beginPath();c.moveTo(...star);
            for(let k=0;k<=38;k++)c.lineTo(...where(planet,(index+256*i+k)%512));
            c.closePath();c.fillStyle=i?"#ffca883d":"#61ebd73d";c.fill();
        }
        tag(c,"等时扇区",w-14,14,"#b9dddf","right","12px sans-serif");
    }
    for(const p of parts){
        const [cx,cy]=pos(p),a=p.indexInGroup;
        let radius=a===0?9:5.2;
        if(["triangle","eight","binary"].includes(card.Id))radius=7;
        if(card.Id==="lagrange"&&a>1)radius=3.5;
        if(p.group!=="A")radius=4.1;
        const glow=c.createRadialGradient(cx,cy,0,cx,cy,radius*3.5);
        glow.addColorStop(0,p.tint+"77");glow.addColorStop(1,p.tint+"00");dot(c,cx,cy,3.5*radius,glow);
        const sphere=c.createRadialGradient(cx-radius*.32,cy-radius*.4,.3,cx,cy,radius);
        sphere.addColorStop(0,"#ffffff");sphere.addColorStop(.48,p.tint);sphere.addColorStop(1,p.tint+"9e");
        dot(c,cx,cy,radius,sphere);
        if(card.Id==="lagrange"&&a>1)tag(c,p.label,cx,cy+(a===6?13:-14),"#f5faff","center");
    }
}
function update(){
    if(page!=="lab")return;
    const r=run(),q=quantity,n=r.points.length-1;
    current=clamp(Math.round(current),0,n);$("clock").value=current;
    const t=r.points[current][0];set("time",`${fmt(t,5)} / ${fmt(r.points[n][0],5)} T`);
    for(const [i,b] of Array.from($("metrics").children).entries()){
        b.setAttribute("aria-pressed",i===q);b.children[1].textContent=fmt(r.points[current][i+1],6);
    }
    const trace=trial=>trial.points.map(p=>[p[0],p[q+1]]);
    const main=trace(r),lines=[{data:main,color:mint,width:2.1}];
    let keys=legend(card.Choices[choice],mint);
    if($("compare").checked){
        const other=+$("other").value;
        lines.unshift({data:trace(run(other)),color:gold,width:1.8});
        keys+=legend(card.Choices[other],gold);
    }
    if($("showRef").checked){
        lines.push({data:r.reference.map((v,i)=>[r.points[i][0],v[q]]),color:"#764bb5",width:1.5,dash:[3,7]});
        keys+=legend("DOP853","#764bb5");
    }
    $("traces").innerHTML=keys;
    const values=lines.flatMap(l=>l.data.map(p=>p[1]));
    const low=Math.min(...values),high=Math.max(...values),range=high-low;
    const origin=Math.abs(high)>0&&range<Math.abs(high)*.001?main[0][1]:0;
    const pad=Math.max(range*.09,Math.abs(high)*1e-12,1e-16);
    const delta=Math.abs(main[current][1]-r.reference[current][q]);
    const explanation=(origin?"纵轴为相对初值的变化。":"")+"横轴为时间 T。"+($("showRef").checked?`当前与参考解相差 ${fmt(delta)} ${unitName(card.Units[q])}。`:"");
    set("accuracy",explanation);
    canvasPlot("chart",lines,0,main[n][0],low-pad,high+pad,main[current],(v,k)=>fmt(v-origin,k));
    orbit();
}
function seek(x){
    const points=run().points;
    stop();current=Math.round(x/points.at(-1)[0]*(points.length-1));update();
}
function stop(){playing=false;set("play","播放轨道");}
function frame(time){
    if(!playing||page!=="lab")return;
    const old=current,n=run().points.length-1;
    current=Math.min(n,Math.round(n*(time-baseTime)/11000));
    if(current!==old)update();
    if(current>=n)stop();else requestAnimationFrame(frame);
}
$("play").onclick=()=>{
    if(playing)return stop();
    const n=run().points.length-1;
    if(current===n)current=0;
    playing=true;set("play","暂停");baseTime=performance.now()-11000*current/n;requestAnimationFrame(frame);
};
$("clock").oninput=()=>{stop();current=+$("clock").value;update();};
$("chart").onkeydown=e=>{
    if(e.key==="ArrowLeft"||e.key==="ArrowRight"){
        stop();e.preventDefault();current+=e.key==="ArrowLeft"?-1:1;update();
    }
};
drag("chart",seek,seek);
$("compare").onchange=refresh;$("other").onchange=$("showRef").onchange=update;
$("zoom").onclick=()=>{zoomed=!zoomed;refresh();};
$("csv").onclick=()=>{
    let rows=[["实验","维度","参数","参数值","时间_T",...card.Quantities.map((s,i)=>s+"_"+card.Units[i]),...card.Quantities.map((s,i)=>"DOP853_"+s+"_"+card.Units[i])]];
    for(const i of ($("compare").checked?[choice,+$("other").value]:[choice])){
        const r=run(i);
        rows=rows.concat(r.points.map((p,j)=>[card.Title,dim+"D",card.Parameter,card.Values[i],...p,...r.reference[j]]));
    }
    download(`Aether-${card.Id}-${dim}D.csv`,rows.map(r=>r.join(",")).join("\r\n"));
};

let historyK=[],lastK=null;
const defaultK=()=>Array.from({length:129},(_,i)=>1-.35*Math.max(0,1-Math.abs(i-64)/32));
let K=defaultK();
function remember(){historyK.push([...K]);if(historyK.length>64)historyK.shift();}
function kAt(r){
    const p=clamp(r*64,0,128),i=Math.min(127,Math.floor(p));return K[i]+(p-i)*(K[i+1]-K[i]);
}
function force(r,draw=true){
    const upper=+$("range").value,kind=$("lawKind").value;
    if(upper>0&&r>upper)return 0;
    if(r<=0)return null;
    const sign=r<+$("reverse").value?-1:1,p=kind==="wave"?2:kind==="formula"?0:+kind;
    const amplitude=kind==="wave"?1+.25*Math.sin(.5*Math.PI*(+$("phase").value)):1;
    const f=kind==="formula"?1/(r*r):1;
    return sign*.09*amplitude*r**(-p)*f*(draw?kAt(r):1);
}
function lawPlot(){
    if(page!=="force")return;
    const radius=+$("radius").value/128,rev=+$("reverse").value,cut=+$("range").value;
    set("radiusValue",fmt(radius,9)+" L");set("rangeValue",cut?cut+" L":"关闭");
    set("reverseValue",rev?rev+" L":"关闭");set("phaseValue",$("phase").value+" T");
    $("phase").disabled=$("lawKind").value!=="wave";$("undo").disabled=historyK.length===0;
    const k=kAt(radius),f=force(radius);
    $("forceNumbers").innerHTML=`<span>r = ${fmt(radius,8)} L</span><span>k = ${fmt(k,7)}</span><span class="${f>=0?"mint":"gold"}">F = ${fmt(f,7)} ML/T²</span>`;
    canvasPlot("drawK",[{data:K.map((v,i)=>[i/64,v]),color:mint,width:2.3,nodes:true}],0,2,-2,2,[radius,k,gold]);
    const values=Array.from({length:481},(_,i)=>.25+i/256);
    const a=values.map(r=>[r,force(r)]),b=values.map(r=>[r,force(r,false)]);
    const all=[...a,...b].map(p=>p[1]),lo=Math.min(0,...all),hi=Math.max(0,...all),pad=Math.max(.015,(hi-lo)*.07);
    canvasPlot("drawF",[{data:b,color:gold,width:1.5,dash:[5,5]},{data:a,color:mint,width:2.2}],.25,2.125,lo-pad,hi+pad,[radius,f]);
}
function nodeInput(n){
    $("index").value=n;$("value").value=+K[n].toFixed(7);set("nodeInfo",`${n} 号节点　·　${n/64} L`);
}
function drawNode(r,v){
    const n=clamp(Math.round(r*64),0,128);v=+v.toFixed(7);
    if(lastK!==null&&lastK!==n){
        for(let j=lastK+Math.sign(n-lastK);j!==n;j+=Math.sign(n-lastK))
            K[j]=K[lastK]+(v-K[lastK])*(j-lastK)/(n-lastK);
    }
    K[n]=v;lastK=n;nodeInput(n);$("radius").value=Math.max(1,n*2);lawPlot();
}
drag("drawK",(r,k)=>{remember();lastK=null;drawNode(r,k);},drawNode,()=>lastK=null);
function pickForce(r){$("radius").value=Math.round(r*128);lawPlot();}
drag("drawF",pickForce,pickForce);
for(const id of ["radius","range","reverse","phase","lawKind"])$(id).oninput=lawPlot;
$("index").onchange=()=>{
    const n=+$("index").value;if($("index").value!==""&&Number.isInteger(n)&&n>=0&&n<=128)nodeInput(n);
};
$("node").onclick=()=>{
    const i=+$("index").value,v=+$("value").value;
    if($("index").value===""||$("value").value===""||!Number.isInteger(i)||i<0||i>128||!Number.isFinite(v)||Math.abs(v)>2){
        set("nodeInfo","编号为 0 至 128 的整数，乘子须在 −2 至 2 之间。");return;
    }
    remember();K[i]=v;nodeInput(i);$("radius").value=Math.max(1,2*i);lawPlot();
};
$("undo").onclick=()=>{if(historyK.length)K=historyK.pop();nodeInput(64);lawPlot();};
$("example").onclick=()=>{
    remember();K=defaultK();nodeInput(64);
    for(const [key,val] of Object.entries({reverse:0,range:0,phase:1,radius:128,lawKind:2}))$(key).value=val;
    lawPlot();
};
$("clear").onclick=()=>{remember();K.fill(1);nodeInput(64);lawPlot();};
$("curveCsv").onclick=()=>{
    const rows=[["node","r_L","k","F_ML_T2","status","model","reverse_L","range_L","time_T"]];
    for(let i=0;i<=272;i++){
        const r=i/128;
        rows.push([i%2===0&&i<=256?i/2:"",r,kAt(r),force(r),r?"defined":"undefined",$("lawKind").value,$("reverse").value,$("range").value,$("phase").value]);
    }
    download("Aether-curve.csv",rows.map(a=>a.join(",")).join("\r\n"));
};
let topic=-1;
function terms(){
    const text=$("search").value.trim().replaceAll("₀","0"),token=text.toLowerCase();
    const hits=DATA.terms.filter(([g,keys,...values])=>(topic===-1||topic===g)&&
        (!token||values.join(" ").replaceAll("₀","0").toLowerCase().includes(token)||keys.toLowerCase().split(" ").includes(token)));
    function score(item){
        const name=item[2].replaceAll("₀","0");
        return text?(name.includes(text)?4:name.toLowerCase().includes(token)?3:item[1].split(" ").includes(text)?2:0):0;
    }
    hits.sort((a,b)=>score(b)-score(a));
    set("termCount",`共 ${DATA.groups.length} 类　/　显示 ${hits.length} 项，全部 ${DATA.terms.length} 项`);
    $("topics").innerHTML="<h3>按主题筛选</h3>";
    ["全部",...DATA.groups].forEach((name,i)=>{
        button($("topics"),name,()=>{topic=i-1;$("search").value="";terms();},topic===i-1);
    });
    $("terms").innerHTML=hits.map(([g,key,name,unit,meaning,tryIt])=>
        `<article class="term panel inner"><div class="dim">${DATA.groups[g]}</div><h2>${name}</h2><div class="unit">${unit}</div><p>${meaning}</p><p class="tip"><b class="mint">试一试　</b>${tryIt}</p></article>`).join("")||
        '<p class="hint">没有匹配的参数。试试更短的词，例如「质量」「力」或「节点」。</p>';
}
$("search").oninput=()=>{topic=-1;terms();};
$("resetSearch").onclick=()=>{topic=-1;$("search").value="";terms();$("search").focus();};
function proof(){
    const s=DATA.summary,l=DATA.law;
    $("stats").innerHTML=[[s.groups,"独立积分组"],[s.checks,"状态检查点"],[s.readings,"逐项核对的读数"]].map(([n,name])=>
        `<div class="stat"><b>${n.toLocaleString("en-US")}</b><small>${name}</small></div>`).join("");
    set("newton",`一组使用 p = 2，另一组使用 p = 0 和公式 (r0/r)^2。到第 100 次近心，共积分 ${l.Steps.toLocaleString("en-US")} 步。第二颗天体逐步最大位置差 ${fmt(l.dr,6)} L，最大速度差 ${fmt(l.dv,6)} L/T。同序号累计进动角相差 ${fmt(Math.abs(l.angle),6)}°。`);
    set("newtonNote","两组都用相同的固定步长求解。这个试验检查公式改写的一致性。下表另用高阶自适应积分器检查轨道和观测量。");
    set("sampleCheck",`在上限为 2 L 的 129 节点曲线上，除奇异的零距离外，检查节点、区间中点和超过上限的位置，共 ${s.curve.samples} 次试算。乘子最大差 ${fmt(s.curve.maxK)}，力的最大相对差 ${fmt(s.curve.maxRelativeForce)}。`);
    set("budget",`在四组定律示例中，D 组 γ = 0.06 /T，运行 4 T。机械能变化 ${fmt(l.end.Change,9)}，阻力耗散 ${fmt(l.end.Dissipated,9)}，外加速度做功 ${l.end.Work}。残差 ΔE − W + D 为 ${fmt(l.end.Residual,6)} ML²/T²。`);
    for(const c of cards){
        const set=Object.entries(DATA.series).filter(([key])=>key.startsWith(c.Id+"-")).map(a=>a[1]);
        const err=i=>Math.max(...set.flatMap(t=>t.errors.map(p=>p[i])));
        const q=c.Plot,max=Math.max(...set.map(t=>t.maximum[q]));
        const row=document.createElement("tr");
        row.innerHTML=`<td></td><td>${fmt(err(0),6)}</td><td>${fmt(err(1),6)}</td><td>${c.Quantities[q]}</td><td>${fmt(max,6)} ${unitName(c.Units[q])}</td>`;
        button(row.children[0],c.Title,()=>{choose(c.Id);window.scrollTo(0,0);}).className="button-small";
        $("refTable").append(row);
    }
    set("environment",`Python ${s.python} · NumPy ${s.numpy} · SciPy ${s.scipy} · ${s.method}。相对容差 ${s.rtol}，绝对容差 ${s.atol}。这些差异只覆盖这里的初态、采样时刻与时长。三体近遇和更长时间的运行需重新复核。`);
    const m=s.mixed;
    $("velocity").innerHTML=m.steps.map((n,i)=>
        `<tr><td>1 / ${n/m.endTime}</td><td>${fmt(m.errors[i][0],7)}</td><td>${fmt(m.errors[i][1],7)}</td><td>${i?fmt(m.orders[i-1][0],7):"—"}</td><td>${i?fmt(m.orders[i-1][1],7):"—"}</td></tr>`).join("");
    const sources=[
        ["NASA · 开普勒定律","https://science.nasa.gov/solar-system/orbits-and-keplers-laws/"],
        ["NASA · 拉格朗日点","https://science.nasa.gov/resource/what-is-a-lagrange-point/"],
        ["NASA · 引力助推","https://science.nasa.gov/learn/basics-of-space-flight/primer/"],
        ["JPL · 行星物理参数","https://ssd.jpl.nasa.gov/planets/phys_par.html"],
        ["Heidelberg · 三体八字形","https://www.ita.uni-heidelberg.de/research/klessen/people/klessen/lectures/2009-A/CompPhys/heggie2000.pdf"],
        ["MNRAS · 共振角","https://academic.oup.com/mnras/article/469/4/4613/3828102"],
        ["UT Austin · 近心进动","https://farside.ph.utexas.edu/teaching/celestial/Celestialhtml/node43.html"],
        ["Burrau 三体问题","https://arxiv.org/abs/2109.07013"],
        ["OpenStax · 阻力","https://openstax.org/books/university-physics-volume-1/pages/6-4-drag-force-and-terminal-speed"]];
    $("sources").innerHTML=sources.map(([n,url])=>`<a href="${url}" target="_blank" rel="noopener noreferrer">${n} ↗</a>`).join("");
}
function paint(){
    if(page==="lab")update();
    else if(page==="force")lawPlot();
    else if(page==="accept"&&REPORT)window.paintReview();
}
function openPage(name){
    stop();page=["lab","force","manual","proof",...(REPORT?["accept"]:[])].includes(name)?name:"lab";
    for(const node of all("main>section"))node.hidden=node.id!==page;
    for(const link of all("[data-page]"))link.setAttribute("aria-pressed",link.dataset.page===page);
    if(location.hash!=="#"+page && document.readyState!=="loading")history.replaceState(null,"","#"+page);
    document.title=(page==="lab"?card.Title:document.querySelector("nav [aria-pressed=true]").textContent)+" · Aether";
    window.scrollTo(0,0);paint();
}
function init(){
    if(REPORT){
        document.querySelector('[data-page="accept"]').hidden=false;
        window.initReview();
    }
    initMenu();terms();proof();nodeInput(64);
    for(const link of all("[data-page]"))link.onclick=()=>openPage(link.dataset.page);
    document.querySelector(".brand").onclick=e=>{e.preventDefault();openPage("lab");};
    quantity=card.Plot;refresh();
    openPage(location.hash.slice(1)||(REPORT?"accept":"lab"));
    addEventListener("load",()=>{if(location.hash)window.scrollTo(0,0);});
    addEventListener("hashchange",()=>openPage(location.hash.slice(1)));
    addEventListener("resize",paint);
    if("ResizeObserver" in window){
        const observer=new ResizeObserver(paint);
        for(const node of all("canvas"))observer.observe(node);
    }
    document.addEventListener("visibilitychange",()=>{if(document.hidden)stop();});
}
try{init();}catch(error){$("error").hidden=false;set("error","手册未能完整加载。"+error.message);throw error;}
