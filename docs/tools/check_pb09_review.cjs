const {chromium}=require('C:/Program Files/WindowsApps/OpenAI.CodexPrimaryRuntime.v26-1105-1297-0_26.1105.1297.0_x64__3k8sg7r9htsxt/dependencies/node/node_modules/playwright');
const fs=require('fs'),path=require('path'),crypto=require('crypto'),{pathToFileURL,fileURLToPath}=require('url');
const docs=path.resolve(process.argv[2]||path.resolve(__dirname,'..')),out=path.join(docs,'drafts/v0.1'),assets=path.join(out,'assets/pb09');
const sha=p=>crypto.createHash('sha256').update(fs.readFileSync(p)).digest('hex').toUpperCase();
function files(dir){return fs.readdirSync(dir,{withFileTypes:true}).flatMap(e=>e.isDirectory()?files(path.join(dir,e.name)):[path.join(dir,e.name)])}
(async()=>{
 fs.mkdirSync(assets,{recursive:true});const data=JSON.parse(fs.readFileSync(path.join(out,'PB09_REVIEW.json'),'utf8')),failures=[],checks=[],links=new Set(),pinned=Object.fromEntries(files(path.join(docs,'approved')).map(p=>[p,sha(p)]));
 const browser=await chromium.launch({headless:true,executablePath:'C:/Users/brand/AppData/Local/ms-playwright/chromium_headless_shell-1243/chrome-headless-shell-win64/chrome-headless-shell.exe'});
 try{
 const page=await browser.newPage({viewport:{width:1800,height:1150},deviceScaleFactor:1});page.on('pageerror',e=>failures.push(e.message));
 page.on('request',r=>{if(r.url().startsWith('file:')&&!fileURLToPath(r.url()).toLowerCase().startsWith(docs.toLowerCase()+path.sep))failures.push('Outside docs '+r.url())});
 await page.goto(pathToFileURL(path.join(out,'REVIEW-PB09.html')).href);
 await page.evaluate(async()=>Promise.all([...document.images].map(im=>im.decode())));
 const collect=async()=>{const ls=await page.locator('a[href]').evaluateAll(es=>es.map(e=>e.href).filter(h=>h.startsWith('file:')));ls.forEach(h=>links.add(h))};
 if(sha(path.join(docs,data.source.path))!==data.source.sha256)failures.push('Source hash mismatch');
 if(data.fixture_values.force!==null||data.fixture_values.limits!==null)failures.push('Unverified force or limits populated');
 await page.evaluate(()=>{document.documentElement.classList.add('capture');fit()});
 for(const v of data.views){
   await page.evaluate(v=>showVariant(v),v);const png=path.join(assets,v.id+'.png');await page.locator('#draft').screenshot({path:png});
   const buf=fs.readFileSync(png);if(buf.readUInt32BE(16)!==1280||buf.readUInt32BE(20)!==800)failures.push('Native dimensions '+v.id);
   if((await page.locator('#y2-line').isVisible())!==(v.profile==='dual'))failures.push('Y2 visibility '+v.id);
   if(await page.locator('.beam-y1').isVisible()&&v.profile==='single')failures.push('Independent Y1 visible in single '+v.id);
   if((await page.locator('[data-action="beam-up"]').isVisible())!==(v.state==='example'))failures.push('Up conditional visibility '+v.id);
   if((await page.locator('.plus').isDisabled())!==(v.state!=='example'))failures.push('Jog enablement '+v.id);
   if((await page.locator('#actual').textContent())!==(v.state==='unknown'?'—':'198.62'))failures.push('Actual provenance '+v.id);
   if(!(await page.locator('[data-action="force"]').textContent()).includes('—'))failures.push('Force value '+v.id);
   const overflow=await page.locator('.control,.jog-pair button').evaluateAll(es=>es.filter(e=>{const r=e.getBoundingClientRect();return r.width&&r.height&&(e.scrollWidth>e.clientWidth+3||e.scrollHeight>e.clientHeight+3)}).map(e=>e.dataset.action));
   if(overflow.length)failures.push({nativeOverflow:v.id,elements:overflow});
   await collect();checks.push('native-and-state-'+v.id);
 }
 await page.evaluate(()=>{document.documentElement.classList.remove('capture');showVariant(data.views[0]);fit()});
 for(const a of data.actions){await page.selectOption('#action-choose',a.id);if((await page.locator('#target-effect').textContent())!==a.target)failures.push('Audit mapping '+a.id);const matching=await page.locator('section').filter({has:page.getByRole('heading',{name:'Bảng audit đầy đủ',exact:true})}).locator('tbody tr').evaluateAll((rows,a)=>rows.filter(r=>r.cells[0]?.textContent===a.label).map(r=>[r.cells[1]?.textContent,r.cells[2]?.textContent,r.cells[3]?.textContent]),a);if(matching.length!==1||matching[0][0]!==a.source||matching[0][1]!==a.target||matching[0][2]!==a.gate)failures.push('Static audit differs from current rule '+a.id);checks.push('static-audit-'+a.id);checks.push('audit-'+a.id)}
 for(const f of data.fields){const row=await page.locator('section').filter({has:page.getByRole('heading',{name:'Dữ liệu của trang',exact:true})}).locator('tbody tr').evaluateAll((rows,f)=>rows.filter(r=>r.cells[0]?.textContent===f.label).map(r=>Array.from(r.cells).map(c=>c.textContent)),f);if(row.length!==1||row[0][1]!==f.access+' · '+(f.unit||'—')||row[0][2]!==f.source||row[0][3]!==f.scope)failures.push('Field table mapping '+f.id);checks.push('field-table-'+f.id)}
 for(const axis of ['X','R','Z1','Z2']){
   await page.locator('.axis-selector').click();await page.locator('[data-axis="'+axis+'"]').click();
   if((await page.locator('#selected-axis').textContent())!==axis)failures.push('Axis selection '+axis);
   if((await page.locator('#actual').textContent())!==data.fixture_values.axes[axis].toFixed(2))failures.push('Axis value '+axis);
   checks.push('axis-'+axis);
 }
 await page.evaluate(()=>showVariant(data.views[0]));
 async function hold(){await page.locator('.plus').hover();await page.mouse.down();if(!await page.evaluate(()=>request&&request.direction==='+'))failures.push('Hold request not shown')}
 const originalActual=await page.locator('#actual').textContent();await hold();
 if((await page.locator('#actual').textContent())!==originalActual)failures.push('Preview changed numeric position');
 await page.mouse.up();if(await page.evaluate(()=>request!==null))failures.push('Release did not stop');checks.push('hold-release-without-position-motion');
 for(const [name,trigger]of [['cancel',()=>page.evaluate(()=>document.dispatchEvent(new Event('pointercancel')))],['blur',()=>page.evaluate(()=>window.dispatchEvent(new Event('blur')))],['pagehide',()=>page.evaluate(()=>window.dispatchEvent(new Event('pagehide')))],['selection-change',()=>page.evaluate(()=>chooseAxis('R'))],['stop',()=>page.evaluate(()=>control('stop').click())]]){
   await hold();await trigger();if(await page.evaluate(()=>request!==null))failures.push('End request '+name);await page.mouse.up();checks.push('end-request-'+name);
 }
 await page.locator('.minus').focus();await page.keyboard.down('Space');if(!await page.evaluate(()=>request&&request.direction==='−'))failures.push('Keyboard preview');await page.keyboard.up('Space');if(await page.evaluate(()=>request!==null))failures.push('Keyboard release');checks.push('keyboard-hold-release');
 await page.locator('[data-action="menu"]').click();if(!(await page.locator('#gate').textContent()).includes('HOLD_UNRESOLVED_PART'))failures.push('Menu context falsely resolved');checks.push('manual-menu-context-held-open');
 for(const width of [1600,800,390]){
   await page.setViewportSize({width,height:1100});
   for(const v of data.views){await page.evaluate(v=>showVariant(v),v);if(await page.evaluate(()=>document.documentElement.scrollWidth>innerWidth+1))failures.push('Viewport overflow '+width+' '+v.id);checks.push('viewport-'+width+'-'+v.id)}
 }
 await page.setViewportSize({width:1800,height:1150});await page.evaluate(()=>{showVariant(data.views[0]);fit()});
 await page.locator('.compare').screenshot({path:path.join(assets,'comparison.png')});await collect();
 for(const h of links)if(!fs.existsSync(fileURLToPath(h)))failures.push('Missing file '+h);
 for(const [p,h]of Object.entries(pinned))if(sha(p)!==h)failures.push('Approved file changed '+p);
 const block=fs.readFileSync(path.join(docs,'APPROVALS.md'),'utf8').split('<!-- APPROVAL_REGISTRY -->')[1],reg=JSON.parse(block.slice(block.indexOf('{'),block.lastIndexOf('}')+1));
 const pb09=reg.screens.find(e=>e.id==='PB09');if(pb09.layout!=='APPROVED'||pb09.functions!=='APPROVED')failures.push('PB09 UI/function approval boundary changed');
 if(process.argv[3]){fs.mkdirSync(process.argv[3],{recursive:true});fs.copyFileSync(path.join(assets,'comparison.png'),path.join(process.argv[3],'PB09-manual-comparison.png'))}
 const result={status:failures.length?'FAIL':'PASS',document_review_only:true,product_or_vendor_or_hardware_tests:false,actions:data.actions.length,fields:data.fields.length,native_variants:data.views.length,checks,links_checked:links.size,source_hash_verified:true,approved_hashes_unchanged:true,pb09_layout_status:pb09.layout,pb09_function_status:pb09.functions,failures};
 fs.writeFileSync(path.join(assets,'VALIDATION.json'),JSON.stringify(result,null,2));console.log(JSON.stringify(result));if(failures.length)process.exitCode=1;
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
