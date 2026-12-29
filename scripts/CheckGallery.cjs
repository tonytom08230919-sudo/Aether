// Verify the local gallery, its full-size files and keyboard controls, offline.
const { chromium } = require("playwright");
const fs=require("node:fs"),path=require("node:path"),assert=require("node:assert/strict");
const {pathToFileURL}=require("node:url"),{createHash}=require("node:crypto");
const file=path.resolve(process.env.AETHER_HTML || "dist/Aether-v050-壁纸/打开画廊.html");
const dir=path.resolve("artifacts/evidence",process.env.AETHER_QA || 'stage5-gallery');
const digest=blob=>createHash("sha256").update(blob).digest("hex");
fs.mkdirSync(dir,{recursive:true});
async function check(browser,width,height){
 const page=await browser.newPage({viewport:{width,height},offline:true,acceptDownloads:true});
 const errors=[];
 page.on("pageerror",err=>errors.push(String(err)));
 page.on("request",r=>{if(!/^(file|data):/.test(r.url()))errors.push("external "+r.url())});
 await page.goto(pathToFileURL(file).href);
 const seen=new Set();
 const inspect=async()=>{
   const result=await page.evaluate(async()=>{
     const pic=document.querySelector("#image");
     await pic.decode();
     const view=pic.getBoundingClientRect(),title=document.querySelector("h1").textContent;
     return [document.documentElement.scrollWidth,title,pic.naturalWidth,pic.naturalHeight,
       document.querySelector("#open").href,pic.src,view.width,view.height];
   });
   const [scroll,title,x,y,save,src,w,h]=result;
   assert.ok(scroll<=width+1&&title&&x>0&&y>0&&save===src&&w>0&&h>0,JSON.stringify(result));
   seen.add(src);
   return [x,y];
 };
 for(const [format,x,y] of [["large",3840,2160],["portrait",2160,3840],["panorama",5040,2160]]){
   await page.locator('[data-format="'+format+'"]').click();
   for(let i=0;i<6;i++){
     await page.locator("nav button").nth(i).click();
     assert.deepEqual(await inspect(),[x,y]);
     if(i===(format==="large"?3:0)){
       await page.evaluate(()=>scrollTo(0,0));
       await page.screenshot({path:path.join(dir,width+'-'+format+'.png'),animations:'disabled',fullPage:true});
     }
   }
 }
 assert.equal(seen.size,18);
 await page.keyboard.press("ArrowRight");await inspect();assert.equal(await page.locator("#title").textContent(),"日冕花");
 await page.keyboard.press("ArrowLeft");await inspect();assert.equal(await page.locator("#title").textContent(),"薄暮之环");
 const png=path.resolve(path.dirname(file),"超宽 5040×2160","06 薄暮之环.png");
 const [original]=await Promise.all([page.waitForEvent("popup"),page.locator("#open").click()]);
 await original.waitForLoadState();
 assert.equal(decodeURI(original.url()),decodeURI(pathToFileURL(png).href));
 assert.deepEqual(await original.evaluate(()=>[document.images[0].naturalWidth,document.images[0].naturalHeight]),[5040,2160]);
 await original.close();
 await page.locator("#fill").click();await page.waitForFunction(()=>Boolean(document.fullscreenElement));
 await page.locator("#image").click();await page.waitForFunction(()=>!document.fullscreenElement);
 assert.deepEqual(errors,[]);await page.close();
 return {width,height,offline:true,images:seen.size,keyboard:true,originalPng:true,fullscreen:true,errors}
}
(async()=>{
 const browser=await chromium.launch({executablePath:process.env.AETHER_CHROME,headless:true,chromiumSandbox:true,args:["--disable-background-networking","--disable-sync","--no-first-run","--disable-component-update"]});
 try{
  const records=[];
  for(const [w,h] of [[1440,950],[900,960],[390,844],[320,710]]){records.push(await check(browser,w,h));console.log("Gallery checked",w)}
  fs.writeFileSync(path.join(dir,"report-check.json"),JSON.stringify({passed:true,version:browser.version(),sha256:digest(fs.readFileSync(file)),records},null,2));
 } finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
