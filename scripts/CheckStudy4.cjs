// Check the current classroom reader, or the previous combined v040 report.
// The v050 report has a dedicated browser test in CheckReview5.cjs.
// Supply AETHER_CHROME and make playwright available to Node.
const {chromium} = require("playwright");
const path = require("node:path");
const fs = require("node:fs");
const {pathToFileURL} = require("node:url");
const {createHash} = require("node:crypto");
const assert = require("node:assert/strict");
const review = process.argv.includes("--review");
const file = path.resolve(process.env.AETHER_HTML || (review?"dist/Aether-v040-验收报告.html":"dist/Aether-v060/实验手册.html"));
const output = path.resolve("artifacts/evidence",process.env.AETHER_QA || (review?"stage5-prior-report":"stage6-final-manual"));
const sha256 = createHash("sha256").update(fs.readFileSync(file)).digest("hex");
fs.mkdirSync(output,{recursive:true});
async function check(page,width,height){
    const errors=[],pages=[],nav=name=>page.locator(`[data-page="${name}"]`).click();
    const locate=sel=>page.locator(sel);
    const photo=label=>page.screenshot({path:path.join(output,`${width}-${label}.png`),animations:"disabled"});
    const click=sel=>locate(sel).click(), text=sel=>locate(sel).textContent();
    const input=async(id,val)=>locate("#"+id).evaluate((el,v)=>{el.value=v;el.dispatchEvent(new Event("input",{bubbles:true}));},String(val));
    async function csv(selector,expected){
        const [file]=await Promise.all([page.waitForEvent("download"),click(selector)]);
        const rows=fs.readFileSync(await file.path(),"utf8").trim().split(/\r?\n/).map(s=>s.split(","));
        assert.equal(rows.length,expected+1);
        assert.ok(rows.every(row=>row.length===rows[0].length),rows.slice(0,2));
        return rows;
    }
    async function fit(name){
        const overflow=await page.evaluate(()=>{
            const limit=document.documentElement.clientWidth;
            const right=document.documentElement.scrollWidth;
            const outside=[...document.querySelectorAll("main *:not(tr,td,th,table,thead,tbody),nav *,header *,footer *")].filter(el=>{
                if(el.closest(".table,dialog")||!el.clientWidth)return false;
                const rect=el.getBoundingClientRect();
                return rect.left<-.6 || rect.right>limit+1;
            });
            return {extra:right-limit,items:outside.slice(0,4).map(el=>el.outerHTML.slice(0,80))};
        });
        if(overflow.extra||overflow.items.length)errors.push([name,overflow]);pages.push(name);
    }
    async function plot(id){
        const measure=await locate(id).evaluate(c=>{
            const d=c.getContext("2d").getImageData(0,0,c.width,c.height).data;
            let count=0;
            for(let i=3;i<d.length;i+=4)if(d[i])count++;
            return [c.width,c.height,count];
        });
        assert.ok(measure[0]>180 && measure[1]>90 && measure[2]>1000,[id,...measure].join(" "));
    }
    page.on("pageerror",e=>errors.push(e.message));
    page.on("console",e=>{if(e.type()==="error")errors.push(e.text());});
    page.on("request",r=>{if(!/^(file|data|blob):/.test(r.url()))errors.push("Network request "+r.url())});
    page.setDefaultTimeout(5000);
    await page.goto(pathToFileURL(file).href,{waitUntil:"load"});
    assert.equal(await locate("#error").isVisible(),false,errors.join(";"));
    assert.equal(await page.evaluate(()=>scrollY),0);
    assert.equal(await locate("main>section:visible").getAttribute("id"),review?"accept":"lab");
    assert.equal(await locate("nav button:visible").count(),review?5:4);
    let observed={};
    if(review){
        await fit("accept");await photo("accept");
        observed=await checkReview({page,fit,plot,photo,text,click,locate,width});
        await nav("lab");
    }
    await fit("lab");await photo("lab");
    await plot("#orbit");await plot("#chart");
    assert.equal(await locate("#experiments button").count(),13);
    assert.equal(await locate("#chooser option").count(),13);
    const ids=await locate("#chooser option").evaluateAll(nodes=>nodes.map(n=>n.value));
    assert.equal(new Set(ids).size,13);
    const choose=async(id)=>{
        if(await locate("#chooser").isVisible())await locate("#chooser").selectOption(id);
        else await click(`#experiments [data-id="${id}"]`);
    };
    await choose("slingshot");
    await click("#zoom");
    assert.match(await text("#zoom"),/局部/);
    await click("#choices button:last-child");
    await click("#dimension button:last-child");
    await click("#compare");await click("#showRef");
    await click("#metrics button:nth-child(2)");
    assert.equal(await locate("#other option").count(),2);
    assert.match(await text("#traces"),/DOP853/);
    await input("clock",374);
    await locate("#chart").press("ArrowLeft");
    assert.equal(await locate("#clock").inputValue(),"373");
    const rows=await csv("#csv",1026);
    assert.equal(rows[1][1],"3D");
    assert.notEqual(rows[1][3],rows.at(-1)[3]);
    await input("clock",0);
    await click("#play");
    await page.waitForFunction(()=>+document.querySelector("#clock").value>2);
    await click("#play");
    assert.match(await text("#play"),/播放/);
    await choose("eight");await click("#shape button:last-child");
    assert.match(await text("#title"),/等边/);
    await fit("triangle");await photo("triangle");
    await click("#readingGuide summary");
    await click("#answers button:last-child");assert.match(await text("#feedback"),/答对了/);
    await fit("definitions");await photo("definitions");
    // Exercise every reference link with all six settings and all three plots.
    const coverage=await page.evaluate(()=>{
        const list=[],failures=[],seen=new Set();
        for(const link of document.querySelectorAll("#refTable button")){
            link.click();const name=document.querySelector("#title").textContent;
            if(link.textContent!==name||!document.querySelector("#why").textContent||
               document.querySelectorAll("#steps li").length!==3||!document.querySelector("#goal").textContent)
                failures.push(name);
            const outcome=new Set();
            if(document.querySelectorAll("#definitions dd").length!==3||!document.querySelector("#thinking").textContent)
                failures.push(name+" definitions");
            for(const answer of document.querySelectorAll("#answers button")){
                answer.click();outcome.add(document.querySelector("#feedback b").textContent);
            }
            if(!outcome.has("答对了")||!outcome.has("再对照一下"))failures.push(name+" answers");
            for(let d=1;d<=2;d++){
                document.querySelector(`#dimension button:nth-child(${d})`).click();
                for(let i=1;i<=3;i++){
                    document.querySelector(`#choices button:nth-child(${i})`).click();
                    if(!document.querySelector("#result").textContent||document.documentElement.scrollWidth>document.documentElement.clientWidth+1)failures.push(name+d+i);
                    for(const b of document.querySelectorAll("#metrics button")){
                        b.click();
                        if(!b.querySelector(".num").textContent||b.querySelector(".num").textContent==="—"||b.getAttribute("aria-pressed")!=="true")failures.push(name+d+i);
                    }
                    seen.add([name,d,i].join("-"));
                }
            }
            list.push(name);
        }
        return {list,failures:[...new Set(failures)],runs:seen.size};
    });
    assert.equal(coverage.list.length,14);assert.equal(coverage.runs,84);
    if(coverage.failures.length)errors.push(["runs",coverage.failures]);
    await nav("force");await fit("force");await photo("force");await plot("#drawK");await plot("#drawF");
    assert.match(await text("#forceNumbers"),/0\.0585 /);
    await input("lawKind","formula");assert.match(await text("#forceNumbers"),/0\.0585 /);
    await input("lawKind","wave");await input("phase",1);assert.match(await text("#forceNumbers"),/0\.073125 /);
    await input("lawKind","0");await input("radius",192);assert.match(await text("#forceNumbers"),/0\.09 /);
    await input("reverse",1.51);assert.match(await text("#forceNumbers"),/F = -0\.09 /);
    await input("range",1.50);assert.match(await text("#forceNumbers"),/F = -0\.09 /);
    await input("range",1.49);assert.match(await text("#forceNumbers"),/F = 0 /);
    await click("#example");await locate("#index").fill("64");await locate("#value").fill("3");await click("#node");
    assert.match(await text("#nodeInfo"),/乘子须/);
    await locate("#value").fill("-1");await click("#node");assert.match(await text("#forceNumbers"),/F = -0\.09 /);
    await click("#undo");assert.match(await text("#forceNumbers"),/0\.0585 /);
    const curve=await csv("#curveCsv",273);
    assert.equal(curve[1][3],"");assert.equal(curve[1][4],"undefined");
    for(let k=1;k<273;k++){
        const r=k/128,v=1-.35*Math.max(0,1-Math.abs(r-1)*2);
        assert.ok(Math.abs(+curve[k+1][2]-v)<1e-12);
        assert.ok(Math.abs(+curve[k+1][3]-.09*v/(r*r))<1e-11);
    }
    await locate("#drawK").scrollIntoViewIfNeeded();
    const box=await locate("#drawK").boundingBox();
    await page.mouse.move(box.x+box.width*.4,box.y+box.height*.4);await page.mouse.down();
    await page.mouse.move(box.x+box.width*.80,box.y+box.height*.7,{steps:10});await page.mouse.up();
    assert.notEqual(await locate("#value").inputValue(),"0.65");
    await click("#undo");assert.equal(await locate("#value").inputValue(),"0.65");
    await nav("manual");await fit("manual");await photo("manual");
    assert.equal(await locate("#topics button").count(),review?11:14);
    const terms=await locate(".term").count();assert.equal(terms,review?75:106);
    const hits={};
    const extra=review?[]:["四极矩","θ","星点","干预","复算","空白题目","向前曝光","时间轴","跟踪任意","自动暂停","改写"];
    for(const key of ["p","P","m1","r0","阻力","节点","γ","守恒",...extra]){
        await locate("#search").fill(key);
        hits[key]=await locate(".term h2").first().textContent();
        assert.ok(hits[key].length>0);
    }
    assert.match(hits.m1,/m1/);assert.match(hits.P,/周期/);assert.match(hits.p,/指数/);
    await locate("#search").fill("ZZZZZ");assert.equal(await locate(".term").count(),0);
    await click("#resetSearch");assert.equal(await locate(".term").count(),terms);
    await click("#topics button:last-child");assert.equal(await locate(".term").count(),review?2:6);
    await nav("proof");await fit("proof");await photo("proof");
    assert.equal(await locate("#refTable tr").count(),14);assert.equal(await locate("#velocity tr").count(),4);
    assert.match(await text("#stats"),/129,276/);
    await click("#refTable button >> nth=9");
    assert.equal(await text("#title"),coverage.list[9]);
    assert.equal(await locate("#error").isVisible(),false);
    return {width,height,pages,offline:true,...observed,experiments:coverage.list,settings:coverage.runs,questions:coverage.list.length,
        definitions:coverage.list.length*3,terms,hits,rows:[rows.length-1,curve.length-1],errors};
}
async function checkReview({page,fit,plot,photo,text,click,locate,width}){
    const shots=await locate("#shotList option").count();assert.equal(shots,38);
    const slow=await locate("#traceSelect option").count();
    assert.ok(slow>=6);assert.equal(await locate("#perfRows tr").count(),slow);
    assert.equal(await locate("#intervalRows tr").count(),5);
    assert.equal(await locate("#angles tr").count(),4);
    assert.equal(await locate("#uiRows tr").count(),11);
    assert.match(await text("#brushSummary"),/1280 × 720[\s\S]*0\.65[\s\S]*1,539/);
    assert.match(await text("#uiIntro"),/ZIP[\s\S]*109/);
    await plot("#tracePlot");
    await click("#inspectShot");
    assert.equal(await locate("#lightbox").isVisible(),true);
    const first=await text("#photoTitle");
    await page.keyboard.press("ArrowLeft");
    assert.notEqual(await text("#photoTitle"),first);
    await page.keyboard.press("ArrowRight");assert.equal(await text("#photoTitle"),first);
    await click("#actualSize");
    assert.equal(await text("#actualSize"),"适应");
    await click("#bigShot");
    assert.equal(await text("#actualSize"),"原图");
    await photo("large");
    await click("#nextPhoto");assert.notEqual(await text("#photoTitle"),first);
    await click("#prevPhoto");assert.equal(await text("#photoTitle"),first);
    const gallery=await page.evaluate(async()=>{
        const images=new Set();
        for(let i=0;i<document.querySelectorAll("#shotList option").length;i++){
            const image=document.querySelector("#bigShot");
            await image.decode();
            if(image.naturalWidth<1000||image.naturalHeight<660)throw Error(image.alt);
            images.add(image.alt);
            document.querySelector("#nextPhoto").click();
        }
        return images.size;
    });
    assert.equal(gallery,shots);
    await page.keyboard.press("Escape");assert.equal(await locate("#lightbox").isVisible(),false);
    await click("#previousShot");assert.equal(await locate("#shotList").inputValue(),String(shots-1));
    await click("#nextShot");assert.equal(await locate("#shotList").inputValue(),"0");
    await locate("#shotList").selectOption("2");
    assert.match(await text("#caption"),/F1/);
    await click("#inspectShot");await click("#closePhoto");
    await locate("#tracePlot").scrollIntoViewIfNeeded();
    await photo("timing");
    const tested=await page.evaluate(()=>{
        const results=[],slider=document.querySelector("#frameSlider");
        for(const option of document.querySelector("#traceSelect").options){
            const select=document.querySelector("#traceSelect");select.value=option.value;
            select.dispatchEvent(new Event("change"));
            const active=document.querySelector("#perfRows tr.marked");
            const size=+active.children[1].textContent.replaceAll(",","");
            if(size!==+slider.max+1)throw Error("Frame count mismatch");
            const neighbors=+active.children[6].textContent;
            let max=+active.children[5].textContent;
            const peak=+slider.value;
            const getFrame=()=>parseFloat(document.querySelector("#frameRead span:last-child").textContent);
            if(Math.abs(getFrame()-max)>.00051)throw Error("peak not selected");
            slider.value=0;slider.dispatchEvent(new Event("input"));
            const indexes=new Set();
            for(let i=0;i<neighbors;i++){
                document.querySelector("#afterLong").click();
                if(getFrame()<=16.7)throw Error("not above limit");
                indexes.add(slider.value);
            }
            if(indexes.size!==neighbors)throw Error("not all long frames reachable");
            document.querySelector("#peak").click();
            if(+slider.value!==peak)throw Error("wrong peak frame index");
            document.querySelector("#beforeLong").click();
            document.querySelector("#afterLong").click();
            if(+slider.value!==peak)throw Error("incorrect next or previous long frame");
            results.push({name:option.textContent,frames:size,slow:neighbors});
        }
        return results;
    });
    assert.equal(tested.length,slow);
    await click("#perfRows tr:first-child button");assert.equal(await locate("#traceSelect").inputValue(),"0");
    const cursor=+await locate("#frameSlider").inputValue();
    await locate("#tracePlot").press(cursor?"ArrowLeft":"ArrowRight");
    assert.equal(+await locate("#frameSlider").inputValue(),cursor?cursor-1:1);
    await locate("#tracePlot").click({position:{x:132,y:60}});
    assert.ok(+await locate("#frameSlider").inputValue()>10);
    await fit("timing");
    await click("#tryAssist");assert.match(await text("#title"),/弹弓/);assert.equal(await locate("#clock").inputValue(),"512");
    assert.equal(await locate("#compare").isChecked(),true);
    for(const [link,dest] of [["#readProof","proof"],["#paintK","force"],["#readBudget","lab"],["#readNewton","lab"],["#explore","lab"]]){
        await click('[data-page="accept"]');await click(link);
        assert.equal(await locate("main>section:visible").getAttribute("id"),dest);
    }
    assert.match(await text("#title"),/开普勒/);
    return {images:gallery,timings:tested};
}
(async()=>{
    const browser=await chromium.launch({executablePath:process.env.AETHER_CHROME,headless:true,chromiumSandbox:true,
        args:["--disable-background-networking","--disable-gpu","--disable-sync","--no-first-run"]});
    const records=[];
    try{
        for(const [w,h] of [[1440,1000],[900,960],[390,844],[320,710]]){
            const page=await browser.newPage({viewport:{width:w,height:h},offline:true});
            const entry=await check(page,w,h);records.push(entry);await page.close();
            console.log("checked",w,entry.errors);
        }
        const passed=records.every(r=>!r.errors.length);
        fs.writeFileSync(path.join(output,"report-check.json"),JSON.stringify({file:path.basename(file),sha256,review,passed,version:browser.version(),records},null,2));
        assert.ok(passed,JSON.stringify(records.map(r=>r.errors)));
    }finally{await browser.close();}
})().catch(e=>{console.error(e);process.exitCode=1});
