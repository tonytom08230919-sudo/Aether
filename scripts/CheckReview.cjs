// Optional offline browser QA. Requires playwright and a local Chrome executable.
const { chromium } = require('playwright');
const path = require('path');
const fs = require('fs');
const {createHash} = require('node:crypto');
const {pathToFileURL} = require('url');
const assert = require('assert/strict');

(async () => {
  const report = path.resolve('dist/Aether-v030-验收报告.html');
  const file = pathToFileURL(report).href;
  const sha256 = createHash('sha256').update(fs.readFileSync(report)).digest('hex');
  const out = path.resolve('artifacts/evidence/stage3-report');
  fs.mkdirSync(out, {recursive:true});
  const browser = await chromium.launch({executablePath:process.env.AETHER_CHROME, headless:true,
    chromiumSandbox:true,args:['--disable-background-networking','--disable-gpu','--disable-sync','--no-first-run']});
  const records = [];
  try {
    for (const [width,height] of [[1440,1000],[900,960],[390,844],[320,710]]) {
      const page = await browser.newPage({viewport:{width,height},offline:true});
      const errors = [];
      page.on('pageerror', error=>errors.push(error.message));
      page.on('console', msg=>{if(msg.type()==='error')errors.push(msg.text())});
      page.on('request', req=>{if(!/^(file|data):/.test(req.url()))errors.push(req.url())});
      await page.goto(file, {waitUntil:'load'});
      await page.locator('#photo').evaluate(im=>im.decode());
      await page.screenshot({path:path.join(out,width+'-first.png')});
      const over = () => page.evaluate(()=>document.documentElement.scrollWidth-window.innerWidth);
      assert.ok((await over())<=0);
      for (const s of [0,287,646,647,1280]) {
        await page.locator('[data-step="'+s+'"]').click();
        assert.ok((await page.locator('#clock').innerText()).startsWith('第 '+s+' 步'));
        assert.ok((await page.locator('#leftState').innerText()).startsWith(s<647?'3':'2'));
        assert.ok((await page.locator('#rightState').innerText()).startsWith('3'));
        const same = await page.evaluate(()=>document.getElementById('original').toDataURL()===document.getElementById('diverted').toDataURL());
        assert.equal(same,s<=287);
      }
      await page.locator('#play').click();
      await page.waitForFunction(()=>document.getElementById('seek').valueAsNumber>2&&document.getElementById('play').textContent==='暂停');
      await page.locator('#play').click();
      assert.equal(await page.locator('#play').innerText(),'播放');
      await page.locator('#seek').press('End');
      assert.ok((await page.locator('#clock').innerText()).startsWith('第 1280 步'));
      const choices=page.locator('#choices button');
      assert.equal(await choices.count(),22);
      for(let n=0;n<22;n++){
        await choices.nth(n).click();
        assert.equal(await choices.nth(n).getAttribute('aria-pressed'),'true');
        assert.equal(await page.locator('#choices [aria-pressed="true"]').count(),1);
        const size=await page.locator('#photo').evaluate(async im=>{await im.decode();return im.naturalWidth});
        assert.ok(size>=1000);
      }
      await choices.nth(5).click();
      await page.locator('#gallery').scrollIntoViewIfNeeded();
      await page.screenshot({path:path.join(out,width+'-shots.png')});
      await page.locator('#photo').click();
      assert.ok(await page.locator('#zoom').isVisible());
      await page.keyboard.press('ArrowRight');
      assert.equal(await page.locator('#largeTitle').innerText(),'物理属性');
      await page.keyboard.press('Escape');
      assert.equal(await page.locator('#zoom').isVisible(),false);
      await page.locator('#prev').click();await page.locator('#next').click();
      const topic=page.locator('#topic'), query=page.locator('#query'), termName=page.locator('#termName');
      const labels=new Set();
      assert.equal(await topic.locator('option').count(),7);
      for(let i=0;i<7;i++){
        await topic.selectOption(String(i));
        const terms=page.locator('#terms button');
        const count=await terms.count();
        assert.ok(count>0);
        for(let j=0;j<count;j++){
          const b=terms.nth(j);
          await b.click();
          const name=await b.innerText();
          assert.equal(await termName.innerText(),name);
          assert.equal(await b.getAttribute('aria-pressed'),'true');
          assert.equal(await page.locator('#terms button[aria-pressed=true]').count(),1);
          for(const field of ['#meaning','#tryIt','#termUnit']){
            assert.ok((await page.locator(field).innerText()).trim().length>0);
          }
          labels.add(name);
        }
      }
      assert.equal(labels.size,57);
      await query.fill('速度');
      assert.equal(await topic.inputValue(),'');
      assert.equal(await topic.locator('option:checked').innerText(),'全部分类');
      await query.fill('');
      assert.equal(await topic.inputValue(),'6');
      await query.fill('质量');
      await topic.selectOption('1');
      assert.equal(await query.inputValue(),'');
      assert.equal(await topic.inputValue(),'1');
      assert.equal(await topic.locator('option').count(),7);
      for(const [q,expected] of [['p','引力指数'],['P','调制幅度'],['r0','参考距离'],['r₀','参考距离'],
                                  ['G','引力常数'],['vX','速度 vX'],['密度','平均密度'],['破碎','破碎与种子']]){
        await query.fill(q);
        assert.ok((await termName.innerText()).includes(expected));
      }
      await query.fill('这个词不在手册里');
      assert.ok(await page.locator('#none').isVisible());
      assert.equal(await page.locator('#terms button').count(),0);
      await query.fill('步长');
      assert.equal(await topic.inputValue(),'');
      assert.ok(await page.locator('#termInfo').isVisible());
      assert.ok((await termName.innerText()).includes('固定步长'));
      await page.locator('#manual').scrollIntoViewIfNeeded();
      await page.screenshot({path:path.join(out,width+'-guide.png')});
      const rounds=page.locator('#runs button');
      const frameTraces=await rounds.count();
      assert.ok(frameTraces>=3);
      for(let n=0;n<frameTraces;n++){
        await rounds.nth(n).click();
        const readout=page.locator('#frameValue');
        assert.ok((await readout.innerText()).includes('ms'));
        await page.locator('#frames').press('Home');
        const first=await readout.innerText();
        await page.locator('#frames').press('ArrowRight');
        assert.notEqual(first,await readout.innerText());
        const count=Number((await page.locator('#slowCount').innerText()).match(/\d+/)[0]);
        const forward=page.locator('#slowNext'), back=page.locator('#slowPrev');
        assert.equal(await forward.isDisabled(),!count);
        if(count){
          await forward.click();
          const here=await page.locator('#frames').inputValue();
          assert.ok(parseFloat((await readout.innerText()).split('　').at(-1))>16.7);
          await back.click();
          if(count>1)assert.notEqual(await page.locator('#frames').inputValue(),here);
          await forward.click();
          assert.equal(await page.locator('#frames').inputValue(),here);
        }
      }
      await page.locator('#trace').hover({position:{x:128,y:106}});
      if (await page.locator('#cluster').count()) {
        const jump=page.locator('#cluster');
        await jump.click();
        const [index,frame]=await jump.evaluate(b=>[+b.dataset.index,+b.dataset.frame]);
        assert.equal(await rounds.nth(index).getAttribute('aria-pressed'),'true');
        assert.equal(await page.locator('#frames').inputValue(),String(frame));
        assert.ok(parseFloat((await page.locator('#frameValue').innerText()).split('　').at(-1))>16.7);
      }
      await page.screenshot({path:path.join(out,width+'-frames.png')});
      await page.locator('summary').click();
      assert.ok(await page.locator('details table').isVisible());
      assert.equal(await page.locator('details tbody tr').count(),3);
      assert.ok((await over())<=0);
      assert.deepEqual(errors,[]);
      records.push({width,height,images:22,steps:5,frameTraces,terms:labels.size,offline:true,errors});
      console.log(width,height,'PASS: timeline, playback, gallery, zoom, 57 terms, search, raw traces, keyboard, tables, offline.');
      await page.close();
    }
    assert.equal(createHash('sha256').update(fs.readFileSync(report)).digest('hex'),sha256);
    fs.writeFileSync(path.join(out,'report-check.json'),JSON.stringify({passed:true,sha256,records},null,2));
  }finally {await browser.close()}
})().catch(error=>{console.error(error);process.exitCode=1});
