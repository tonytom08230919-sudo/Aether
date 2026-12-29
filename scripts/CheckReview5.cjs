// Run the release report from file:// in an offline, isolated browser context.
// Measurements are checked against the included raw evidence, not screenshots.
const {chromium}=require("playwright");
const fs=require("node:fs"),path=require("node:path"),assert=require("node:assert/strict");
const {pathToFileURL}=require("node:url"),{createHash}=require("node:crypto");
const file=path.resolve(process.env.AETHER_HTML||"dist/Aether-v050-验收报告.html");
const folder=process.env.AETHER_QA||"stage5-report";
assert.match(folder,/^stage5-[a-zA-Z0-9_-]+$/);
const out=path.resolve("artifacts/evidence",folder);
const sha256=createHash("sha256").update(fs.readFileSync(file)).digest("hex");
const device=process.env.AETHER_DEVICE;
const deviceFile=device?fs.readFileSync(device):null;
const deviceSha=deviceFile&&createHash("sha256").update(deviceFile).digest("hex");
fs.mkdirSync(out,{recursive:true});
const ref=id=>'[data-key="'+id+'"]';

async function check(browser,width,height){
 const page=await browser.newPage({viewport:{width,height},offline:true,reducedMotion:"reduce",locale:"zh-CN"});
 const errors=[],plates=new Set(),shots=new Set(),tabs=[];
 page.setDefaultTimeout(8000);
 page.on("pageerror",err=>errors.push(String(err)));
 page.on("console",m=>{if(m.type()==="error")errors.push(m.text())});
 page.on("request",r=>{if(!/^(file|data):/.test(r.url()))errors.push("external request "+r.url())});
 const loc=s=>page.locator(s), click=s=>loc(s).click(), get=s=>loc(s).innerText();
 const press=async (id,key)=>click("#"+id+" "+ref(key));
 const num=s=>Number(s.replaceAll(",",""));
 const input=async(id,value)=>loc("#"+id).evaluate((el,n)=>{
  el.value=String(n);el.dispatchEvent(new Event("input",{bubbles:true}));
 },value);
 const screen=async(name,top=true)=>{
  if(top)await page.evaluate(()=>scrollTo(0,0));
  await page.screenshot({path:path.join(out,width+"-"+name+".png"),animations:"disabled"});
 };
 const stable=async()=>{
  const state=await page.evaluate(()=>{
   const doc=document.documentElement;
   const active=document.querySelector("main>section:not([hidden])");
   const text=active.innerText;
   const over=Array.from(active.querySelectorAll("button,select,input,canvas,img,h1,h2,summary")).filter(node=>{
    if(!node.getClientRects().length||node.closest(".tablebox"))return false;
    const b=node.getBoundingClientRect();
    return b.right>doc.clientWidth+1||b.left< -1;
   }).map(node=>node.id||node.outerHTML.slice(0,34));
   // A stable scrollbar gutter can shrink the scrollable area below the viewport.
   return [Math.max(0,doc.scrollWidth-doc.clientWidth),text.match(/\b(?:NaN|undefined|Infinity|null)\b/g),over];
  });
  assert.deepEqual(state,[0,null,[]],"layout "+width+" "+JSON.stringify(state));
  assert.deepEqual(errors,[]);
 };
 async function tab(key){
  await click('nav a[href="#'+key+'"]');
  await loc("main>section#"+key+":not([hidden])").waitFor();
  assert.equal(await loc("nav a[aria-current]").getAttribute("href"),"#"+key);
  assert.equal(await loc('main>section:not([hidden])').count(),1);
  await page.evaluate(()=>scrollTo(0,0));
  if(!tabs.includes(key))tabs.push(key);
  await stable();
 }
 async function decode(sel){
  const [w,h,visible]=await loc(sel).evaluate(async img=>{
   await img.decode();
   const b=img.getBoundingClientRect();
   return [img.naturalWidth,img.naturalHeight,b.width>0&&b.height>0];
  });
  assert.ok(w>0&&h>0&&visible,"missing "+sel);return [w,h];
 }
 async function ink(id){
  const colored=await loc("#"+id).evaluate(c=>{
   const px=c.getContext("2d").getImageData(0,0,c.width,c.height).data;
   let n=0;for(let i=3;i<px.length;i+=4)if(px[i]>80)n++;
   return n;
  });
  assert.ok(colored>225,id+" canvas blank");
 }
 async function enlarge(button){
  await click(button);await loc("dialog[open]").waitFor();
  await decode("#lightImage");
  const title=await get("#lightTitle");
  await click("#ratio");assert.equal(await get("#ratio"),"适应窗口");
  await page.keyboard.press("ArrowRight");await decode("#lightImage");
  assert.notEqual(title,await get("#lightTitle"));
  await click("#lightLeft");assert.equal(title,await get("#lightTitle"));
  await page.keyboard.press("Escape");await loc("dialog").waitFor({state:"hidden"});
 }
 try{
  await page.goto(pathToFileURL(file).href,{waitUntil:"load"});
  await page.evaluate(()=>document.fonts.ready);
  assert.deepEqual(errors,[]);
  const evidence=await page.evaluate(()=>{
   const data=JSON.parse(document.querySelector("#evidence").textContent);
   return {
    art:data.art.map(a=>a.meta.Title),cases:Object.keys(data.ui).length, count:data.photos.length,archive:data.archives.ui,
    chapters:data.chapters.length,hit:data.challenge.attempts[1].stop,negative:data.challenge.negative.length,
    revised:data.transfer.narrow.step,
    rows:data.timings.map(t=>t.systems.concat(t.art).map(r=>[r.experiment,r.frames,r.max,r.steps])),
    systems:data.timings[0].systems.length,artTrials:data.timings[0].art.length,angles:data.angles.groups.length,
    assertionCount:Object.values(data.ui).reduce((a,b)=>a+b,0),sample:data.localRetest||null
   };
  });
  assert.deepEqual([evidence.art.length,evidence.cases,evidence.chapters,evidence.negative,evidence.count],[6,42,20,8,67]);
  assert.equal(evidence.rows.length,3);
  await tab("album");await decode("#plate");await screen("album");
  await click("#settings summary");
  for(const [key,w,h] of [["large",3840,2160],["portrait",2160,3840],["panorama",5040,2160]]){
   await press("artFormats",key);
   for(let i=0;i<6;i++){
    await press("artRail",i);
    const [pw,ph]=await decode("#plate");
    assert.ok(Math.abs(pw/ph-w/h)<.006,"incorrect aspect");
    assert.equal(await get("#artTitle"),evidence.art[i]);
    assert.ok((await get("#artMeta")).includes(w+" × "+h));
    const sha=(await get("#plateHash")).match(/[a-f0-9]{64}$/);
    assert.ok(sha);plates.add(sha[0]);
   }
   await stable();
   if(key==="portrait")await screen("phone-art");
  }
  assert.equal(plates.size,18);
  await click("#settings summary");await press("artFormats","large");
  await page.keyboard.press("ArrowRight");assert.equal(await get("#artTitle"),evidence.art[0]);
  await enlarge("#plateOpen");
  await click("#album .block:last-child details summary");
  assert.equal(await loc("#filmIndex>div").count(),20);
  await click('[data-shot="art/06-framing"]');
  await loc("#audit:not([hidden])").waitFor();
  assert.match(await get("#shotDesc"),/相机/);
  await tab("physics");
  await ink("growth");await screen("physics");
  await click("#memberPanel summary");
  await page.waitForFunction(()=>document.querySelector("#memberTitle").textContent.length>0);
  await loc("#memberPanel").evaluate(node=>node.scrollIntoView({block:"start"}));
  await screen("members",false);
  for(let i=0;i<evidence.angles;i++){
   await press("clusterSelect",i);
   assert.equal(await loc("#angleCost tbody tr").count(),7);
   assert.match(await get("#angleCost tbody tr:last-child"),/逐对/);
   const variants=new Set();
   for(let k=0;k<6;k++){
    await click('[data-angle="'+k+'"]');
    assert.equal(await loc("#angleCost button[aria-pressed=true]").count(),1);
    assert.match(await get("#costAdvice"),/逐对/);
    variants.add(await get("#thetaKey"));
   }
   assert.equal(variants.size,6);
   assert.equal(await loc("#starAngles tbody tr").count(),6);
   await ink("starfield");await click("#medianBody");
   const middle=await get("#memberTitle");
   await click("#worstBody");assert.notEqual(await get("#memberTitle"),middle);
   await input("memberIndex",7);assert.equal(await get("#memberTitle"),"天体 #7");
   if(await loc("#projection button").count()===3){
    await press("projection","xz");await press("projection","yz");await press("projection","xy");
   }
   await click("#starfield");assert.equal(await loc("#worstBody").getAttribute("aria-pressed"),"false");
   await click("#worstBody");
   await press("quantity","Speed");await input("epoch",0);
   await loc("#accuracyRef").selectOption("opening");
   assert.match(await get("#angleCost tbody tr:last-child td:nth-child(2)"),/^0\.000000%/);
   assert.match(await get("#errorStats"),/速度/);assert.notEqual(await get("#epochLabel"),"2 T");
   await input("epoch",5);await press("quantity","Position");
   await loc("#accuracyRef").selectOption("combined");
   await click('[data-angle="3"]');assert.equal(await get("#epochLabel"),"2 T");
   await stable();
  }
  await click("#memberPanel summary");
  await press("dimSelect",2);const planar=await get("#initialForces");
  await press("dimSelect",3);assert.notEqual(planar,await get("#initialForces"));
  for(const id of ["measureTable","invariants","scanTable","directCPU","shortTable"]){
   await loc("#"+id).locator("xpath=ancestor::details").locator("summary").click();
   await stable();
  }
  await input("rmsLimit",0);assert.match(await get("#decision"),/未达标/);
  await input("rmsLimit",.20);await input("p95Limit",1);
  assert.match(await get("#decision"),/0\.70/);
  assert.equal(await loc("#scanTable tbody tr").count(),6);
  assert.equal(await loc("#directCPU tbody tr").count(),6);
  assert.equal(await loc("#pairedSolvers tbody tr").count(),2);
  if(await loc("#changePanel").isVisible())assert.equal(await loc("#changeTable tbody tr").count(),6);
  assert.match(await get("#cpuChecks"),/452,032/);
  assert.ok((await get("#beltStats")).includes("60,000"));
  await click('[data-tier="belt-60000"]');
  await loc("#speed:not([hidden])").waitFor();
  assert.equal(await loc("#tier").inputValue(),"belt-60000");
  await tab("speed");await ink("timing");await screen("speed");
  for(const [i,rows] of evidence.rows.entries()){
   await press("runSelect",i);
   for(const [k,frames,max,steps] of rows){
    await loc("#tier").selectOption(k);
    assert.equal(await loc("#frameNumber").getAttribute("max"),String(frames));
    assert.equal(num(await loc("#speedStats .value").nth(3).evaluate(node=>node.firstChild.textContent)),steps);
    assert.ok((await get("#readFrame")).includes(max.toFixed(4)+" ms"));
   }
   await click("#largest");
   assert.ok((await get("#readFrame")).includes("步"));
   await input("frameNumber",1);assert.match(await get("#readFrame"),/第 1 帧/);
   await click("#slowest");await stable();
  }
  for(const [set,n] of [["systems",13],["art",6]]){
   await press("rateRows",set);
   assert.equal(await loc("#rateTable tbody tr").count(),n);
   await loc("#rateTable button").first().click();await ink("timing");
  }
  for(const id of ["outliers","legacyRates"]){
   await loc("#"+id).locator("xpath=ancestor::details").locator("summary").click();
  }
  assert.equal(await loc("#legacyRates tbody tr").count(),6);
  const upload=async(buffer,selector)=>{
   await loc("#deviceFile").setInputFiles({name:"device.json",mimeType:"application/json",buffer});
   await loc(selector).waitFor({state:"visible"});
   await stable();
  };
  const before=await get("#overview");
  let sampleScenes=0;
  if(evidence.sample){
   await click("#sampleDevice");await loc("#deviceComparison").waitFor();
   assert.match(await get("#deviceStatus"),/同一台 Windows 测试机/);
   assert.ok((await get("#deviceStatus")).includes(evidence.sample.tests.stress.surface.cores+" 个"));
   sampleScenes=await loc("#deviceScenes tbody tr").count();
   assert.equal(sampleScenes,19);
   const expected=[...evidence.sample.tests.stress.scenes,...evidence.sample.tests.artperf.scenes];
   const rows=await loc("#deviceScenes tbody tr").evaluateAll(r=>r.map(({cells})=>
    [cells[2].textContent,cells[6].textContent,cells[7].textContent==="达标"]));
   assert.deepEqual(rows,expected.map(r=>[r.p95Ms.toFixed(3),r.actual.toFixed(6),r.meetsTarget]));
   await click("#trialTimes summary");
   assert.equal(await loc("#deviceTimes tbody tr").count(),4);
   for(const [i,key] of ["Direct","Tree"].entries()){
    const raw=evidence.sample.benchmark[key];
    const cells=await loc("#deviceTimes tbody tr").nth(2*i+1).locator("td").allInnerTexts();
    assert.deepEqual(cells.slice(1),[...raw.Milliseconds,raw.Median].map(x=>x.toFixed(4)));
   }
   if(width<=390){
    await loc("#deviceScenes.wide.pin").waitFor();
    await loc("#deviceScenes").evaluate(async el=>{
     el.scrollIntoView({block:"start"});el.scrollLeft=el.scrollWidth;
     await new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(()=>requestAnimationFrame(resolve))));
    });
    const [left,right,moved]=await loc("#deviceScenes").evaluate(el=>{
     const row=el.querySelector("tbody tr"),b=el.getBoundingClientRect();
     return [row.cells[0].getBoundingClientRect().left-b.left,
       row.cells[row.cells.length-1].getBoundingClientRect().right-b.right,el.scrollLeft];
    });
    assert.ok(Math.abs(left)<1.1&&Math.abs(right)<1.1&&moved>0,"wide table edges");
    if(width===320){
     const goal=loc("#deviceScenes tbody tr").first().locator("td").nth(5);
     assert.equal(await goal.getAttribute("data-edge"),"…");
     assert.equal(await goal.textContent(),"0.16");
    }
    assert.equal(await loc("#deviceScenes td:last-child[data-edge]").count(),0);
    await screen("compare",false);
    await loc("#deviceScenes").evaluate(el=>el.scrollLeft=0);
    await page.waitForFunction(()=>!document.querySelector("#deviceScenes td:nth-child(2)[data-edge]"));
   }
   await stable();
   await click("#forgetDevice");assert.ok(await loc("#deviceComparison").isHidden());
   assert.equal(await loc("#deviceTimes tbody tr").count(),0);
   assert.equal(await get("#overview"),before);
  }else assert.ok(await loc("#sampleDevice").isHidden());
  await upload(Buffer.from("{"), "#deviceStatus.warn");
  assert.match(await get("#deviceStatus"),/无法读取/);
  await upload(Buffer.alloc(194*1024,32), "#deviceStatus.warn");
  assert.match(await get("#deviceStatus"),/太大/);
  let deviceScenes=0;
  if(deviceFile){
   const parsed=JSON.parse(deviceFile.toString("utf8").replace(/^\uFEFF/,""));
   const send=(obj,selector)=>upload(Buffer.from(JSON.stringify(obj)),selector);
   await send({...parsed,binary:"old"},"#deviceStatus.warn");
   assert.match(await get("#deviceStatus"),/版本不同/);
   const changedH=structuredClone(parsed);
   changedH.benchmark.H*=2;
   await send(changedH,"#deviceStatus.warn");
   assert.match(await get("#deviceStatus"),/步长/);
   const badGap=structuredClone(parsed);
   badGap.benchmark.Gap.SpeedMax=-1;
   await send(badGap,"#deviceStatus.warn");
   assert.match(await get("#deviceStatus"),/短程轨道/);
   await send({...parsed,includeFrames:false},"#deviceComparison");
   assert.equal(await loc("#deviceSolvers tbody tr").count(),2);
   assert.equal(await loc("#deviceAccuracy tbody tr").count(),2);
   for(const [i,field] of ["Position","Speed"].entries()){
    const cells=loc("#deviceAccuracy tbody tr").nth(i).locator("td");
    assert.equal(await cells.nth(2).innerText(),parsed.benchmark.Gap[field+"Rms"].toExponential(3));
    assert.equal(await cells.nth(4).innerText(),parsed.benchmark.Gap[field+"Max"].toExponential(3));
   }
   assert.match(await get("#deviceInterval"),/26 步/);
   assert.ok(await loc("#deviceScenes").isHidden());
   assert.match(await get("#deviceHint"),/只导入了/);
   assert.equal(await loc("#deviceSolvers tbody tr").first().locator("td").nth(2).innerText(),parsed.benchmark.Direct.Median.toFixed(4));
   if(parsed.includeFrames){
    const bad=structuredClone(parsed);
    bad.tests.stress.scenes[0].steps++;
    await send(bad,"#deviceStatus.warn");
    assert.match(await get("#deviceStatus"),/步数/);
    assert.ok(await loc("#deviceComparison").isHidden());
    const flag=structuredClone(parsed);
    flag.tests.artperf.scenes[0].meetsTarget=!flag.tests.artperf.scenes[0].meetsTarget;
    await send(flag,"#deviceStatus.warn");
    assert.match(await get("#deviceStatus"),/达标标记/);
    assert.ok(await loc("#deviceComparison").isHidden());
    await upload(deviceFile,"#deviceComparison");
    assert.match(await get("#deviceStatus"),/所选文件/);
    deviceScenes=await loc("#deviceScenes tbody tr").count();
    assert.equal(deviceScenes,19);
    const rows=[...parsed.tests.stress.scenes,...parsed.tests.artperf.scenes];
    assert.ok((await get("#deviceStatus")).includes(rows.filter(x=>x.meetsTarget).length+" / 19"));
    for(const [i,row] of rows.entries()){
     const cells=loc("#deviceScenes tbody tr").nth(i).locator("td");
     assert.equal(await cells.nth(2).innerText(),row.p95Ms.toFixed(3));
     assert.equal(await cells.nth(6).innerText(),row.actual.toFixed(6));
    }
   }
   await loc("#devicePanel").evaluate(node=>node.scrollIntoView({block:"start"}));
   await screen("device",false);
   await click("#solverHorizon");await loc("#physics:not([hidden])").waitFor();
   assert.equal(await get("#clusterSelect button[aria-pressed=true]"),"3D · 2,048");
   assert.equal(await loc("#accuracyRef").inputValue(),"opening");
   assert.equal(await get("#thetaKey"),"树近似 θ = 0.55");
   assert.equal(await get("#epochLabel"),"2 T");
   await tab("speed");assert.ok(await loc("#deviceComparison").isVisible());
  }
  await click("#forgetDevice");
  assert.ok(await loc("#deviceComparison").isHidden());
  assert.equal(await loc("#deviceSolvers tbody tr").count(),0);
  assert.equal(await loc("#deviceAccuracy tbody tr").count(),0);
  assert.equal(await loc("#deviceScenes tbody tr").count(),0);
  assert.equal(await get("#overview"),before);
  await stable();await tab("puzzle");await ink("path");
  const hit=Number(await loc("#trialStep").inputValue());
  assert.equal(hit,evidence.hit);assert.equal(hit,2217);
  assert.match(await get("#moveResult"),/本步首次/);
  await screen("puzzle");
  await click("#trialBack");assert.equal(await loc("#trialStep").inputValue(),"2216");
  assert.match(await get("#trialStats"),/0\.04032/);
  await press("trialView",true);await ink("path");
  await click("#trialEnd");assert.match(await get("#trialStats"),/0\.03905/);
  await press("targetSize",.02);
  const revised=Number(await loc("#trialStep").inputValue());
  assert.ok(revised>hit&&revised===evidence.revised);assert.match(await get("#trialStats"),/0\.02/);
  await input("trialStep",hit);assert.doesNotMatch(await get("#moveResult"),/本步首次/);
  await press("targetSize",.04);assert.equal(await loc("#trialStep").inputValue(),"2217");
  await click("#trialGate");assert.equal(await loc("#trialStep").inputValue(),"2176");
  await input("trialStep",100);assert.match(await get("#gate"),/尚未/);
  await click("#trialPlay");await page.waitForFunction(()=>+document.querySelector("#trialStep").value>120);
  await click("#trialPlay");assert.equal(await get("#trialPlay"),"播放");
  await input("launch",9100);assert.match(await get("#moveResult"),/没有进入/);
  assert.match(await get("#trialStats"),/0\.00000/);
  await click("#trialReset");assert.equal(await loc("#trialStep").inputValue(),"2217");
  await press("trialView",false);
  await loc("#puzzle details summary").click();
  assert.match(await get("#trialVerify"),/独立脚本/);
  await stable();
  await click('[data-shot="sharing/06-shelf"]');await loc("#audit:not([hidden])").waitFor();
  assert.equal(await loc("#shotGroup").inputValue(),"挑战与收藏");
  await tab("audit");await screen("audit");await decode("#picture");
  const groups=await loc("#shotGroup option").evaluateAll(options=>options.map(o=>o.value));
  for(const g of groups){
   await loc("#shotGroup").selectOption(g);
   const values=await loc("#shotChoice option").evaluateAll(opts=>opts.map(o=>o.value));
   for(const v of values){
    await loc("#shotChoice").selectOption(v);
    const [w,h]=await decode("#picture");
    assert.ok(w>=1000&&h>=660);
    assert.ok((await get("#shotDesc")).length);
    shots.add(v);
   }
   await stable();
  }
  assert.equal(shots.size,evidence.count);
  await click("#nextShot");assert.equal(await loc("#shotChoice").inputValue(),"0");
  await enlarge("#fullShot");
  const details=loc("#audit details summary");
  for(let i=0;i<await details.count();i++)await details.nth(i).click();
  const values=await loc("#runList tbody tr").evaluateAll(rows=>rows.map(row=>[+row.cells[1].textContent,+row.cells[2].textContent]));
  const cases=values.reduce((s,r)=>s+r[0],0);
  assert.equal(cases,evidence.cases);assert.equal(values.reduce((s,r)=>s+r[1],0),evidence.assertionCount);
  assert.equal(await loc("#videoChecks tbody tr").count(),5);
  assert.equal(await loc("#apsides tbody tr").count(),4);
  const archive=Object.entries(evidence.archive),fixed=archive.filter(([,r])=>r.fixedCanvas).length;
  assert.equal(archive.length,evidence.archive.compatibility?16:15);
  const dims=s=>s.slice(1,-1).replace(/,\s*/," × ");
  const displayed=await loc("#archiveUI tbody tr").evaluateAll(rows=>rows.map(({cells})=>[
    cells[0].querySelector("span").title,cells[1].textContent,cells[2].textContent,Number(cells[3].textContent)]));
  assert.deepEqual(displayed,archive.map(([key,r])=>[key,dims(r.nativeViewport),
    dims(r.viewport)+(r.fixedCanvas?" · 副本":""),r.count]));
  assert.ok((await get("#canvasNote")).includes(fixed?fixed+" 组因视口":"全部 "+archive.length+" 组"));
  assert.equal(await loc("#transferChecks tbody tr").count(),4);
  await stable();
  assert.deepEqual(tabs,["album","physics","speed","puzzle","audit"]);
  await tab("album");
  assert.deepEqual(errors,[]);
  return {width,height,offline:true,tabs,photos:shots.size,plates:plates.size,systems:evidence.systems,
          art:evidence.artTrials,rounds:evidence.rows.length,horizons:evidence.angles,hit,revised,cases,deviceSha,deviceScenes,sampleScenes,errors};
 } catch(err){
  console.error("Failed at",width,page.url(),errors);
  await screen("failure",false).catch(()=>{});
  throw err;
 } finally{await page.close()}
}
(async()=>{
 const browser=await chromium.launch({headless:true,chromiumSandbox:true,executablePath:process.env.AETHER_CHROME,
  args:["--disable-background-networking","--disable-sync","--no-first-run","--disable-component-update"]});
 try{
  const records=[];
  for(const [w,h] of [[1440,950],[900,960],[390,844],[320,710]]){
   records.push(await check(browser,w,h));console.log("Report passed",w,h);
  }
  fs.writeFileSync(path.join(out,"report-check.json"),JSON.stringify({
   file:path.basename(file),passed:true,sha256,version:browser.version(),records
  },null,2));
 }finally{await browser.close()}
})().catch(err=>{console.error(err);process.exitCode=1});
