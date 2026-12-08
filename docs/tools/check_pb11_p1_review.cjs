const {chromium}=require('C:/Program Files/WindowsApps/OpenAI.CodexPrimaryRuntime.v26-1105-1297-0_26.1105.1297.0_x64__3k8sg7r9htsxt/dependencies/node/node_modules/playwright');
const fs=require('fs'),path=require('path'),crypto=require('crypto'),{pathToFileURL,fileURLToPath}=require('url');
const docs=path.resolve(process.argv[2]||path.resolve(__dirname,'..')),out=path.join(docs,'drafts/v0.1'),assets=path.join(out,'assets/pb11-p1');
const sha=p=>crypto.createHash('sha256').update(fs.readFileSync(p)).digest('hex').toUpperCase();
const list=p=>fs.readdirSync(p,{withFileTypes:true}).flatMap(e=>e.isDirectory()?list(path.join(p,e.name)):[path.join(p,e.name)]);
(async()=>{
 fs.mkdirSync(assets,{recursive:true});
 const data=JSON.parse(fs.readFileSync(path.join(out,'PB11_P1_REVIEW.json'),'utf8')),failures=[],checks=[],links=new Set(),protected=Object.fromEntries(list(path.join(docs,'approved')).map(p=>[p,sha(p)]));
 const check=(ok,name)=>{if(!ok)failures.push(name);checks.push(name)};
 const browser=await chromium.launch({headless:true,executablePath:'C:/Users/brand/AppData/Local/ms-playwright/chromium_headless_shell-1243/chrome-headless-shell-win64/chrome-headless-shell.exe'});
 try{
 const page=await browser.newPage({viewport:{width:1800,height:1150},deviceScaleFactor:1});
 page.on('pageerror',e=>failures.push(e.message));page.on('request',r=>{if(r.url().startsWith('file:')&&!fileURLToPath(r.url()).toLowerCase().startsWith(docs.toLowerCase()+path.sep))failures.push('Outside docs '+r.url());if(/^https?:/.test(r.url()))failures.push('Unexpected network '+r.url())});
 await page.goto(pathToFileURL(path.join(out,'REVIEW-PB11-P1.html')).href);await page.evaluate(async()=>Promise.all([...document.images].map(im=>im.decode())));
 const collect=async()=>{const refs=await page.locator('a[href]').evaluateAll(es=>es.map(a=>a.href).filter(h=>h.startsWith('file:')));refs.forEach(h=>links.add(h))};
 check(data.actions.length===18&&new Set(data.actions.map(a=>a.id)).size===18,'18-unique-review-items');check(data.fields.length===11&&data.views.length===4,'11-fields-and-four-native-views');
 check(data.force_unit===null&&data.force_per_length_unit===null&&data.global_bdc_offset===null&&!data.persistence_implemented&&!data.hardware_requests_implemented,'no-invented-settings-or-hardware');
 check(sha(path.join(docs,data.source.path))===data.source.sha256,'montage-source-hash');check(sha(path.join(docs,data.manual.path))===data.manual.sha256,'manual-source-hash');
 check(data.source.source_is_montage===true&&data.source.crop_is_css_only===true,'source-limit-is-explicit');
 check(await page.locator('.source-occlusion').isVisible(),'occluded-source-region-marked');
 const nat=await page.locator('.source-focus img').evaluate(im=>[im.naturalWidth,im.naturalHeight]);check(nat[0]===866&&nat[1]===719,'source-native-dimensions');
 await page.selectOption('#source-mode','full');check(!await page.locator('.source-occlusion').isVisible()&&await page.locator('#source-focus').evaluate(e=>e.classList.contains('full')),'full-montage-mode');await page.selectOption('#source-mode','focus');
 await page.evaluate(()=>{document.documentElement.classList.add('capture');fit()});
 for(const v of data.views){
   await page.evaluate(v=>showVariant(v),v);const png=path.join(assets,v.id+'.png');await page.locator('#draft').screenshot({path:png});const b=fs.readFileSync(png);
   check(b.readUInt32BE(16)===1280&&b.readUInt32BE(20)===800,'native-size-'+v.id);
   check(await page.locator('.pref-row').count()===11,'native-rows-'+v.id);
   check(await page.locator('#draft select,#draft input,#draft textarea,#draft [contenteditable=true]').count()===0,'no-unreviewed-input-widgets-'+v.id);
   check(!await page.locator('#draft').textContent().then(t=>/Servo Enable|Đổi cấu hình|DỪNG|STOP/.test(t)),'no-extra-machine-controls-'+v.id);
   const bad=await page.locator('.pref-label,.pref-value,#native-title,#native-top').evaluateAll(es=>es.filter(e=>e.scrollWidth>e.clientWidth+2||e.scrollHeight>e.clientHeight+2).map(e=>e.className+':'+e.textContent));check(bad.length===0,'native-text-fits-'+v.id);if(bad.length)failures.push({view:v.id,overflow:bad});
   check(await page.locator('[data-region="length"] .pref-value').textContent()==='mm','fixed-mm-'+v.id);
   check(await page.locator('[data-region="force"] .pref-value').textContent()==='—'&&await page.locator('[data-region="force-length"] .pref-value').textContent()==='—'&&await page.locator('[data-region="bdc"] .pref-value').textContent()==='— mm','unknown-is-not-default-force-or-zero-'+v.id);
   if(v.state==='unloaded')check(await page.locator('[data-region="language"] .pref-value').textContent()==='—'&&await page.locator('[data-region="axis-display"] .pref-value').textContent()==='—'&&await page.evaluate(()=>sessionPreferences.language===null),'unloaded-not-saved-default-'+v.id);
   await collect();
 }
 await page.evaluate(()=>{document.documentElement.classList.remove('capture');showVariant(data.views[0]);fit()});
 for(const a of data.actions){
   await page.selectOption('#action-choose',a.id);
   const t=await page.locator('#details').textContent();check(t.includes(a.target_rule)&&t.includes(a.data_source)&&t.includes(a.source_does_not_confirm),'contract-'+a.id);
   const rows=await page.locator('tbody tr').evaluateAll((rs,a)=>rs.filter(r=>r.querySelector('[data-pick="'+a.id+'"]')).map(r=>[r.cells[2].textContent,r.cells[3].textContent,r.cells[4].textContent]),a);
   check(rows.length===1&&rows[0][0]===a.target_rule&&rows[0][1]===a.data_source&&rows[0][2]===a.gate,'static-map-'+a.id);await collect();
 }
 const initial=await page.evaluate(()=>JSON.stringify({partContext,force:sessionPreferences.forceUnit,bdc:sessionPreferences.bdcOffset,unit:sessionPreferences.lengthUnit}));
 await page.locator('[data-region="language"]').click();check(await page.locator('#native-title').textContent()==='User preference 1'&&await page.locator('[data-region="language"] .pref-value').textContent()==='EN','language-toggles-native-labels');
 check(await page.evaluate(()=>JSON.stringify({partContext,force:sessionPreferences.forceUnit,bdc:sessionPreferences.bdcOffset,unit:sessionPreferences.lengthUnit}))===initial,'language-preserves-program-and-units');
 await page.locator('[data-region="language"]').focus();await page.keyboard.press('Space');check(await page.locator('[data-region="language"] .pref-value').textContent()==='VI','keyboard-language-toggle');
 for(const f of data.fields.filter(f=>f.mode!=='session-toggle')){
   const old=await page.evaluate(()=>JSON.stringify({sessionPreferences,partContext}));await page.locator('.pref-row[data-region="'+f.element+'"]').click();
   check(await page.evaluate(()=>JSON.stringify({sessionPreferences,partContext}))===old,'readonly-or-route-preserves-data-'+f.element);
 }
 await page.selectOption('#settings-state','unloaded');await page.locator('[data-region="language"]').click();check(await page.evaluate(()=>sessionPreferences.language===null)&&await page.locator('[data-region="language"] .pref-value').textContent()==='—','unloaded-language-change-held');
 await page.selectOption('#settings-state','sample');
 for(const [element,title,href]of [['next','PB11 trang 2','../../references/manuals/cybtouch-v16.pdf#page=17'],['status','PB10','REVIEW-PB10.html'],['menu','Menu → …','REVIEW-NAVIGATION.html'],['materials','PB07','REVIEW-ALL-PAGES.html#materials'],['clean','Lau màn hình','../../references/manuals/cybtouch-v16.pdf#page=12']]){
   const old=await page.evaluate(()=>JSON.stringify({sessionPreferences,partContext}));await page.locator('#draft [data-region="'+element+'"]').click();
   check(await page.locator('#route-demo').isVisible()&&(await page.locator('#route-title').textContent()).includes(title),'route-visible-'+element);
   check(await page.locator('#route-link').getAttribute('href')===href,'route-link-'+element);
   const ctx=JSON.parse(await page.locator('#route-context').textContent());check(ctx.caller==='PB11-P1'&&ctx.partContext.bend===2&&ctx.partContext.dirty===true,'route-context-'+element);
   check(await page.evaluate(()=>JSON.stringify({sessionPreferences,partContext}))===old,'route-preserves-data-'+element);await collect();await page.locator('#route-close').click();
 }
 const before=await page.evaluate(()=>JSON.stringify({partContext,sessionPreferences}));await page.selectOption('#profile','single');check(await page.evaluate(()=>JSON.stringify({partContext,sessionPreferences}))===before,'review-profile-is-not-machine-config');await page.selectOption('#profile','dual');
 await page.locator('#zones').click();check(await page.locator('#draft').evaluate(e=>e.classList.contains('zones')),'zone-toggle');await page.locator('#zones').click();
 for(const width of [1600,800,390]){await page.setViewportSize({width,height:1150});for(const mode of ['focus','full']){await page.selectOption('#source-mode',mode);for(const v of data.views){await page.evaluate(v=>showVariant(v),v);check(!await page.evaluate(()=>document.documentElement.scrollWidth>innerWidth+1),'viewport-'+width+'-'+mode+'-'+v.id)}}}
 await page.setViewportSize({width:1800,height:1150});await page.selectOption('#source-mode','focus');await page.selectOption('#profile','dual');await page.evaluate(()=>showVariant(data.views[0]));await page.selectOption('#action-choose','UF05');await page.locator('.compare').screenshot({path:path.join(assets,'comparison.png')});
 for(const h of links)check(fs.existsSync(fileURLToPath(h)),'file-link-'+fileURLToPath(h).split(path.sep).pop());
 const authority=fs.readFileSync(path.join(docs,'APPROVALS.md'),'utf8').split('<!-- APPROVAL_REGISTRY -->')[1],reg=JSON.parse(authority.slice(authority.indexOf('{'),authority.lastIndexOf('}')+1)),parent=reg.screens.find(e=>e.id==='PB11');
 const p1=reg.screens.find(e=>e.id==='PB11-P1');check(parent.layout==='APPROVED'&&parent.functions==='APPROVED'&&p1?.baseline_id==='PB11-P1-B01'&&p1.layout==='APPROVED','page1-C19-and-explicit-C20-group-approval');
 for(const[p,h]of Object.entries(protected))if(sha(p)!==h)failures.push('Approved package changed: '+p);checks.push('all-'+Object.keys(protected).length+'-approved-files-unchanged');
 const native=data.views.map(v=>({id:v.id,path:v.id+'.png',sha256:sha(path.join(assets,v.id+'.png'))}));
 const result={status:failures.length?'FAIL':'PASS',documentation_only:true,product_or_vendor_or_hardware_tests:false,page_id:'PB11-P1',actions:18,fields:11,native_variants:4,source_limit:'montage with explicit occlusion',checks,links_checked:links.size,approved_files_unchanged:Object.keys(protected).length,native,failures};fs.writeFileSync(path.join(assets,'VALIDATION.json'),JSON.stringify(result,null,2));
 if(process.argv[3]){fs.mkdirSync(process.argv[3],{recursive:true});fs.copyFileSync(path.join(assets,'comparison.png'),path.join(process.argv[3],'PB11-P1-comparison.png'));fs.copyFileSync(path.join(assets,'sample-vi.png'),path.join(process.argv[3],'PB11-P1-native-1280x800.png'))}
 console.log(JSON.stringify({status:result.status,checks:checks.length,native_variants:4,links:links.size,approved_files_unchanged:result.approved_files_unchanged,failures}));if(failures.length)process.exitCode=1;
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
