const assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto');
const {pathToFileURL,fileURLToPath}=require('node:url');
const {createRequire}=require('node:module');
const root=path.resolve(__dirname,'../..');
const docs=path.join(root,'docs'),out=path.join(docs,'drafts/v0.1'),assets=path.join(out,'assets/approved-manual-audit');
const target=path.join(out,'APPROVED_MANUAL_AUDIT.html');
function chromium(){
  try{return require('playwright').chromium;}catch{
    const apps=path.join(process.env.ProgramFiles,'WindowsApps');
    const runtime=fs.readdirSync(apps).filter(n=>n.startsWith('OpenAI.CodexPrimaryRuntime')).sort().reverse()
      .map(n=>path.join(apps,n,'dependencies/node')).find(p=>fs.existsSync(path.join(p,'node_modules/playwright')));
    return createRequire(path.join(runtime,'package.json'))('playwright').chromium;
  }
}
(async()=>{
 const cache=path.join(process.env.USERPROFILE,'AppData/Local/ms-playwright');
 const executable=fs.readdirSync(cache).filter(n=>n.startsWith('chromium_headless_shell-')).sort().reverse()
   .map(n=>path.join(cache,n,'chrome-headless-shell-win64/chrome-headless-shell.exe')).find(f=>fs.existsSync(f));
 const browser=await chromium().launch({headless:true,executablePath:executable});
 const errors=[],checks=[],screenshots=[];
 const data=JSON.parse(fs.readFileSync(path.join(out,'APPROVED_MANUAL_AUDIT.json'),'utf8'));
 const page=await browser.newPage({viewport:{width:1440,height:1000},deviceScaleFactor:1});
 page.on('pageerror',e=>errors.push(e.message));
 page.on('requestfailed',r=>errors.push(r.url()));
 page.on('request',r=>{if(!r.url().startsWith('file:')&&!r.url().startsWith('data:'))errors.push('Unexpected network '+r.url());});
 const capture=async(name,locator)=>{
   const buffer=await (locator||page).screenshot({animations:'disabled'});
   fs.writeFileSync(path.join(assets,name),buffer);
   screenshots.push({name,sha256:crypto.createHash('sha256').update(buffer).digest('hex')});
 };
 try{
   await page.goto(pathToFileURL(target).href);
   await page.evaluate(()=>document.fonts.ready);
   assert.equal(await page.locator('[data-item="screen"]').count(),22);
   assert.equal(await page.locator('.comparison').count(),21);
   assert.equal(await page.locator('.rule').count(),450);
   assert.equal(await page.locator('#sources tbody tr').count(),30);
   assert.equal(await page.locator('#screen-count').textContent(),'22 / 22');
   assert.equal(await page.locator('#rule-count').textContent(),'450 / 450');
   checks.push('22 active packages, 21 comparisons, 450 functions, 30 source groups');
   const broken=await page.locator('a[href]').evaluateAll(els=>els.map(e=>e.getAttribute('href')));
   for(const rel of broken){
     const url=new URL(rel,pathToFileURL(target));
     assert.equal(url.protocol,'file:');
     const local=fileURLToPath(url);assert.ok(fs.existsSync(local),'Missing local link '+rel);
     if(url.hash&&path.resolve(local)===target){
       const id=decodeURIComponent(url.hash.slice(1));
       assert.ok(await page.evaluate(id=>!!document.getElementById(id),id),'Missing anchor '+rel);
     }
   }
   checks.push(broken.length+' links and local anchors resolved');
   const extracted=await page.locator('.rule').evaluateAll(els=>els.map(e=>e.querySelectorAll('p')[1].textContent));
   const originals=data.screens.flatMap(s=>{
     const baseline=JSON.parse(fs.readFileSync(path.join(root,s.baseline_path),'utf8'));
     assert.deepEqual(s.functions,baseline.functions);
     return baseline.functions.map(f=>f.target_rule);
   });
   assert.deepEqual(extracted,originals);checks.push('All 450 target_rule texts equal authoritative active manifests');
   for(const visual of data.visual_selection){
     const actual=crypto.createHash('sha256').update(fs.readFileSync(path.join(root,visual.image))).digest('hex');
     assert.equal(actual,visual.sha256);
   }
   await page.screenshot({path:path.join(assets,'audit-desktop.png'),animations:'disabled'});
   screenshots.push({name:'audit-desktop.png',sha256:crypto.createHash('sha256').update(fs.readFileSync(path.join(assets,'audit-desktop.png'))).digest('hex')});
   await page.locator('#expand-comparisons').click();
   assert.equal(await page.locator('.comparison[open]').count(),21);
   const failedImages=await page.locator('.comparison img').evaluateAll(async els=>{
     for(const e of els)e.loading='eager';
     await Promise.allSettled(els.map(e=>e.decode()));
     return els.filter(e=>!e.complete||!e.naturalWidth).map(e=>e.src);
   });
   assert.deepEqual(failedImages,[]);
   checks.push('42 comparison images decode, all 21 pairs expand/collapse');
   await capture('audit-materials-comparison.png',page.locator('#compare-PB07'));
   await page.locator('#collapse-comparisons').click();
   assert.equal(await page.locator('.comparison[open]').count(),0);
   await page.locator('#screen-filter').fill('PB07-CUSTOM');
   assert.equal(await page.locator('#screen-count').textContent(),'1 / 22');
   await page.locator('#screen-filter').fill('vat lieu');
   assert.ok(await page.locator('[data-item="screen"]:not([hidden])').count()>0);
   await page.locator('#screen-filter').fill('');
   await page.locator('#rule-filter').fill('CR11');
   assert.ok(await page.locator('[data-item="rule"]:not([hidden])').count()>0);
   assert.ok((await page.locator('[data-item="rule"]:not([hidden])').allTextContents()).join('').includes('PB08 / CR11'));
   await page.locator('#rule-filter').fill('UNMATCHABLE-7f4ca');
   assert.equal(await page.locator('#rule-count').textContent(),'0 / 450');
   await page.locator('#rule-filter').fill('');
   checks.push('Search by screen, accent-free Vietnamese, function ID and no-result state');
   for(const width of [1440,1024,768,390]){
     await page.setViewportSize({width,height:900});
     await page.evaluate(()=>window.scrollTo(0,0));
     assert.ok(await page.evaluate(()=>document.documentElement.scrollWidth<=window.innerWidth+1),'Body overflow '+width);
   }
   await capture('audit-mobile.png');
   checks.push('No body overflow at 1440/1024/768/390 px');
   const nojs=await browser.newContext({javaScriptEnabled:false,viewport:{width:1024,height:768}});
   const np=await nojs.newPage();await np.goto(pathToFileURL(target).href);
   assert.equal(await np.locator('.rule').count(),450);
   assert.equal(await np.locator('.comparison').count(),21);
   assert.equal(await np.locator('.controls:visible').count(),0);
   await nojs.close();checks.push('All dossier content remains available without JavaScript');
   await page.goto(pathToFileURL(path.join(root,'OPEN-REVIEW.html')).href);
   assert.equal(await page.locator('a[href="docs/drafts/v0.1/APPROVED_MANUAL_AUDIT.html"]').count(),1);
   assert.deepEqual(errors,[]);
   checks.push('Canonical project entry links audit, zero browser/network errors');
   fs.writeFileSync(path.join(assets,'BROWSER_VALIDATION.json'),JSON.stringify({
     status:'PASS',date:'2026-11-09',checks,screenshots,errors,
     report_sha256:crypto.createHash('sha256').update(fs.readFileSync(target)).digest('hex'),
     scope:'Report integrity, navigation, search, image loading and responsive layout. No product acceptance or machine testing.'
   },null,2)+'\n');
   process.stdout.write(JSON.stringify({status:'PASS',checks,screenshots:screenshots.map(s=>s.name),errors})+'\n');
 }finally{await browser.close();}
})().catch(e=>{console.error(e);process.exit(1);});

