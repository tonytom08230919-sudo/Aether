<section id="accept" hidden>
<style>
#accept{--tint:#bdd2e8}#accept .dual{display:grid;grid-template-columns:minmax(0,1fr) minmax(0,1.25fr);gap:18px;align-items:stretch}
#accept .hero4{display:grid;gap:clamp(22px,3.6vw,60px);grid-template-columns:.83fr 1.72fr;align-items:center;padding:6px 0 26px}
#accept .hero4>*{min-width:0}#accept h1{font-size:clamp(30px,3vw,47px);line-height:1.26;letter-spacing:.016em}
#accept .hero4 h1+div{font:15px var(--mono);margin:12px 0 25px;letter-spacing:.06em;color:#84b1d1}
#accept .lede{color:var(--tint);font-size:16px;line-height:1.9;max-width:35em}
#accept .front-actions{display:flex;flex-wrap:wrap;gap:10px;margin-block:20px 24px}#accept .front-actions button{padding:10px 18px;font-size:15px}
#accept .statuses{display:flex;gap:7px 16px;flex-wrap:wrap;font-size:13px}#accept .statuses span{display:flex;align-items:center;gap:8px}#accept .statuses span::before{width:6px;height:6px;content:"";background:currentColor;border-radius:50%}
#accept .gallery{margin:0;min-width:0}#accept .glass{display:block;position:relative;cursor:zoom-in;padding:0;width:100%;border:1px solid #354960;border-radius:14px;overflow:hidden;background:#07101e}
#accept .glass img{width:100%;aspect-ratio:1.704;object-fit:contain;display:block}
#accept .glass span{position:absolute;top:10px;right:10px;font-size:12px;padding:5px 12px;border-radius:30px;background:#081120bd;border:1px solid #376087;color:var(--text);opacity:0;transition:opacity .18s}#accept .glass:is(:hover,:focus-visible) span{opacity:1}
#accept .rail{display:flex;align-items:center;gap:9px;margin:12px 0 7px}#accept .rail select{min-width:0;flex:1;padding:7px 10px;font-size:14px;text-overflow:ellipsis}
#accept .rail button, #lightbox button{padding:7px 14px;min-width:40px;font-size:14px}#accept .rail .num{color:var(--mint);font-size:13px}
#accept figcaption{min-height:3.25em;color:#b4c9df;font-size:14px;line-height:1.7}
#lightbox{padding:12px;border:1px solid #385476;border-radius:16px;background:#091524;width:min(calc(100vw - 34px),1820px);max-width:none;max-height:96dvh;color:var(--text)}
#lightbox::backdrop{background:#030810eb;backdrop-filter:blur(7px)}#lightbox .spread{margin:4px 4px 10px;flex-wrap:wrap}#lightbox .wide{max-height:75dvh;overflow:auto;border-radius:9px;background:#050b15}
#lightbox img{display:block;width:100%;max-height:75dvh;object-fit:contain;cursor:zoom-in;margin:auto}#lightbox .wide.full img{width:auto;max-height:none;max-width:none;cursor:zoom-out}#lightbox p{font-size:14px;margin:10px 5px 2px;color:var(--tint)}
#accept .totals{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:18px;border:1px solid var(--line);border-width:1px 0;padding:22px 0 23px}
#accept .totals div{border-right:1px solid var(--line);padding-inline:15px}#accept .totals div:last-child{border:0}#accept .totals b{display:block;font:500 clamp(26px,2.4vw,36px)/1.3 var(--mono);color:var(--mint)}
#accept .totals small{font-size:14px}#accept .stage-head{margin:36px 0 18px}#accept .stage-head h2{font-size:clamp(22px,2.1vw,30px)}
#accept .gate{border-top:2px solid var(--mint);display:flex;flex-direction:column;align-items:flex-start}#accept .gate:nth-child(2){border-color:var(--gold)}#accept .gate:nth-child(3){border-color:var(--blue)}
#accept .gate p{margin-bottom:20px}#accept .gate button{margin-top:auto}#accept .story p{color:var(--tint)}#accept .story .hint{color:var(--dim)}
#accept .perf-ctrl{display:flex;align-items:center;gap:8px 12px;flex-wrap:wrap}#accept .perf-ctrl select{min-width:153px;padding:8px 13px;flex:1;max-width:260px}
#accept .traceHead{flex-wrap:wrap;gap:6px 16px}#accept .traceHead .num{font-size:15px}#accept .frame-trace{height:248px;margin:15px 0 6px;cursor:crosshair}
#accept .frame-tag{display:grid;grid-template-columns:1fr auto;gap:11px;align-items:center;background:#0b1526;border-radius:11px;border:1px solid var(--line);padding:9px 16px}
#accept .frame-tag output{display:flex;align-items:center;gap:8px 18px;flex-wrap:wrap;font:14px var(--mono);color:#c0d8ec}
#accept .frame-tag input{margin:0}#accept .frame-tag button{font-size:14px;min-height:38px;padding:5px 13px}
#accept .frame-tag button:disabled{opacity:.46}#accept .frame-tag .actions{gap:8px;justify-content:flex-end}
#accept .profile-table tr.marked{background:#15333d}#accept .profile-table button{padding:5px 10px;font-size:13px}
#accept .ui-table td:first-child{white-space:normal;min-width:155px}#accept .ui-table td{padding:9px 12px;font-size:14px}
#accept .sha{overflow-wrap:anywhere;font:12px/1.9 var(--mono);color:#92b2cc}#accept .steps{padding-left:21px;font-size:15px;color:var(--tint)}#accept .steps li{margin-top:12px}
#accept .neutral{padding:11px 15px;background:#101e31;border-left:2px solid var(--blue);border-radius:0 9px 9px 0}
@media(max-width:1150px){#accept .hero4{grid-template-columns:.9fr 1.4fr;gap:20px}#accept .hero4 h1+div{font-size:13px;margin:10px 0 14px}#accept .lede{font-size:15px;line-height:1.75}#accept .front-actions button{padding:8px 13px;font-size:14px}#accept .dual{grid-template-columns:1fr}#accept .totals div{padding-inline:6px}#accept .totals small{font-size:13px}#accept .frame-tag{grid-template-columns:1fr}#accept .frame-tag .actions{justify-content:start}}
@media(max-width:930px){#accept .hero4{grid-template-columns:1fr;padding-bottom:16px}#accept .lede{max-width:100%}#accept .statuses{margin-top:-6px}#accept .front-actions{margin:15px 0 19px}#accept .totals{gap:10px}#accept .hero4 h1{font-size:31px}#accept .hero4 h1+div{margin-bottom:12px}#accept .stage-head{margin:26px 0 14px}}
@media(max-width:620px){#accept .totals{grid-template-columns:1fr 1fr;gap:19px 12px}#accept .totals div:nth-child(2){border:0}#accept .frame-trace{height:190px}#accept .frame-tag{padding:10px}#accept .frame-tag .actions{flex-wrap:wrap}#accept .frame-tag button{flex:1;white-space:nowrap;padding-inline:6px;font-size:13px}#accept .traceHead .num{font-size:13px}#accept .rail{gap:6px}#accept .rail button{padding-inline:9px}#accept .rail select{font-size:13px}#accept .hero4 h1{font-size:27px}#lightbox{width:calc(100vw - 16px);border-radius:10px;padding:7px}#lightbox .actions{width:100%;gap:6px;flex-wrap:wrap}#lightbox button{padding:5px 10px;flex:1}#lightbox .wide,#lightbox img{max-height:61dvh}#lightbox p{font-size:13px}#accept .ui-table td{padding:7px 6px;font-size:13px}#accept .rail .num{font-size:11px}}
</style>
<div class="hero4">
<div>
<div class="overline">AETHER　/　第四阶段</div>
<h1>物理定律与经典实验</h1>
<div>0.4.0　·　发行验收</div>
<p class="lede">从一条轨道出发，比较不同的力。十组经典实验和三项定律练习，配有可拖动的轨迹、观测曲线与读数说明。</p>
<div class="front-actions"><button class="accent" id="explore">打开实验手册</button><button id="tryAssist">对照两次飞掠</button></div>
<div class="statuses"><span class="mint">Windows x64 已验证</span><span class="gold">Mac 实机待验</span></div>
</div>
<figure class="gallery" aria-label="Windows 发行版实测截图">
<button class="glass" id="inspectShot" title="点开图片并用左右方向键浏览" aria-label="放大当前应用截图"><img id="shot" alt=""><span>查看大图 ↗</span></button>
<div class="rail"><span class="num" id="counter"></span><select aria-label="选择应用截图" id="shotList"></select><button id="previousShot" aria-label="上一张">←</button><button id="nextShot" aria-label="下一张">→</button></div>
<figcaption id="caption" aria-live="polite"></figcaption></figure></div>
<dialog id="lightbox" aria-labelledby="photoTitle"><div class="spread"><strong id="photoTitle"></strong><div class="actions"><button id="prevPhoto" aria-label="上一张">←</button><button id="nextPhoto" aria-label="下一张">→</button><button id="actualSize">原图</button><button id="closePhoto">关闭</button></div></div><div class="wide" id="wide"><img id="bigShot" alt=""></div><p id="photoCaption"></p></dialog>
<div class="totals" id="totals"></div>
<div class="stage-head"><div class="overline">01　/　对照试验</div><h2>从公式、手绘到阻力</h2></div>
<div class="three story">
<article class="gate inner panel"><h3>公式能复现牛顿力吗？</h3><p id="newtonBrief"></p><button class="button-small" id="readNewton">对照两条轨道 →</button></article>
<article class="gate inner panel"><h3>笔画与实际受力一致吗？</h3><p id="drawBrief"></p><button class="button-small" id="paintK">画一条力曲线 →</button></article>
<article class="gate inner panel"><h3>减少的机械能去了哪里？</h3><p id="workBrief"></p><button class="button-small" id="readBudget">对照能量收支 →</button></article>
</div>
<article class="panel inner gap story">
<div class="spread" style="flex-wrap:wrap"><h3>用独立算法检查轨道</h3><button class="button-small" id="readProof">查看各组误差 →</button></div>
<p id="csvReview"></p><p id="brushSummary"></p><p class="hint">课堂手册使用保存的原始读数，轨迹坐标只为绘图取九位小数。独立参考解使用高阶自适应 DOP853，公式一致性对照则使用同一套固定步长算法。</p>
</article>
<div class="stage-head"><div class="overline">02　/　窗口测试</div><h2>在发行程序里完成实验</h2></div>
<div class="dual">
<article class="panel inner story"><h3>逐项回归</h3><p class="hint" id="uiIntro"></p><div class="table"><table class="ui-table"><thead><tr><th>操作</th><th>运行</th><th>检查</th></tr></thead><tbody id="uiRows"></tbody></table></div></article>
<article class="panel inner story"><h3>重做一次定律实验</h3>
<ol class="steps"><li>完整解压 Windows 包，运行 Aether.exe，按 F2 选「定律入门 → 打开线性阻力」。保留第一档，点击「进入定律练习」。</li><li>点「设置 B 组定律」。输入 γ = 0.06。按 F1 看含义，也可以使用「填入示例」。应用后播放，观察至 4 T。</li><li>看观测曲线或按 I 打开「功与守恒」。按 Ctrl S 保存，退出重开，核对读数和累计耗散。结果页按 F1 可查看三项定义并试答问题。</li></ol>
<p class="neutral">随附的「定律对照 · 四组同初态」已运行至 4 T。A 为标准牛顿引力，B 为公式，C 为手绘，D 为阻力。四组示例里的阻力在 D 组。</p>
<div class="rule"></div><h3>媒体导出</h3><p>64 秒演示取自应用的 1920 × 1080 渲染纹理，共 1,920 帧，无声 H.264。另验证 3840 × 2160 静帧、1080 × 1920 竖屏视频和源实验状态。三份媒体均完成解码检查。</p>
<p class="hint">自动验证调用实际按钮、输入与按键处理，在独立目录中保存结果，窗口放在屏幕外。课堂截图右下角的 FPS 包含图像采集和写盘的影响。性能测量单独进行。鼠标手感、不同输入法和新手的上手体验仍需人工试用。</p></article>
</div>
<div class="stage-head"><div class="overline">03　/　逐帧记录</div><h2>四组同步推进的帧间隔</h2></div>
<article class="panel inner story">
<div class="spread traceHead"><div class="perf-ctrl"><select aria-label="选择性能测量" id="traceSelect"></select><span class="hint">横轴为经过时间 s，纵轴为帧间隔 ms</span></div><span class="num mint" id="traceNumbers"></span></div>
<canvas class="frame-trace selectable" id="tracePlot" aria-label="主循环帧间隔，方向键逐帧移动" tabindex="0"></canvas>
<div class="frame-tag"><output id="frameRead"></output><div class="actions"><button id="beforeLong">上次超限</button><button id="peak">最长帧</button><button id="afterLong">下次超限</button></div><input type="range" aria-label="逐帧读数" id="frameSlider" min="0" step="1" style="grid-column:1/-1"></div>
<p class="hint" id="pauseRead"></p>
<p class="hint" id="timing"></p><div class="table gap"><table class="profile-table"><thead><tr><th>测量</th><th>帧数</th><th>中位 ms</th><th>P95 ms</th><th>P99 ms</th><th>最长 ms</th><th>超 16.7 ms</th><th>推进 T/s</th></tr></thead><tbody id="perfRows"></tbody></table></div>
<p id="machine"></p><p class="hint" id="traceNote"></p>
</article>
<div class="stage-head"><div class="overline">04　/　独立复算</div><h2>从初态重算到终点</h2></div>
<article class="panel inner story"><h3>五组完整区间</h3><p id="detailIntro"></p><div class="table gap"><table><thead><tr><th>导出</th><th>段</th><th>观测行</th><th>近心事件</th><th>功与耗散行</th><th>半步长复核</th><th>最大位置分量差 / L</th></tr></thead><tbody id="intervalRows"></tbody></table></div>
<p class="hint" id="badData"></p></article>
<div class="dual gap">
<article class="panel inner story"><h3>四组百周期</h3><p>只改变引力指数 p。以第 0 次近心为起点，在第 100 次近心时累计角度。各组到达同一事件序号的时间可能不同。</p>
<div class="table"><table><thead><tr><th>p</th><th>发行版 / °</th><th>参考解 / °</th><th>绝对差 / °</th></tr></thead><tbody id="angles"></tbody></table></div><p id="angleNote" class="hint"></p></article>
<article class="panel inner story"><h3>平台与续算</h3><p>Windows x64 发行程序完成 20 组同档续算、5 组双时间线检查、8 组定律样本重算与继续运行。重新生成的四份工程与发行文件逐字节一致。</p>
<p id="macNote"></p><p id="macIssue" class="hint"></p><div class="rule"></div><small>两端共用的物理库　/　SHA-256</small><div id="library" class="sha"></div></article>
</div>
</section>
<script>
"use strict";
window.initReview=function(){
    const R=REPORT, checks=R.checks, L=DATA.law;
    const nav=document.querySelector("nav");
    nav.prepend(nav.querySelector('[data-page="accept"]'));
    const count=n=>n.toLocaleString("en-US");
    const sum=(rows,field)=>rows.reduce((s,r)=>s+r[field],0);
    const main=R.traces.filter(r=>r.kind==="main"), mainRows=main.map(t=>t.info);
    const slate=[[R.tests,"物理与工程检查"],[R.assertions,"界面流程检查点"],[DATA.summary.readings,"独立核对的读数"],[sum(mainRows,"frames"),"三轮计时帧间隔"]];
    $("totals").innerHTML=slate.map(([n,label])=>`<div><b>${count(n)}</b><small>${label}</small></div>`).join("");
    $("explore").onclick=()=>choose("ellipse");
    $("tryAssist").onclick=()=>{
        choose("slingshot",1,2);current=512;$("compare").checked=true;refresh();$("other").value="0";update();
    };
    $("readProof").onclick=()=>openPage("proof");
    $("readNewton").onclick=()=>choose("formula");
    $("readBudget").onclick=()=>{choose("damping",0,2);current=512;update();};
    $("paintK").onclick=()=>openPage("force");
    set("newtonBrief",`A 组取 p = 2，B 组取 p = 0 并乘 (r0/r)²。积分到第 100 次近心，两组中第二颗天体逐步最大位置差 ${fmt(L.dr)} L，最大速度差 ${fmt(L.dv)} L/T。`);
    set("drawBrief",`两种窗口尺寸下，独立计算都核对了 129 个手绘节点与 128 个中点。乘子最大差 ${fmt(R.tables.maxK)}。排除 r = 0 的奇点，力的最大相对差为 ${fmt(R.tables.maxRelativeForce)}。`);
    set("workBrief",`在四组定律样本中，给 D 组加 γ = 0.06 /T 的阻力。4 T 后机械能减少 ${fmt(-L.end.Change,8)}，耗散 ${fmt(L.end.Dissipated,8)}，收支残差 ${fmt(L.end.Residual)} ML²/T²。`);
    set("csvReview",`14 张实验卡各设三档参数、两种运动维度。84 次运行共 ${count(DATA.summary.groups)} 组独立积分，核对 ${count(DATA.summary.checks)} 个状态检查点。另从窗口导出 ${count(R.tables.rows)} 行课堂记录，与同参数的原始采样比较，三个读数逐项绝对差最大为 ${fmt(R.tables.maxDifference)}（各取其原单位）。`);
    const brush720=R.brushes.trials["brush-720"];
    set("brushSummary",`手绘练习另按真实笔画复算。在 1280 × 720 的窗口中，指针坐标换算使端点乘子与理想折线相差 ${fmt(brush720.maxDeviationFromIdeal)}，精确输入的中点仍为 0.65。按存档中的节点用相对坐标重新积分，三种窗口共核对 ${count(R.brushes.samples)} 个时刻，读数的最大绝对差约 ${fmt(R.brushes.maxAbsolute)}。`);
    set("uiIntro",`${Object.keys(R.ui).length} 次图形流程共 ${count(R.assertions)} 项检查。另从交付的 ZIP 解压后执行 ${Object.keys(R.archives.ui).length} 次流程、${count(sum(Object.values(R.archives.ui),"count"))} 项检查。源码包离线重建后通过 ${R.archives.core} 项检查。`);
    $("uiRows").innerHTML=R.groups.map(g=>`<tr><td>${g.name}</td><td>${g.runs.length}</td><td>${g.count}</td></tr>`).join("");
    const frames=mainRows[0];
    set("machine",`${frames.gpu} · 驱动 ${R.driver} · Forward+ / Vulkan。四组二体，高画质，画布与渲染纹理为 2560 × 1440，步长 1/1024 T，限 120 帧。每轮预热后连续测量 60 秒，同时切换视角、缩放和主组。`);
    const slow=sum(mainRows,"over"), longPeak=Math.max(...mainRows.map(r=>r.max));
    set("traceNote",`三轮合计 ${count(sum(mainRows,"frames"))} 个主循环回调间隔，${slow} 个超过 16.7 ms。最长 ${longPeak.toFixed(3)} ms。各段帧间隔换算为时钟计数后，加总与同段首尾计数差一致。这是屏幕外窗口实测，桌面报告像素为 ${frames.display}，无法据此判断显示器呈现或串流延迟。实测渲染尺寸见上方配置。另在 185,000 步历史后测量分屏、相图和位置差。`+
        (R.first>1?`第 ${R.first} 至 ${R.first+2} 轮为第一组连续、同条件的有效测量。较早记录保留在表内。点击标有「参考」的行可查看未计入的原因。`:"")+
        (R.profiles.length>1?`此前 ${R.profiles.length-1} 次长历史测量的显示条件有变化，原记录收在复核包。`:""));
    const series=checks.intervals;
    set("detailIntro",`独立 Python 程序读取导出的初态和定律，核对 ${count(sum(series,"observations"))} 行观测、${sum(series,"periapses")} 次近心事件、${count(sum(series,"work_rows"))} 行功与耗散记录和 ${sum(series,"half_step_checks")} 组半步长终点。`);
    $("intervalRows").innerHTML=series.map(r=>`<tr><td>${r.name}</td><td>${r.segments}</td><td>${count(r.observations)}</td><td>${r.periapses}</td><td>${count(r.work_rows)}</td><td>${r.half_step_checks}</td><td>${fmt(r.worstPosition,5)}</td></tr>`).join("");
    set("badData",`复算拒绝了 ${checks.negative} 类损坏或相互矛盾的区间数据。双时间线另用 ${checks.badContacts} 类异常做检查，并核对第 647 步的合并事件。树近似和实体碰撞区间未纳入通用复算器。`);
    $("angles").innerHTML=checks.angles.map(([p,a,b,delta])=>`<tr><td>${p}</td><td>${a.toFixed(6)}</td><td>${b.toFixed(6)}</td><td>${delta.toFixed(6)}</td></tr>`).join("");
    set("angleNote",`步长 1/1024 T。四组误差均低于本例阈值 ${checks.tolerance.toFixed(6)}°。进动角按近心事件连续累计，可大于 360°。`);
    set("macNote",`Apple Silicon 测试包已检查 ${R.mac.arm64BinariesChecked} 个 arm64 二进制文件、${R.mac.resourceHashes} 项资源摘要与共享物理库。包采用临时签名，未经公证。Mac 上的启动、输入、续算和性能实测均保留待验。`);
    $("macIssue").hidden=!R.mac.timer;
    if(R.mac.timer)set("macIssue","macOS 导出完成后，Godot 编辑器退出时记录了热重载计时器错误。导出进程正常退出，复核包保留了对应日志节选。");
    set("library",R.mac.sharedCoreSha256);
    let selected=0,optgroup=null;
    for(const [i,p] of R.photos.entries()){
        if(!optgroup||optgroup.label!==p.group){
            optgroup=document.createElement("optgroup");optgroup.label=p.group;$("shotList").append(optgroup);
        }
        optgroup.append(new Option(p.title,i));
    }
    const light=$("lightbox");
    function zoom(full){
        $("wide").classList.toggle("full",full);set("actualSize",full?"适应":"原图");
        $("wide").scrollTo(0,0);
    }
    function slide(index){
        selected=(index+R.photos.length)%R.photos.length;
        const p=R.photos[selected],label=`${String(selected+1).padStart(2,"0")} / ${R.photos.length}`;
        $("shotList").value=selected;
        $("shot").src="data:image/png;base64,"+p.data;$("shot").alt=p.title;
        set("caption",p.detail);set("counter",label);
        if(light.open){
            zoom(false);$("bigShot").src=$("shot").src;$("bigShot").alt=p.title;
            set("photoTitle",`${label}　${p.title}`);set("photoCaption",p.detail);
        }
    }
    $("previousShot").onclick=$("prevPhoto").onclick=()=>slide(selected-1);
    $("nextShot").onclick=$("nextPhoto").onclick=()=>slide(selected+1);
    $("shotList").onchange=e=>slide(+e.target.value);
    $("inspectShot").onclick=()=>{light.showModal();slide(selected);};
    $("actualSize").onclick=$("bigShot").onclick=()=>zoom(!$("wide").classList.contains("full"));
    $("closePhoto").onclick=()=>light.close();
    light.onclose=()=>{$("bigShot").removeAttribute("src");};
    light.onkeydown=e=>{
        if(e.key==="ArrowRight"||e.key==="ArrowLeft"){e.preventDefault();slide(selected+(e.key==="ArrowRight"?1:-1));}
    };
    slide(0);
    const seriesList=R.traces.map(item=>{
        let current=0;
        const data=item.values.map(ms=>[current+=ms*.001,ms]);
        const late=[];
        for(const [i,v] of data.entries())if(v[1]>16.7)late.push(i);
        return {...item,data,late,peak:item.values.indexOf(item.info.max)};
    });
    let sel=0,point=0;
    for(const [n,item] of seriesList.entries()){
        const info=item.info,title=item.label+(item.kind==="earlier"?" · 参考":"");
        $("traceSelect").append(new Option(title,n));
        const row=document.createElement("tr");
        row.innerHTML=`<td></td><td>${count(info.frames)}</td><td>${info.median.toFixed(4)}</td><td>${info.p95.toFixed(4)}</td><td>${info.p99.toFixed(4)}</td><td>${info.max.toFixed(3)}</td><td>${info.over}</td><td>${info.actual.toFixed(6)}</td>`;
        button(row.children[0],title,()=>mode(n));$("perfRows").append(row);
    }
    function position(at){
        const line=seriesList[sel];
        point=clamp(Math.round(at),0,line.values.length-1);
        $("frameSlider").value=point;const [t,ms]=line.data[point];
        $("frameRead").innerHTML=`<span>第 ${count(point+1)} 帧</span><span>${t.toFixed(4)} s</span><span class="${ms>16.7?"gold":"mint"}">${ms.toFixed(4)} ms</span>`;
        const pause=line.info.pauses.find(v=>v.frame===point+1);
        set("pauseRead",pause?`本间隔中 .NET 累计暂停时间增加了 ${pause.milliseconds.toFixed(3)} ms。两者发生在相近时间，不能据此确定全部耗时的原因。`:"本间隔未记录到 .NET 垃圾回收暂停。");
        $("beforeLong").disabled=$("afterLong").disabled=line.late.length===0;
        if(page!=="accept")return;
        const ymax=Math.ceil(Math.max(19,line.info.max*1.09)/4)*4;
        const last=line.data.at(-1)[0];
        canvasPlot("tracePlot",[{data:line.data,color:mint,width:1.1},{data:[[0,16.7],[last,16.7]],color:gold,width:1.4,dash:[5,4]}],
            0,last,0,ymax,[t,ms]);
    }
    function mode(n){
        sel=n;const line=seriesList[sel],r=line.info;
        $("frameSlider").max=line.values.length-1;
        $("traceSelect").value=sel;
        set("traceNumbers",`P95　${r.p95.toFixed(4)} ms　·　${r.actual.toFixed(5)} T/s`);
        const context=line.kind==="earlier"
            ?(r.initialDisplay!==r.display?`桌面尺寸从 ${r.initialDisplay} 变为 ${r.display}。本轮保留供复查，不计入连续三轮。`:
              "本次记录位于首组三轮同条件测量之前，仅供复查。")
            :line.kind==="history"?`长历史测量时桌面尺寸为 ${R.display}。`:"";
        set("timing",context+`本段 ${r.seconds.toFixed(2)} 秒，${count(r.frames)} 帧，${r.over} 帧超过 16.7 ms。金色虚线是 16.7 ms 参考线。目标为 P95 不超过 16.7 ms，模拟推进速度在 1.5 T/s 的 ±1% 内。拖动或使用方向键逐帧读取。`);
        all("#perfRows tr").forEach((tr,i)=>{tr.classList.toggle("marked",sel===i);tr.querySelector("button").setAttribute("aria-pressed",sel===i);});
        position(line.peak);
    }
    function seekTime(t){
        const values=seriesList[sel].data;
        let a=0,b=values.length-1;
        while(a<b){
            const mid=(a+b)>>1;
            if(values[mid][0]<t)a=mid+1;else b=mid;
        }
        position(a>0&&Math.abs(values[a-1][0]-t)<Math.abs(values[a][0]-t)?a-1:a);
    }
    $("beforeLong").onclick=()=>{const times=seriesList[sel].late;position([...times].reverse().find(i=>i<point)??times.at(-1));};
    $("afterLong").onclick=()=>{const times=seriesList[sel].late;position(times.find(i=>i>point)??times[0]);};
    $("peak").onclick=()=>position(seriesList[sel].peak);
    $("traceSelect").onchange=e=>mode(+e.target.value);
    $("frameSlider").oninput=e=>position(+e.target.value);
    $("tracePlot").onkeydown=e=>{
        if(e.key==="ArrowRight"||e.key==="ArrowLeft"){
            e.preventDefault();position(point+(e.key==="ArrowRight"?1:-1));
        }
    };
    drag("tracePlot",seekTime,seekTime);
    window.paintReview=()=>position(point);
    mode(R.first-1);
};
</script>
