const {chromium}=require('C:/Program Files/WindowsApps/OpenAI.CodexPrimaryRuntime.v26-1105-1297-0_26.1105.1297.0_x64__3k8sg7r9htsxt/dependencies/node/node_modules/playwright');
const fs=require('fs'),path=require('path'),crypto=require('crypto'),{pathToFileURL,fileURLToPath}=require('url');
const docs=path.resolve(process.argv[2]||path.resolve(__dirname,'..')),out=path.join(docs,'drafts/v0.1'),assets=path.join(out,'assets/pb10');
const sha=p=>crypto.createHash('sha256').update(fs.readFileSync(p)).digest('hex').toUpperCase();
const list=p=>fs.readdirSync(p,{withFileTypes:true}).flatMap(e=>e.isDirectory()?list(path.join(p,e.name)):[path.join(p,e.name)]);
(async()=>{
 fs.mkdirSync(assets,{recursive:true});
 const data=JSON.parse(fs.readFileSync(path.join(out,'PB10_REVIEW.json'),'utf8')),checks=[],failures=[],links=new Set(),frozen=Object.fromEntries(list(path.join(docs,'approved')).map(p=>[p,sha(p)]));
 const check=(ok,name)=>{if(!ok)failures.push(name);checks.push(name)};
 const browser=await chromium.launch({headless:true,executablePath:'C:/Users/brand/AppData/Local/ms-playwright/chromium_headless_shell-1243/chrome-headless-shell-win64/chrome-headless-shell.exe'});
 try{
 const page=await browser.newPage({viewport:{width:1800,height:1150},deviceScaleFactor:1});
 page.on('pageerror',e=>failures.push(e.message));page.on('request',r=>{if(r.url().startsWith('file:')&&!fileURLToPath(r.url()).toLowerCase().startsWith(docs.toLowerCase()+path.sep))failures.push('Outside project docs '+r.url());if(/^https?:/.test(r.url()))failures.push('Unexpected network '+r.url())});
 await page.goto(pathToFileURL(path.join(out,'REVIEW-PB10.html')).href);await page.evaluate(async()=>Promise.all([...document.images].map(im=>im.decode())));
 check(data.actions.length===18&&new Set(data.actions.map(a=>a.id)).size===18,'18-unique-review-items');
 check(data.views.length===12,'12-native-variants');
 check(data.mapped_hardware_channels.length===0&&data.limits===null&&data.axis_tolerance===null&&data.io_supply===null&&data.io_overload===null,'no-invented-hardware-configuration');
 check(sha(path.join(docs,'references/manuals/cybtouch-v16.pdf'))===data.source_manual_sha256,'manual-source-hash');
 for(const s of data.sources)check(sha(path.join(docs,s.path))===s.sha256,'source-'+s.path.split('/').pop());
 const collect=async()=>{const refs=await page.locator('a[href]').evaluateAll(es=>es.map(a=>a.href).filter(h=>h.startsWith('file:')));refs.forEach(h=>links.add(h))};
 await page.evaluate(()=>{document.documentElement.classList.add('capture');fit()});
 for(const v of data.views){
   await page.evaluate(v=>showVariant(v),v);const p=path.join(assets,v.id+'.png');await page.locator('#draft').screenshot({path:p});
   const b=fs.readFileSync(p);check(b.readUInt32BE(16)===1280&&b.readUInt32BE(20)===800,'native-dimensions-'+v.id);
   const axes=await page.locator('.axis-name').allTextContents();check(JSON.stringify(axes)===JSON.stringify(v.profile==='dual'?['Y1','Y2','X','R','Z1','Z2']:['Y','X','R','Z1','Z2']),'axis-profile-'+v.id);
   check(await page.locator('#draft input,#draft select,#draft [contenteditable=true]').count()===0,'readonly-data-'+v.id);
   check(await page.locator('.scope').isDisabled()&&await page.locator('.beam').isDisabled(),'separate-deferred-trace-buttons-'+v.id);
   const bad=await page.locator('.ioname,.iocode,.bitvalue,.axis-name,.axis-target,.axis-actual,.axis-state,.analogrow span,.supply,.overload,#native-phase').evaluateAll(es=>es.filter(e=>e.scrollWidth>e.clientWidth+2||e.scrollHeight>e.clientHeight+2).map(e=>e.className+':'+e.textContent));check(bad.length===0,'native-text-fits-'+v.id);if(bad.length)failures.push({variant:v.id,overflow:bad});
   check((await page.locator('.supply b').textContent())==='—'&&(await page.locator('.overload b').textContent())==='—','unmapped-indicators-'+v.id);
   if(v.state==='unknown'){
     check((await page.locator('.axis-target,.axis-actual').allTextContents()).every(t=>t==='—'),'unknown-is-not-zero-'+v.id);
     check((await page.locator('.bitvalue').allTextContents()).every(t=>t==='?'),'unknown-is-not-OFF-'+v.id);
   }
   if(v.state==='mixed')check(await page.locator('.axis-state.moving').count()===1&&await page.locator('.axis-state.out').count()===1&&await page.locator('.axis-state.unknown').count()===1,'distinct-labelled-states-'+v.id);
   await collect();
 }
 await page.evaluate(()=>{document.documentElement.classList.remove('capture');showVariant(data.views[0]);fit()});
 for(const a of data.actions){
   await page.selectOption('#action-choose',a.id);
   check((await page.locator('#details').textContent()).includes(a.target_rule)&&(await page.locator('#details').textContent()).includes(a.source_does_not_confirm),'contract-'+a.id);
   const row=await page.locator('tbody tr').evaluateAll((rs,a)=>rs.filter(r=>r.querySelector('[data-pick="'+a.id+'"]')).map(r=>[r.cells[2].textContent,r.cells[3].textContent]),a);
   check(row.length===1&&row[0][0]===a.target_rule&&row[0][1]===a.gate,'static-map-'+a.id);await collect();
 }
 await page.selectOption('#source','1');await page.locator('#source-image').evaluate(im=>im.decode());check((await page.locator('#source-image').getAttribute('src')).endsWith('xref-00113.png'),'alternate-source-status');await collect();await page.selectOption('#source','0');
 await page.selectOption('#state','mixed');await page.locator('.axis-state.moving').click();check(await page.locator('#action-choose').inputValue()==='SF10','axis-state-click-after-render');
 const before=await page.evaluate(()=>JSON.stringify({inputs:data.inputs,outputs:data.outputs,contexts}));await page.locator('#in-rows .bit').first().click();await page.locator('#out-rows .bit').first().click();check(await page.evaluate(()=>JSON.stringify({inputs:data.inputs,outputs:data.outputs,contexts}))===before,'io-click-does-not-toggle-or-edit');
 for(const caller of ['PB09','PB01']){
   await page.selectOption('#caller',caller);await page.selectOption('#state','unknown');
   const old=await page.evaluate(()=>JSON.stringify({axes:document.getElementById('axis-rows').innerHTML,bits:document.getElementById('in-rows').innerHTML,context:contexts}));
   await page.locator('#stop').click();
   check((await page.locator('#native-phase').textContent()).includes('chưa có xác nhận'),'stop-unknown-awaits-feedback-'+caller);
   check(await page.evaluate(()=>JSON.stringify({axes:document.getElementById('axis-rows').innerHTML,bits:document.getElementById('in-rows').innerHTML,context:contexts}))===old,'stop-does-not-invent-feedback-'+caller);
   await page.locator('#back').click();check(await page.locator('#return-demo').isVisible(),'return-visible-'+caller);
   const context=JSON.parse(await page.locator('#return-context').textContent());check(context.page===caller&&context.part==='DEMO-3MM'&&context.bend===2&&context.dirty===true,'caller-context-preserved-'+caller);
   check((await page.locator('#return-link').getAttribute('href'))===(caller==='PB09'?'REVIEW-PB09.html':'REVIEW-MAINPAGE.html'),'return-link-'+caller);await collect();await page.locator('#return-close').click();check(!await page.locator('#return-demo').isVisible(),'return-close-'+caller);
 }
 await page.locator('#zones').click();check(await page.locator('#draft').evaluate(e=>e.classList.contains('zones')),'region-toggle');await page.locator('#zones').click();
 for(const width of [1600,800,390]){await page.setViewportSize({width,height:1150});for(const v of data.views){await page.evaluate(v=>showVariant(v),v);check(!await page.evaluate(()=>document.documentElement.scrollWidth>innerWidth+1),'viewport-'+width+'-'+v.id)}}
 await page.setViewportSize({width:1800,height:1150});await page.selectOption('#caller','PB09');await page.evaluate(()=>showVariant(data.views[0]));await page.selectOption('#action-choose','SF09');await page.evaluate(()=>fit());
 await page.locator('.compare').screenshot({path:path.join(assets,'comparison.png')});
 for(const h of links)check(fs.existsSync(fileURLToPath(h)),'link-'+fileURLToPath(h).split(path.sep).pop());
 const authority=fs.readFileSync(path.join(docs,'APPROVALS.md'),'utf8').split('<!-- APPROVAL_REGISTRY -->')[1],reg=JSON.parse(authority.slice(authority.indexOf('{'),authority.lastIndexOf('}')+1)),entry=reg.screens.find(e=>e.id==='PB10');
 check(entry.layout==='APPROVED'&&entry.functions==='APPROVED'&&entry.baseline_id==='PB10-B01','PB10-C18-approved-scope');const active=JSON.parse(fs.readFileSync(path.join(docs,'approved/PB10/B01/FUNCTIONS.json'),'utf8'));check(active.functions.length===18&&active.unreviewed_function_ids.length===0&&data.data_contract_status==='APPROVED_SOURCE_SEMANTICS_UNVERIFIED_MAPPING','C18-complete-functions-and-source-semantics');for(const f of active.functions){const a=data.actions.find(a=>a.id===f.id);check(a?.status==='APPROVED_SCOPED'&&a.target_rule===f.target_rule&&a.gate===f.implementation_gate,'active-rule-'+f.id)}const approvedViews=JSON.parse(fs.readFileSync(path.join(docs,'approved/PB10/B01/UI_VARIANTS.json'),'utf8'));for(const v of approvedViews.variants)check(sha(path.join(assets,v.image))===v.sha256,'C18-native-unchanged-'+v.id);
 for(const[p,h]of Object.entries(frozen))if(sha(p)!==h)failures.push('Approved file changed: '+p);checks.push('all-'+Object.keys(frozen).length+'-approved-files-unchanged');
 const native=data.views.map(v=>({id:v.id,path:v.id+'.png',sha256:sha(path.join(assets,v.id+'.png'))}));
 const report={status:failures.length?'FAIL':'PASS',documentation_only:true,product_or_vendor_or_hardware_tests:false,actions:data.actions.length,native_variants:data.views.length,approved_files_unchanged:Object.keys(frozen).length,checks,links_checked:links.size,native,failures};
 fs.writeFileSync(path.join(assets,'VALIDATION.json'),JSON.stringify(report,null,2));
 if(process.argv[3]){fs.mkdirSync(process.argv[3],{recursive:true});fs.copyFileSync(path.join(assets,'comparison.png'),path.join(process.argv[3],'PB10-status-comparison.png'));fs.copyFileSync(path.join(assets,'dual-sample-vi.png'),path.join(process.argv[3],'PB10-native-1280x800.png'))}
 console.log(JSON.stringify({status:report.status,checks:checks.length,native_variants:report.native_variants,links:links.size,approved_files_unchanged:report.approved_files_unchanged,failures}));if(failures.length)process.exitCode=1;
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
