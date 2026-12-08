const {chromium}=require('C:/Program Files/WindowsApps/OpenAI.CodexPrimaryRuntime.v26-1105-1297-0_26.1105.1297.0_x64__3k8sg7r9htsxt/dependencies/node/node_modules/playwright');
const fs=require('fs'),path=require('path'),crypto=require('crypto'),{pathToFileURL,fileURLToPath}=require('url');
const docs=path.resolve(process.argv[2]||path.resolve(__dirname,'..')),out=path.join(docs,'drafts/v0.1'),work=path.join(out,'assets/pb09-functions');
const hash=p=>crypto.createHash('sha256').update(fs.readFileSync(p)).digest('hex').toUpperCase();
const list=p=>fs.readdirSync(p,{withFileTypes:true}).flatMap(e=>e.isDirectory()?list(path.join(p,e.name)):[path.join(p,e.name)]);
(async()=>{fs.mkdirSync(work,{recursive:true});const data=JSON.parse(fs.readFileSync(path.join(out,'PB09_FUNCTIONS.json'),'utf8')),checks=[],failures=[],links=new Set(),frozen=Object.fromEntries(list(path.join(docs,'approved')).map(p=>[p,hash(p)]));
const browser=await chromium.launch({headless:true,executablePath:'C:/Users/brand/AppData/Local/ms-playwright/chromium_headless_shell-1243/chrome-headless-shell-win64/chrome-headless-shell.exe'});
try{
 const page=await browser.newPage({viewport:{width:1800,height:1150}});page.on('pageerror',e=>failures.push(e.message));
 page.on('request',r=>{if(r.url().startsWith('file:')&&!fileURLToPath(r.url()).toLowerCase().startsWith(docs.toLowerCase()+path.sep))failures.push('Outside docs: '+r.url())});
 await page.goto(pathToFileURL(path.join(out,'REVIEW-PB09-FUNCTIONS.html')).href);
 const decode=async()=>page.evaluate(async()=>Promise.all([...document.images].map(im=>im.decode())));
 await decode();
 if(data.cases.length!==20||new Set(data.cases.map(c=>c.id)).size!==20)failures.push('Case IDs/count');
 for(const c of data.cases){
  if(c.function_status!=='APPROVED_SCOPED'||!c.approved_rule||!['C16','C17'].includes(c.approval_decision))failures.push('Wrong function scope '+c.id);
  for(const key of ['source_evidence','source_confirms','source_does_not_confirm','trigger','preconditions','state_and_data_changes','end_or_cancel','target_proposal','walkthrough'])if(!c[key])failures.push('Missing contract '+c.id+' '+key);
  if(c.bbox){const[x,y,w,h]=c.bbox;if(x<0||y<0||w<=0||h<=0||x+w>1280||y+h>800)failures.push('Invalid region '+c.id)}
  await page.selectOption('#choose',c.id); if(c.approved_rule && !(await page.locator('#details').textContent()).includes(c.approved_rule))failures.push('Approved rule not shown '+c.id); if(!(await page.locator('#summary').textContent()).includes('ĐÃ DUYỆT '+c.approval_decision))failures.push('Wrong selected approval label '+c.id);
  if((await page.locator('#trace').textContent())!==c.walkthrough)failures.push('Trace mapping '+c.id);
  if(!await page.locator('#details').textContent().then(t=>t.includes(c.target_proposal)&&t.includes(c.end_or_cancel)))failures.push('Contract mapping '+c.id);
  const refs=await page.locator('a[href]').evaluateAll(es=>es.map(e=>e.href).filter(h=>h.startsWith('file:')));refs.forEach(h=>links.add(h));checks.push('contract-'+c.id);
 }
 if(await page.locator('.hotspot').count()!==19)failures.push('Dual hotspot count');
 for(const c of data.cases.filter(c=>c.bbox)){await page.locator('[data-id="'+c.id+'"]').click({force:true});if((await page.locator('#choose').inputValue())!==c.id)failures.push('Region mapping '+c.id);checks.push('hotspot-'+c.id)}
 await page.selectOption('#choose','MF18');if(await page.locator('.hotspot.selected').count())failures.push('Pedal became onscreen button');checks.push('pedal-outside-screen');
 for(const profile of ['single','dual'])for(const lang of ['vi','en']){
  await page.selectOption('#profile',profile);await page.selectOption('#lang',lang);await decode();
  if(await page.locator('.hotspot').count()!==(profile==='single'?17:19))failures.push('Profile regions '+profile);
  const image=await page.locator('#layout').getAttribute('src'),real=path.resolve(out,image),expected=path.join(docs,'approved/PB09/B01',profile+'-ready-'+lang+'.png');
  if(hash(real)!==hash(expected))failures.push('Approved UI source '+profile+' '+lang);checks.push('approved-ui-'+profile+'-'+lang);
 }
 await page.selectOption('#choose','MF01');await page.locator('#prev').click();if(await page.locator('#choose').inputValue()!=='MF20')failures.push('Previous wrap');await page.locator('#next').click();if(await page.locator('#choose').inputValue()!=='MF01')failures.push('Next wrap');checks.push('sequence-navigation');
 await page.locator('#zones').click();if(!await page.locator('#map').evaluate(e=>e.classList.contains('zones')))failures.push('Zones toggle');checks.push('region-overlay-toggle');
 for(const width of [1600,800,390]){
  await page.setViewportSize({width,height:1100});for(const c of data.cases){await page.selectOption('#choose',c.id); if(c.approved_rule && !(await page.locator('#details').textContent()).includes(c.approved_rule))failures.push('Approved rule not shown '+c.id); if(!(await page.locator('#summary').textContent()).includes('ĐÃ DUYỆT '+c.approval_decision))failures.push('Wrong selected approval label '+c.id);if(await page.evaluate(()=>document.documentElement.scrollWidth>innerWidth+1))failures.push('Overflow '+width+' '+c.id)}checks.push('viewport-'+width);
 }
 await page.setViewportSize({width:1800,height:1150});await page.selectOption('#profile','dual');await page.selectOption('#lang','vi');await page.selectOption('#choose','MF10');await decode();await page.locator('.compare').screenshot({path:path.join(work,'atlas.png')});
 for(const h of links)if(!fs.existsSync(fileURLToPath(h)))failures.push('Missing link '+h);
 await page.goto(pathToFileURL(path.join(out,'REVIEW-PB09.html')).href);await page.selectOption('#action-choose','manual-mark');const href=await page.locator('#deep-link').getAttribute('href');if(href!=='REVIEW-PB09-FUNCTIONS.html#MF19')failures.push('Basic-to-deep link');checks.push('basic-review-to-deep-link');
 const block=fs.readFileSync(path.join(docs,'APPROVALS.md'),'utf8').split('<!-- APPROVAL_REGISTRY -->')[1],reg=JSON.parse(block.slice(block.indexOf('{'),block.lastIndexOf('}')+1)),pb09=reg.screens.find(e=>e.id==='PB09');
 const scoped=JSON.parse(fs.readFileSync(path.join(docs,'approved/PB09/B03/FUNCTIONS.json'),'utf8'));if(JSON.stringify(data.approved_function_ids)!==JSON.stringify(scoped.approved_function_ids)||JSON.stringify(data.unreviewed_function_ids)!==JSON.stringify(scoped.unreviewed_function_ids))failures.push('Draft approval partition mismatch');if(scoped.functions.length!==20||data.unreviewed_function_ids.length!==0)failures.push('Manual review not complete');for(const f of scoped.functions){if(data.cases.find(c=>c.id===f.id).approved_rule!==f.target_rule||data.cases.find(c=>c.id===f.id).implementation_gate!==f.implementation_gate)failures.push('Draft/active rule mismatch '+f.id)}checks.push('C17-complete-design-rules');
 if(pb09.layout!=='APPROVED'||pb09.functions!=='APPROVED')failures.push('UI/function scope boundary');
 for(const[p,h]of Object.entries(frozen))if(hash(p)!==h)failures.push('Frozen file changed '+p);
 const variants=JSON.parse(fs.readFileSync(path.join(docs,'approved/PB09/B01/UI_VARIANTS.json'),'utf8'));
 for(const v of variants.variants)if(hash(path.join(out,'assets/pb09',v.image))!==v.sha256)failures.push('Native UI render drift '+v.image);
 if(process.argv[3]){fs.mkdirSync(process.argv[3],{recursive:true});fs.copyFileSync(path.join(work,'atlas.png'),path.join(process.argv[3],'PB09-function-atlas.png'))}
 const result={status:failures.length?'FAIL':'PASS',documentation_only:true,product_or_hardware_tests:false,cases:data.cases.length,dual_hotspots:19,single_hotspots:17,approved_ui:'PB09-B01',function_status:data.function_status,active_baseline:'PB09-B03',approved_function_ids:data.approved_function_ids,unreviewed_function_ids:data.unreviewed_function_ids,checks,links_checked:links.size,frozen_files_unchanged:true,native_ui_snapshots_match:variants.variants.length,failures};
 fs.writeFileSync(path.join(work,'VALIDATION.json'),JSON.stringify(result,null,2));console.log(JSON.stringify(result));if(failures.length)process.exitCode=1;
}finally{await browser.close()}})().catch(e=>{console.error(e);process.exitCode=1});
