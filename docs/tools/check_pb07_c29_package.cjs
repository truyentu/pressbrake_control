const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict'),crypto=require('node:crypto');
const {pathToFileURL,fileURLToPath}=require('node:url'),{createRequire}=require('node:module');
const root=path.resolve(__dirname,'../..'),pkg=path.join(root,'docs/approved/PB07/B02'),assets=path.join(root,'docs/drafts/v0.1/assets/pb07-materials');
function chromium(){try{return require('playwright').chromium;}catch{const apps=path.join(process.env.ProgramFiles,'WindowsApps');const rt=fs.readdirSync(apps).filter(n=>n.startsWith('OpenAI.CodexPrimaryRuntime')).sort().reverse().map(n=>path.join(apps,n,'dependencies/node')).find(p=>fs.existsSync(path.join(p,'node_modules/playwright')));return createRequire(path.join(rt,'package.json'))('playwright').chromium;}}
(async()=>{
 const cache=path.join(process.env.USERPROFILE,'AppData/Local/ms-playwright'),exe=fs.readdirSync(cache).filter(n=>n.startsWith('chromium_headless_shell-')).sort().reverse().map(n=>path.join(cache,n,'chrome-headless-shell-win64/chrome-headless-shell.exe')).find(p=>fs.existsSync(p));
 const b=await chromium().launch({headless:true,executablePath:exe}),p=await b.newPage({viewport:{width:1280,height:800},deviceScaleFactor:1}),errors=[],checks=[];
 p.on('pageerror',e=>errors.push(e.message));p.on('requestfailed',r=>errors.push(r.url()));p.on('request',r=>{if(!r.url().startsWith('file:')&&!r.url().startsWith('data:'))errors.push(r.url());});
 const app=pathToFileURL(path.join(pkg,'PB07-MATERIALS.html')).href,variants=JSON.parse(fs.readFileSync(path.join(pkg,'UI_VARIANTS.json'),'utf8'));
 try{
 for(const v of variants){
  await p.goto(app+'?state='+v.state+'&lang='+v.lang+'&profile='+v.profile+'&native');await p.evaluate(()=>document.fonts.ready);
  await p.locator('.context-image').evaluateAll(async es=>Promise.all(es.map(e=>e.decode())));
  const buf=await p.locator('#controller').screenshot({animations:'disabled'});assert.ok(buf.equals(fs.readFileSync(path.join(pkg,v.path))),v.path+' renderer');
  assert.equal(crypto.createHash('sha256').update(buf).digest('hex').toUpperCase(),v.sha256);
 }
 checks.push('42 frozen native images remain byte-identical and match relocated package runtime');
 await p.goto(app+'?state=sample');await p.locator('[data-field="sigma"][data-id="MAT-STEEL"]').click();await p.fill('#entry','430');await p.locator('[data-confirm]').click();assert.equal(await p.evaluate(()=>pb07.model.current.sigma),430);
 await p.locator('[data-custom="MAT-ALU"]').click();await p.locator('[data-back]').click();assert.equal(await p.evaluate(()=>pb07.model.selectedId),'MAT-ALU');
 await p.locator('[data-menu]').click();await p.locator('[data-back]').click();assert.equal(await p.evaluate(()=>pb07.model.current.sigma),180);
 checks.push('Frozen package edit and Custom/Preferences return remain operational within RAM scope');
 const review=path.join(pkg,'REVIEW.html');await p.goto(pathToFileURL(review).href);
 const refs=await p.locator('a[href],img[src],script[src],link[href]').evaluateAll(es=>es.map(e=>e.getAttribute('href')||e.getAttribute('src')));
 for(const rel of refs){const u=new URL(rel,pathToFileURL(review));assert.equal(u.protocol,'file:');assert.ok(fs.existsSync(fileURLToPath(u)),rel);}
 await p.locator('img').evaluateAll(async es=>{es.forEach(e=>e.loading='eager');await Promise.all(es.map(e=>e.decode()));});
 await p.locator('#en').click();assert.match(await p.locator('[data-swap="baseline"]').getAttribute('src'),/sources\/previous-en\.png$/);
 await p.locator('#vi').click();await p.setViewportSize({width:1440,height:1000});await p.goto(pathToFileURL(review).href);
 fs.writeFileSync(path.join(assets,'c29-approved-desktop.png'),await p.screenshot({animations:'disabled'}));
 for(const width of [1440,768,390]){await p.setViewportSize({width,height:900});assert.ok(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1));}
 assert.deepEqual(errors,[]);checks.push('Frozen viewer references, language switch, images, responsive layout and zero network/browser errors');
 const result={status:'PASS',date:'2026-11-10',baseline:'PB07-B02',native_images:42,checks,errors,scope:'Design package verification, not product or hardware acceptance'};
 fs.writeFileSync(path.join(assets,'C29_PACKAGE_BROWSER.json'),JSON.stringify(result,null,2)+'\n');process.stdout.write(JSON.stringify(result)+'\n');
 }finally{await b.close();}
})().catch(e=>{console.error(e);process.exit(1);});

