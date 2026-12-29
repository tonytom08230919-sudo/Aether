// Exercise the single-file viewer offline, including native range input.
const assert=require("node:assert/strict");
const {chromium}=require("playwright");
const {createHash}=require("node:crypto");
const fs=require("node:fs");
const path=require("node:path");
const {pathToFileURL}=require("node:url");
const preview=process.argv.includes("--preview");
const file=path.resolve(preview?"artifacts/evidence/stage6-preview/预览.html":"dist/Aether-v060-验收报告.html");
const output=path.resolve("artifacts/evidence",process.env.AETHER_QA||(preview?"stage6-preview-qa":"stage6-review-qa"));
const sha256=createHash("sha256").update(fs.readFileSync(file)).digest("hex");
fs.mkdirSync(output,{recursive:true});

async function inspect(page,width,height){
    const errors=[],get=selector=>page.locator(selector),click=id=>get('#'+id).click();
    page.setDefaultTimeout(5500);
    page.on("pageerror",err=>errors.push(err.message));
    page.on("console",msg=>{if(msg.type()==="error")errors.push(msg.text());});
    page.on("request",req=>{if(!/^(data|file):/.test(req.url()))errors.push(req.url());});
    await page.goto(pathToFileURL(file).href);
    const snap=async label=>page.screenshot({path:path.join(output,width+"-"+label+".png"),animations:"disabled"});
    await snap('start');
    assert.equal(await get("#seek").inputValue(),"400");
    assert.match(await get("#hud").innerText(),/3 颗/);
    const slider=await get("#seek").boundingBox();
    const y=slider.y+slider.height/2;
    const x=f=>slider.x+8+(slider.width-16)*f;
    await page.mouse.move(x(400/1280),y);await page.mouse.down();
    await page.mouse.move(x(.83),y,{steps:5});
    assert.match(await get("#hud").innerText(),/2 颗/);
    await page.mouse.move(x(.24),y,{steps:6});
    assert.match(await get("#hud").innerText(),/3 颗/);
    await page.mouse.up();
    const position=Number(await get("#seek").inputValue());
    assert.ok(Math.abs(position-307)<7);
    await page.mouse.down();
    await page.mouse.move(x(.88),y,{steps:3});
    assert.match(await get("#hud").innerText(),/2 颗/);
    await page.keyboard.press("Escape");
    await page.mouse.move(x(.91),y);
    await page.mouse.up();
    assert.equal(Number(await get("#seek").inputValue()),position);
    await get('[data-step="646"]').click();
    assert.match(await get("#hud").innerText(),/3 颗/);
    await page.keyboard.press("ArrowRight");
    assert.equal(await get("#seek").inputValue(),"647");
    assert.match(await get("#hud").innerText(),/2 颗/);
    await page.keyboard.press("ArrowLeft");
    assert.equal(await get("#seek").inputValue(),"646");
    await click("end");assert.equal(await get("#seek").inputValue(),"1280");
    await click("prev");assert.equal(await get("#seek").inputValue(),"1279");
    await click("play");
    await page.waitForFunction(()=>document.querySelector("#state").textContent==="最新");
    assert.equal(await get("#seek").inputValue(),"1280");
    assert.ok(await get("#next").isDisabled());
    await click("home");assert.equal(await get("#seek").inputValue(),"0");
    await get("#speed").selectOption("240");
    await click("play");
    await page.waitForFunction(()=>Number(document.querySelector("#seek").value)>=12);
    await click("play");assert.equal(await get("#state").innerText(),"已暂停");
    await page.locator('a[href="#screens"]').click();
    const buttons=get("#chooser button"),n=await buttons.count(),shots=new Set();
    for(let i=0;i<n;i++){
        await buttons.nth(i).click();
        const dim=await get("#shot").evaluate(async image=>{await image.decode();return [image.naturalWidth,image.naturalHeight];});
        assert.deepEqual(dim,i===n-1?[1000,660]:[1600,900]);
        shots.add(await get("#shot").getAttribute("alt"));
    }
    assert.equal(n,9);assert.equal(shots.size,n);
    await buttons.last().press("ArrowRight");
    assert.equal(await buttons.first().getAttribute("aria-pressed"),"true");
    await buttons.first().press("End");
    assert.equal(await buttons.last().getAttribute("aria-pressed"),"true");
    await click("enlarge");assert.ok(await get("#zoom").isVisible());
    await page.keyboard.press("Escape");assert.equal(await get("#zoom").isVisible(),false);
    await get('a[href="#pair"]').click();
    await click("minimum");
    const index=Number(await get("#point").inputValue());
    assert.equal(index,79);
    assert.match(await get("#value").innerText(),/1.10404 L/);
    await click("velocity");assert.match(await get("#value").innerText(),/L\/T/);
    const curve=await get("#curve").boundingBox();
    await page.mouse.click(curve.x+curve.width*.8,curve.y+curve.height*.5);
    assert.notEqual(Number(await get("#point").inputValue()),index);
    await get("#point").press("End");assert.equal(await get("#point").inputValue(),"191");
    await snap("curve");
    const sections=get("#details details");
    assert.equal(await sections.count(),preview?4:6);
    await get('a[href="#results"]').click();
    for(let i=0;i<await sections.count();i++){
        if(!await sections.nth(i).getAttribute("open"))await sections.nth(i).evaluate(s=>s.open=true);
    }
    const layout=await page.evaluate(()=>{
        const max=document.documentElement.clientWidth;
        const out=[...document.querySelectorAll("body *")].filter(node=>{
            if(!node.clientWidth||node.closest("dialog,.scroll"))return false;
            const b=node.getBoundingClientRect();return b.x<-.5||b.right>max+.5;
        }).map(node=>node.tagName+"#"+node.id+"."+node.className).slice(0,8);
        const cut=[...document.querySelectorAll('.bar,.hint,.jump button,.stats .panel,.chooser,.pairpanel,.head,nav')].filter(n=>n.clientWidth<n.scrollWidth-2);
        const draws=[...document.querySelectorAll('canvas')].map(canvas=>{
            const pixels=canvas.getContext("2d").getImageData(0,0,canvas.width,canvas.height).data;
            let active=0;for(let i=3;i<pixels.length;i+=4)if(pixels[i])active++;
            return active;
        });
        return {extra:document.documentElement.scrollWidth-max,overflow:out,clipped:cut.map(el=>el.tagName+" "+el.className),draws};
    });
    assert.ok(layout.draws.every(x=>x>1000));
    if(layout.extra||layout.overflow.length||layout.clipped.length)errors.push(layout);
    return {width,height,offline:true,position,images:n,sample:index,layout,errors};
}

(async()=>{
    const browser=await chromium.launch({executablePath:process.env.AETHER_CHROME,headless:true,chromiumSandbox:true,
        args:["--disable-background-networking","--disable-gpu","--disable-sync","--no-first-run"]});
    const records=[];
    try{
        for(const [width,height] of [[1440,1000],[900,900],[390,844],[320,710]]){
            const page=await browser.newPage({viewport:{width,height},offline:true});
            const record=await inspect(page,width,height);records.push(record);
            console.log("verified",width,JSON.stringify(record.errors));await page.close();
        }
        const passed=records.every(t=>t.errors.length===0);
        fs.writeFileSync(path.join(output,"result.json"),JSON.stringify({passed,sha256,preview,version:browser.version(),records},null,2));
        assert.ok(passed);
    }finally{await browser.close();}
})().catch(err=>{console.error(err);process.exitCode=1;});
