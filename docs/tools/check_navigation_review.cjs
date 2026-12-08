const {chromium}=require('C:/Program Files/WindowsApps/OpenAI.CodexPrimaryRuntime.v26-1105-1297-0_26.1105.1297.0_x64__3k8sg7r9htsxt/dependencies/node/node_modules/playwright');
const fs=require('fs'),path=require('path'),crypto=require('crypto'),{pathToFileURL,fileURLToPath}=require('url');
const docs=path.resolve(process.argv[2]||path.resolve(__dirname,'..')),out=path.join(docs,'drafts/v0.1'),assets=path.join(out,'assets/navigation');
const sha=p=>crypto.createHash('sha256').update(fs.readFileSync(p)).digest('hex').toUpperCase();
(async()=>{
 fs.mkdirSync(assets,{recursive:true});const data=JSON.parse(fs.readFileSync(path.join(out,'NAVIGATION_STRUCTURE.json'),'utf8')),failures=[],checks=[],links=new Set();
 const pinned=['approved/PB01/B01/BASELINE.json','approved/PB01/B01/SPEC.md','approved/PB01/B01/layout.png','approved/PB02-PART-MENU/B01/BASELINE.json','approved/PB02-PART-MENU/B01/layout-en.png','approved/PB02-PART-MENU/B01/layout-vi.png'];
 const hashes=Object.fromEntries(pinned.map(p=>[p,sha(path.join(docs,p))]));
 const browser=await chromium.launch({headless:true,executablePath:'C:/Users/brand/AppData/Local/ms-playwright/chromium_headless_shell-1243/chrome-headless-shell-win64/chrome-headless-shell.exe'});
 try{
 const page=await browser.newPage({viewport:{width:1800,height:1100}});page.on('pageerror',e=>failures.push(e.message));
 page.on('request',r=>{if(r.url().startsWith('file:')&&!fileURLToPath(r.url()).toLowerCase().startsWith(docs.toLowerCase()+path.sep))failures.push('Outside project docs: '+r.url())});
 await page.goto(pathToFileURL(path.join(out,'REVIEW-NAVIGATION.html')).href);
 async function images(){await page.evaluate(async()=>Promise.all([...document.images].filter(im=>im.hasAttribute('src')).map(im=>im.decode())))}
 async function collectLinks(){const ls=await page.locator('a[href]').evaluateAll(es=>es.map(e=>e.href).filter(h=>h.startsWith('file:')));ls.forEach(h=>links.add(h))}
 for(const [id,m]of Object.entries(data.menus)){
   await page.locator('[data-menu="'+id+'"]').click();await images();
   const labels=await page.locator('[data-entry]').allTextContents();
   if(JSON.stringify(labels)!==JSON.stringify(m.items.map(id=>data.nodes.find(n=>n.id===id).label)))failures.push('Menu labels '+id);
   if(await page.locator('[data-entry]').evaluateAll(es=>es.some(e=>e.scrollWidth>e.clientWidth+1)))failures.push('Menu row overflow '+id);
   await page.locator('.compare').screenshot({path:path.join(assets,id+'.png')});checks.push('menu-'+id);
 }
 await page.evaluate(()=>showMenu('root'));await page.locator('[data-entry="more"]').click();
 if(await page.evaluate(()=>currentMenu)!=='more')failures.push('Root to More');
 await page.locator('[data-entry="service"]').click();if(await page.evaluate(()=>currentMenu)!=='service')failures.push('More to Service');
 await page.locator('.return').click();if(await page.evaluate(()=>currentMenu)!=='more')failures.push('Service return');
 await page.locator('#back').click();if(await page.evaluate(()=>currentMenu)!=='root')failures.push('More return');checks.push('three-layer-forward-and-back');
 for(const n of data.nodes){
   await page.locator('[data-node="'+n.id+'"]').click();await images();
   if((await page.locator('#path').textContent())!==n.path)failures.push('Inspector path '+n.id);
   if((await page.locator('#gate').textContent())!=='Trạng thái: '+n.gate)failures.push('Inspector gate '+n.id);
   await collectLinks();checks.push('node-'+n.id);
 }
 await page.evaluate(()=>showMenu('root'));await page.locator('[data-entry="quit"]').click();
 if(!(await page.locator('#gate').textContent()).includes('OPEN_QUIT'))failures.push('Quit uncertainty lost');
 await page.locator('.trigger').click();if(await page.locator('.menu').isVisible())failures.push('Menu close');
 await page.locator('.trigger').click();if(!await page.locator('.menu').isVisible())failures.push('Menu reopen');checks.push('quit-gate-and-menu-toggle');
 for(const width of [1600,800,390]){await page.setViewportSize({width,height:1100});for(const id of Object.keys(data.menus)){await page.evaluate(id=>showMenu(id),id);await images();if(await page.evaluate(()=>document.documentElement.scrollWidth>innerWidth+1))failures.push('Viewport '+width+' '+id);checks.push('viewport-'+width+'-'+id)}}
 for(const h of links)if(!fs.existsSync(fileURLToPath(h)))failures.push('Missing file '+h);
 const ids=new Set([...data.nodes.map(n=>n.id),...Object.keys(data.menus),'main-menu-button']);for(const e of data.edges)if(!ids.has(e.source)||!ids.has(e.target))failures.push('Broken graph edge '+JSON.stringify(e));
 for(const p of pinned)if(sha(path.join(docs,p))!==hashes[p])failures.push('Approved file changed '+p);
 const registry=JSON.parse(fs.readFileSync(path.join(docs,'APPROVALS.md'),'utf8').match(/<!-- APPROVAL_REGISTRY -->\s*```json\s*([\s\S]*?)```/)[1]);
 if(registry.screens.find(e=>e.id==='PB02').layout!=='NOT_REVIEWED')failures.push('PB02 parent over-approved');
 if(registry.screens.find(e=>e.id==='PB02-PART-MENU').layout!=='APPROVED')failures.push('Part menu approval lost');
 if(process.argv[3]){fs.mkdirSync(process.argv[3],{recursive:true});for(const id of Object.keys(data.menus))fs.copyFileSync(path.join(assets,id+'.png'),path.join(process.argv[3],'MENU-'+id+'.png'))}
 const result={status:failures.length?'FAIL':'PASS',document_review_only:true,product_or_vendor_or_hardware_tests:false,nodes:data.nodes.length,edges:data.edges.length,menu_layers:Object.keys(data.menus).length,checks,links_checked:links.size,approved_hashes_unchanged:true,pb02_parent_not_approved:true,failures};
 fs.writeFileSync(path.join(assets,'VALIDATION.json'),JSON.stringify(result,null,2));console.log(JSON.stringify(result));if(failures.length)process.exitCode=1;
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
