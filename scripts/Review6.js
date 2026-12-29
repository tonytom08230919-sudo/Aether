"use strict";
const el=id=>document.getElementById(id);
const data=JSON.parse(el('dataset').textContent);
const frames=data.frames, samples=data.pair, shots=data.shots;
const duration=frames.length-1, hit=data.contact;
const clamp=(n,a,b)=>Math.max(a,Math.min(b,n));
const reduced=matchMedia('(prefers-reduced-motion:reduce)').matches;
const count=n=>n.toLocaleString('en-US');
function area(id){
    const c=el(id),r=c.getBoundingClientRect(),dpr=Math.min(devicePixelRatio||1,2);
    const w=Math.round(r.width),h=Math.round(r.height);
    if(c.width!==Math.round(w*dpr)||c.height!==Math.round(h*dpr)){
        c.width=Math.round(w*dpr);c.height=Math.round(h*dpr);
    }
    const g=c.getContext('2d');g.setTransform(dpr,0,0,dpr,0,0);g.clearRect(0,0,w,h);
    return {g,w,h};
}
function dot(g,x,y,r,tint){
    g.fillStyle=tint;g.beginPath();g.arc(x,y,r,0,Math.PI*2);g.fill();
}
function line(g,ax,ay,bx,by,color,width=1){
    g.strokeStyle=color;g.lineWidth=width;g.beginPath();g.moveTo(ax,ay);g.lineTo(bx,by);g.stroke();
}
function text(g,value,x,y,color,align='left',font='12px Consolas, monospace'){
    g.font=font;g.textAlign=align;g.textBaseline='middle';g.fillStyle=color;g.fillText(value,x,y);
}
let sky,sw,sh;
function backdrop(g,w,h,x,y){
    if(!sky||sw!==w||sh!==h){
        sw=w;sh=h;sky=document.createElement("canvas");sky.width=w*2;sky.height=h*2;
        const c=sky.getContext("2d");c.scale(2,2);
        const haze=c.createRadialGradient(x,y,10,x,y,w*.9);
        haze.addColorStop(0,'#182e4e');haze.addColorStop(.43,'#0b192f');haze.addColorStop(1,'#060e1c');
        c.fillStyle=haze;c.fillRect(0,0,w,h);
        let s=18;
        const random=()=>((s=(Math.imul(s,1664525)+1013904223)>>>0)/4294967296);
        for(let i=0;i<w*h/475;i++)dot(c,random()*w,random()*h,random()**3*1.1+.29,
            ['#78a3db55','#a4c9f995','#acc5e863','#fde9ce9e'][i%4]);
    }
    g.drawImage(sky,0,0,w,h);
}
const colors=[['#fffde4','#ffd771','#ec832d','#c25108'],['#c5f3ff','#47aafa','#1755bd','#082042'],['#ffdbb1','#ef9865','#a64825','#421c20'],['#e7fdff','#81c9eb','#2f69bf','#162755']];
function body(g,x,y,r,idx){
    const p=colors[idx],spread=idx===0?3.9:1.8;
    let halo=g.createRadialGradient(x,y,r*.7,x,y,r*spread);
    halo.addColorStop(0,p[1]+'7f');halo.addColorStop(.42,p[2]+'2b');halo.addColorStop(1,p[2]+'00');
    dot(g,x,y,r*spread,halo);
    const f=g.createRadialGradient(x-r*.37,y-r*.45,0,x-r*.27,y-r*.3,r*1.37);
    f.addColorStop(0,p[0]);f.addColorStop(.31,p[1]);f.addColorStop(.76,p[2]);f.addColorStop(1,p[3]);
    dot(g,x,y,r,f);
    if(idx===0){
        g.save();g.translate(x,y);g.rotate(.22);
        const glint=g.createLinearGradient(-r*3,0,r*3,0);
        glint.addColorStop(0,'#ffebaa00');glint.addColorStop(.5,'#ffefb2c4');glint.addColorStop(1,'#ffebaa00');
        line(g,-r*3,0,r*3,0,glint,1.2);g.restore();
    }
}
function drawUniverse(n){
    const {g,w,h}=area("universe"),now=frames[n];
    const scale=Math.min((w-92)/1.47,(h-85)/1.52);
    const X=v=>(v-.5)*scale+w/2, Y=v=>h/2-v*scale;
    backdrop(g,w,h,X(0),Y(0));
    const trace=(from,to,id,color,dash=false)=>{
        if(to<=from)return;
        g.beginPath();g.lineJoin='round';g.setLineDash(dash?[4,5]:[]);g.lineWidth=dash?1.45:2;
        for(let j=from;j<=to;j++){
            const [x,y]=frames[j][id];g.lineTo(X(x),Y(y));
        }
        g.strokeStyle=color;g.stroke();g.setLineDash([]);
    };
    trace(0,Math.min(n,hit-1),1,n<hit?'#5aa8f9':'#83b6e792',n>=hit);
    trace(0,Math.min(n,hit-1),2,n<hit?'#efaa6e':'#dba97f9d',n>=hit);
    if(n>=hit)trace(hit,n,1,'#96d9ff');
    for(const [index,[x,y,r]] of now.entries()){
        const bx=X(x),by=Y(y),rad=r*scale;
        const kind=index===1&&n>=hit?3:index;
        body(g,bx,by,rad,kind);
        const side=index===0?-1:1,off=kind===1?1:-1;
        // Keep labels clear of the two near-vertical tracks even at phone width.
        const ax=bx+side*(rad+(w<380?9:13));
        const ay=by+off*(rad+12);
        line(g,bx+side*.8*rad,by+off*.83*rad,ax,ay,'#b7d4ec91');
        const align=index===0?'right':'left';
        text(g,['曦光','蓝屿','赤砂','合并体'][kind],ax+side*6,ay,
            ['#ffe2a4','#bedfff','#ffd2b7','#d8eeff'][kind],align,'500 13px "Microsoft YaHei UI", sans-serif');
    }
    const length=.25*scale,u=w-length-25,v=h-22;
    line(g,u,v,u+length,v,'#9db9d9',1.5);
    for(const z of [u,u+length])line(g,z,v-3,z,v+3,'#9db9d9');
    text(g,'0.25 L',u+length*.5,v-13,'#bed3ed','center');
    el('hud').textContent=now.length+' 颗天体　·　'+(n>=hit?'合并后':'合并前');
}
let playing=false,animation,stamp,initial,gesture=null,cancelled=false;
function setRange(id,n){
    const slider=el(id);
    slider.value=n;slider.style.setProperty('--pct',100*n/Number(slider.max)+'%');
}
function show(n){
    n=clamp(Math.round(n),0,duration);
    setRange('seek',n);
    el('step').textContent='第 '+n+' / '+duration+' 步';
    el('clock').textContent=(n/1024).toFixed(6)+' T';
    el('seek').setAttribute('aria-valuetext',el('step').textContent);
    el('state').textContent=playing?'回放中':n===duration?'最新':'已暂停';
    el('prev').disabled=n===0;
    el('next').disabled=n===duration;
    document.querySelectorAll('[data-step]').forEach(btn=>btn.setAttribute('aria-pressed',String(+btn.dataset.step===n)));
    drawUniverse(n);
}
const step=()=>Number(el('seek').value);
function startStop(play){
    cancelAnimationFrame(animation);playing=play;
    el('playIcon').setAttribute('d',playing?'M6 5h4v14H6ZM15 5h4v14h-4Z':'M7 4l13 8-13 8Z');
    el('play').setAttribute('aria-label',playing?'暂停':'播放');el('play').title=(playing?'暂停':'播放')+'　空格';
    if(!play)return;
    stamp=performance.now();initial=step()===duration?0:step();
    let last=0;
    function tick(t){
        if(!playing)return;
        const n=Math.min(duration,initial+Math.floor(Math.max(0,t-stamp)*Number(el('speed').value)/1000));
        if(n===duration){startStop(false);show(n);return;}
        if(!reduced||t-last>=90){show(n);last=t;}
        animation=requestAnimationFrame(tick);
    }
    animation=requestAnimationFrame(tick);
}
function locate(n){startStop(false);show(n);}
function toggle(){if(playing)locate(step());else startStop(true);}
el('play').onclick=toggle;
el('prev').onclick=()=>locate(step()-1);
el('next').onclick=()=>locate(step()+1);
el('home').onclick=()=>locate(0);
el('end').onclick=()=>locate(duration);
el('speed').onchange=()=>{if(playing)startStop(true);};
el('seek').oninput=()=>locate(cancelled&&gesture!==null?gesture:step());
el('seek').onpointerdown=()=>{cancelled=false;gesture=step();locate(gesture);};
function release(revert){
    if(gesture!==null&&(cancelled||revert))locate(gesture);
    gesture=null;cancelled=false;
}
window.addEventListener('pointerup',()=>release(false));
window.addEventListener('pointercancel',()=>release(true));
window.addEventListener('blur',()=>release(true));
document.querySelectorAll('[data-step]').forEach(button=>button.onclick=()=>locate(+button.dataset.step));
document.addEventListener('visibilitychange',()=>{if(document.hidden&&playing)locate(step());});
document.addEventListener('keydown',e=>{
    if(e.ctrlKey||e.metaKey||e.altKey||el('zoom').open||e.target.closest('select,summary,#pair'))return;
    if(e.key==='Escape'&&gesture!==null){cancelled=true;locate(gesture);e.preventDefault();return;}
    if(e.target.closest('#chooser')){
        const list=[...el('chooser').querySelectorAll('button')],i=list.indexOf(e.target);
        const next={ArrowLeft:(i+list.length-1)%list.length,ArrowRight:(i+1)%list.length,Home:0,End:list.length-1}[e.key];
        if(Number.isInteger(next)){e.preventDefault();list[next].focus();showShot(next);}
        return;
    }
    if(el('time').getBoundingClientRect().bottom<130)return;
    if(e.key===' '&&!e.target.closest('button'))toggle();
    else if(e.key==='ArrowLeft')locate(step()-1);
    else if(e.key==='ArrowRight')locate(step()+1);
    else if(e.key==='Home'||e.key.toLowerCase()==='r')locate(0);
    else if(e.key==='End')locate(duration);
    else return;
    e.preventDefault();
});
let metric=1;
function drawCurve(){
    const {g,w,h}=area("curve"), id=+el('point').value;
    const values=samples.map(s=>s[metric]),lo=Math.min(...values),hi=Math.max(...values);
    const left=42,right=w-19,top=24,bottom=h-33;
    const X=i=>left+(right-left)*i/(values.length-1);
    const Y=v=>bottom-(v-lo)/(hi-lo)*(bottom-top);
    for(let i=0;i<=4;i++){
        let v=lo+(hi-lo)*i/4;
        line(g,left,Y(v),right,Y(v),'#d6e3f6');
        text(g,v.toFixed(2),left-7,Y(v),'#556c8d','right');
        const a=Math.round(i*(values.length-1)/4);
        line(g,X(a),top,X(a),bottom,'#e6effa');
        text(g,(samples[a][0]/1024).toFixed(2)+(i===4?' T':''),X(a),bottom+17,'#516683',i===4?'right':'center');
    }
    g.beginPath();values.forEach((v,i)=>g.lineTo(X(i),Y(v)));
    g.strokeStyle='#205cda';g.lineWidth=2.4;g.stroke();
    g.lineTo(right,bottom);g.lineTo(left,bottom);g.closePath();
    const shade=g.createLinearGradient(0,top,0,bottom);
    shade.addColorStop(0,'#397bfc36');shade.addColorStop(1,'#397bfc04');g.fillStyle=shade;g.fill();
    const x=X(id),y=Y(values[id]);
    line(g,x,top,x,bottom,'#dca046',1.4);
    dot(g,x,y,10,'#ffbd461f');dot(g,x,y,6,'#dfa02c');dot(g,x,y,3,'#ffffff');
    const value=samples[id];
    el('value').textContent=(value[0]/1024).toFixed(5)+' T　/　'+value[metric].toFixed(5)+(metric===1?' L':' L/T');
    el('point').setAttribute('aria-valuetext',el('value').textContent);
    setRange('point',id);
    el('distance').setAttribute('aria-pressed',String(metric===1));
    el('velocity').setAttribute('aria-pressed',String(metric===2));
}
el('distance').onclick=()=>{metric=1;drawCurve();};
el('velocity').onclick=()=>{metric=2;drawCurve();};
el('minimum').onclick=()=>{
    const radii=samples.map(q=>q[1]);metric=1;
    el('point').value=radii.indexOf(Math.min(...radii));drawCurve();
};
el('point').oninput=drawCurve;
function sample(e){
    const area=el('curve').getBoundingClientRect();
    el('point').value=clamp(Math.round((e.clientX-area.left-42)/(area.width-61)*(samples.length-1)),0,samples.length-1);
    drawCurve();
}
el('curve').onpointerdown=e=>{e.target.setPointerCapture(e.pointerId);sample(e);};
el('curve').onpointermove=e=>{if(e.pointerType==='mouse'||e.buttons)sample(e);};
function showShot(i){
    const current=shots[i];
    el('shot').src=current.src;el('shot').alt=current.name+'。'+current.caption;
    el('shot').width=current.width;el('shot').height=current.height;
    el('caption').replaceChildren();
    const title=document.createElement('strong');title.textContent=current.name+'　';
    el('caption').append(title,current.caption+'　'+current.width+' × '+current.height);
    document.querySelectorAll('#chooser button').forEach((btn,j)=>btn.setAttribute('aria-pressed',String(i===j)));
    el('zoomTitle').textContent=current.name;
    el('original').src=current.src;el('original').alt=current.name;
}
shots.forEach((s,i)=>{
    const b=document.createElement("button");b.textContent=s.name;b.onclick=()=>showShot(i);el("chooser").append(b);
});
el('enlarge').onclick=()=>el('zoom').showModal();
el('close').onclick=()=>el('zoom').close();
el('zoom').onclick=e=>{if(e.target===el('zoom'))el('zoom').close();};
function child(parent,name,content,style){
    const element=document.createElement(name);
    if(style)element.className=style;
    if(content!==null)element.textContent=content;
    parent.append(element);return element;
}
for(const [heading,value,note] of data.stats){
    const s=child(el('stats'),'div',null,'stat panel');
    child(s,'span',heading);child(s,'strong',value);child(s,'small',note);
}
for(const [index,section] of data.details.entries()){
    const pane=child(el('details'),'details',null);
    child(pane,'summary',section.title);pane.open=index===0;
    for(const p of section.intro||[])child(pane,'p',p);
    if(section.rows?.length){
        const scroll=child(pane,'div',null,'scroll');
        const table=child(scroll,'table',null);
        const tr=child(child(table,'thead',null),'tr',null);
        for(const col of section.cols)child(tr,'th',col).scope='col';
        const body=child(table,'tbody',null);
        for(const row of section.rows){
            const r=child(body,'tr',null);
            for(const cell of row)child(r,'td',cell);
        }
    }
    if(section.note)child(pane,'p',section.note);
}
show(400);showShot(0);drawCurve();
window.addEventListener('resize',()=>{drawUniverse(step());drawCurve();});
