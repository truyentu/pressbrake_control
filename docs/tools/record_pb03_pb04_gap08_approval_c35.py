"""Freeze user-approved GAP08. Run once; never mutates a pre-existing package."""
from pathlib import Path
import copy,hashlib,json,re,shutil,subprocess,sys
R=Path(__file__).resolve().parents[2];D=R/'docs';W=D/'drafts/v0.1';A=W/'assets/pb03-pb04-gap08'
USER='duyệt GAP-08 — PB03/PB04,và tiến hành fix gap tiếp theo'
def read(p):return json.loads(p.read_text(encoding='utf-8-sig'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest().upper()
def save(p,v):p.parent.mkdir(parents=True,exist_ok=True);p.write_text(json.dumps(v,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
def cp(src,dst):dst.parent.mkdir(parents=True,exist_ok=True);shutil.copyfile(src,dst);assert sha(src)==sha(dst)
authority=D/'APPROVALS.md';text=authority.read_text(encoding='utf-8');registry_hash=sha(authority)
match=re.search(r'(<!-- APPROVAL_REGISTRY -->\s*```json\s*)(.*?)(```)',text,re.S);reg=json.loads(match[2])
assert reg['history'][-1]['decision']=='C34';assert not any(x['decision']=='C35' for x in reg['history'])
review=read(W/'PB03_PB04_GAP08_REVIEW.json');assert review['readiness']=='REVIEW_READY' and review['status']=='NOT_REVIEWED'
assert read(A/'FINAL_VALIDATION.json')['status']=='PASS'
before=read(A/'BEFORE.json')
for name in ['approved','gap07']:
    for p,h in before[name].items():assert sha(R/p).lower()==h.lower(),p
for v in review['variants']:assert sha(W/v['path']).lower()==v['sha256'].lower(),v['id']
for name,h in read(A/'BROWSER_VALIDATION.json')['renderer_hashes'].items():assert sha(A/name).lower()==h.lower(),name
assert len(review['variants'])==62
targets=[('PB03','B02','B03'),('PB04','B01','B02')]
for screen,old,new in targets:assert not (D/'approved'/screen/new).exists(),'Existing candidate requires inspection; do not replay freeze'
cp(authority,A/'C35_BEFORE_APPROVALS.md');cp(W/'PB03_PB04_GAP08_REVIEW.json',A/'C35_REVIEWED_DOSSIER.json');cp(W/'REVIEW-PB03-PB04-GAP08.html',A/'C35_REVIEWED_HTML.html')
for screen,old,new in targets:
    prior=D/'approved'/screen/old;out=D/'approved'/screen/new;out.mkdir(parents=True)
    baseline=read(prior/'BASELINE.json');functions=copy.deepcopy(baseline['functions'])
    relevant=[c for c in review['contracts'] if c['classification']=='NEW' and screen in c['screen'].split('/')]
    for c in relevant:
        functions.append({'id':c['id'],'title':c['label'],'decision':'APPROVED_GAP08_C35','target_rule':c['rule'],'trigger':c['conditions'],'source':c['evidence'],'inherits':c['inherits'],'implementation_gate':'DESIGN_RAM_SUBSET_DEPENDENCIES_REMAIN','prototype_current_behavior_is_approved':False,'implementation_verified':False})
    assert len({f['id'] for f in functions})==len(functions)
    ids=[f['id'] for f in functions]
    save(out/'FUNCTIONS.json',{'screen_id':screen,'baseline_id':screen+'-'+new,'functions':functions,'approved_function_ids':ids,'unreviewed_function_ids':[]})
    cp(prior/'FUNCTIONS.json',out/'inherited/FUNCTIONS.json');cp(prior/'BASELINE.json',out/'inherited/BASELINE.json')
    inherited_images=[]
    for a in baseline['artifacts']:
        p=a['path']
        if p.endswith('.png') and (p.startswith('ui/') or p.startswith('inherited-c26/ui/')):
            target='inherited-ui/'+p;cp(prior/p,out/target);inherited_images.append({'source':p,'path':target,'sha256':a['sha256']})
    save(out/'INHERITED_UI.json',{'from':baseline['baseline_id'],'images':inherited_images,'note':'Copied native images retain exact bytes. Scope outside GAP08 stays inherited; historical config frames keep their prior supersession labels.'})
    variants=[]
    for v in review['variants']:
        p='ui/gap08/'+Path(v['path']).name;cp(W/v['path'],out/p);variants.append({**v,'path':p})
    for name in ['model.js','panel.js','panel.css']:cp(A/name,out/'assets/pb03-pb04-gap08'/name)
    for name in ['MODEL_VALIDATION.json','BROWSER_VALIDATION.json','FINAL_VALIDATION.json','VISUAL_REVIEW.md','SOURCE_EVIDENCE.json']:cp(A/name,out/'evidence'/name)
    cp(W/'PB03_PB04_GAP08_REVIEW.json',out/'provenance/REVIEWED_DOSSIER.json');cp(W/'REVIEW-PB03-PB04-GAP08.html',out/'provenance/REVIEWED_HTML.html')
    approved_review=copy.deepcopy(review);approved_review.update(status='APPROVED',approval_decision='C35',screen_id=screen,baseline_id=screen+'-'+new,variants=variants,scope='GAP08 '+screen+' delta only; shared review images retain inherited/dependency context, not destination approval cascade.')
    save(out/'REVIEW.json',approved_review);save(out/'UI_VARIANTS.json',{'variants':variants,'native_bytes_preserved':True})
    save(out/'DATA_SOURCES.json',{'status':'APPROVED_DESIGN_C35','data':review['data'],'scope':'Logical meanings for GAP08 subset; hardware bindings unverified'})
    save(out/'MANUAL_AUDIT.json',{'items':review['manual_audit'],'open_items':review['open_items'],'full_manual_parity':False})
    scope={'decision':'C35','record':'APR-025','user_statement':USER,'screen_id':screen,'baseline_id':screen+'-'+new,'supersedes':baseline['baseline_id'],'new_function_ids':[c['id'] for c in relevant],'inherited_function_ids':[f['id'] for f in baseline['functions']],'reviewed_dossier_sha256':sha(W/'PB03_PB04_GAP08_REVIEW.json'),'reviewed_html_sha256':sha(W/'REVIEW-PB03-PB04-GAP08.html'),'native_images':62,'shared_new_contracts':12,'inherited_traces_not_reapproved':6,'scope':'Only presented GAP08 delta for '+screen+'. Source gaps and technical dependencies retained. PB01/GAP07/PB08 are not approved by cascade.','implementation_verified':False,'hardware_authorized':False,'full_manual_parity':False,'product_acceptance':'60 NOT_RUN'}
    save(out/'APPROVAL_SCOPE.json',scope)
    def rebase(s):
        return s.replace('assets/pb03-pb04-gap08/','ui/gap08/').replace('../../approved/','../../../approved/').replace('../../ui-reference/','../../../ui-reference/').replace('../../APPROVALS.md','../../../APPROVALS.md').replace('../INDEX.html','../../../drafts/INDEX.html').replace('PB03_PB04_GAP08_REVIEW.json','REVIEW.json').replace('PB03_PB04_GAP08_MANUAL_AUDIT.json','MANUAL_AUDIT.json').replace('PB03-PB04-GAP08.html','prototype.html')
    html=rebase((W/'REVIEW-PB03-PB04-GAP08.html').read_text(encoding='utf-8'))
    html=html.replace('<main>','<main><div class="box"><strong>ĐÃ DUYỆT C35 · '+screen+'-'+new+'</strong><p>Đây là bản chốt scope GAP08 '+screen+'. Nhãn draft trong ảnh và hồ sơ trình được giữ làm bằng chứng. Không duyệt prototype-as-is, layout PB01/PB08/GAP07, engine hoặc hardware. <a href="APPROVAL_SCOPE.json">Phạm vi</a> · <a href="SPEC.md">SPEC</a></p></div>',1)
    (out/'REVIEW.html').write_text(html,encoding='utf-8')
    proto=(W/'PB03-PB04-GAP08.html').read_text(encoding='utf-8').replace('../../approved/','../../../approved/').replace('REVIEW-PB03-PB04-GAP08.html','REVIEW.html').replace('../../APPROVALS.md','../../../APPROVALS.md')
    (out/'prototype.html').write_text(proto,encoding='utf-8')
    contract=(W/'NUMERICAL_FLOW_CONTRACT.md').read_text(encoding='utf-8').replace('REVIEW-PB03-PB04-GAP08.html','REVIEW.html').replace('PB03-PB04-GAP08.html','prototype.html').replace('PB03_PB04_GAP08_REVIEW.json','REVIEW.json')
    (out/'NUMERICAL_FLOW_CONTRACT.md').write_text('> Approved C35 '+screen+' scoped delta. Original authoring language below is retained provenance; approval scope and current authority are in SPEC.md.\n\n'+contract,encoding='utf-8')
    spec=f'# {screen}-{new} — GAP08 đã duyệt C35\n\nUser: “{USER}”.\n\nKế thừa {baseline["baseline_id"]};{len(baseline["functions"])}target_rule cũ nguyên vẹn, thêm{len(relevant)}delta theo scope đã trình. Dossier chung12delta/6inherited,14data/18audit/62native nguyên byte. [So ảnh](REVIEW.html) · [Scope](APPROVAL_SCOPE.json) · [Contract](NUMERICAL_FLOW_CONTRACT.md).\n\nCác rule chức năng có hiệu lực là FUNCTIONS.json; metadata/binding giới hạn cũ giữ đúng provenance. Layout/thao tác ngoài delta giữ baseline trước. Ảnh cũ được copy nguyên byte trong inherited-ui;62ảnh GAP08 trong ui/gap08. Không render lại khi freeze.\n\n'
    spec+='\n'.join('- '+c['id']+' — '+c['label']+': '+c['rule'] for c in relevant)
    spec+='\n\n## Giới hạn giữ nguyên\n\n'+'\n'.join('- '+x for x in review['open_items'])+'\n\nGAP07 vẫn NOT_REVIEWED. PB08-B01/C27 và PB01-B01/C12 không cascade. Chưa implementation sản phẩm/engine/storage/auth/runtime/controller/hardware.60product acceptance NOT_RUN;full_manual_parity=false.\n'
    (out/'SPEC.md').write_text(spec,encoding='utf-8')
    sources=[{'path':(prior/'BASELINE.json').relative_to(D).as_posix(),'sha256':sha(prior/'BASELINE.json')}]
    for s in review['sources']:
        p=s.get('path') or s.get('image');sources.append({'path':p,'sha256':sha(D/p)})
    sources.append({'path':'approved/PB11-P5/B02/assets/pb11-gap06/model.js','sha256':sha(D/'approved/PB11-P5/B02/assets/pb11-gap06/model.js')})
    artifacts=[{'path':p.relative_to(out).as_posix(),'sha256':sha(p)} for p in sorted(out.rglob('*')) if p.is_file()]
    manifest={'baseline_id':screen+'-'+new,'screen_id':screen,'date':'2026-11-10','supersedes':baseline['baseline_id'],'approval':{'layout':'APPROVED','function_map':'APPROVED','logical_data':'APPROVED','decision':'C35','evidence':USER,'scope':scope['scope'],'destination_screen_layouts_approved':False,'prototype_as_is_approved':False},'functions':functions,'approved_function_ids':ids,'unreviewed_function_ids':[],'function_inventory':ids,'design_review_complete':True,'implementation_verified':False,'hardware_authorized':False,'full_manual_parity':False,'product_acceptance':'60 NOT_RUN','sources':sources,'artifacts':artifacts}
    save(out/'BASELINE.json',manifest)
    entry=next(x for x in reg['screens'] if x['id']==screen);oldrow='| '+' | '.join([entry['id'],entry['name'],entry['layout'],entry['functions'],entry['baseline_id']])+' |'
    entry.update(baseline_id=screen+'-'+new,baseline='approved/'+screen+'/'+new+'/BASELINE.json',manifest_sha256=sha(out/'BASELINE.json'),approved_function_ids=ids,unreviewed_function_ids=[],design_review_complete=True,full_manual_parity=False,scope=scope['scope'])
    newrow='| '+' | '.join([entry['id'],entry['name'],entry['layout'],entry['functions'],entry['baseline_id']])+' |';assert oldrow in text;text=text.replace(oldrow,newrow,1)
reg['history'].append({'id':'APR-025','decision':'C35','date':'2026-11-10','screen':'PB03, PB04','baseline_ids':['PB03-B03','PB04-B02'],'evidence':USER,'scope':'GAP08 presented12delta/6inherited traces,106 prior target rules unchanged,14data/18audit/62native unchanged. No GAP07/PB01/PB08 approval cascade; source gaps and technical dependencies retained.'})
reg['draft_reviews']=[x for x in reg['draft_reviews'] if x['task']!='PB-GAP-08']
assert sha(authority)==registry_hash,'Concurrent registry edit'
match=re.search(r'(<!-- APPROVAL_REGISTRY -->\s*```json\s*)(.*?)(```)',text,re.S);text=text[:match.start(2)]+json.dumps(reg,ensure_ascii=False,indent=2)+'\n'+text[match.end(2):]
start=text.index('## PB03 / PB04 — GAP08 đang bổ sung trong draft');end=text.index('## Bản đang có hiệu lực',start)
text=text[:start]+f'## PB03 / PB04 — GAP08 đã duyệt C35\n\n- User: “{USER}”. [PB03-B03](approved/PB03/B03/REVIEW.html) và[PB04-B02](approved/PB04/B02/REVIEW.html) chọn active;106rule trước giữ nguyên target_rule,12delta chung/6trace kế thừa/14data/18audit/62native nguyên byte.\n- Phê duyệt đúng subset đã trình, giữ source gaps SRC-09/PA49/Page More/OEM hidden schema và dependencies. PB08/C27 vàGAP07 không cascade; GAP07 vẫn REVIEW_READY/NOT_REVIEWED, C35 chỉ task08.\n- Task08 DONE thiết kế. User giao task09 — PB09/PB10 Manual/Status.60product acceptance NOT_RUN;full_manual_parity=false.\n\n'+text[end:]
text=text.replace('Chưa C35 hoặc approval cascade.','GAP07 chưa được duyệt; C35 chỉ PB03/PB04, không cascade.',1)
authority.write_text(text,encoding='utf-8')
review.update(status='APPROVED',approval_decision='C35',approved_packages=['approved/PB03/B03','approved/PB04/B02']);save(W/'PB03_PB04_GAP08_REVIEW.json',review)
for n in ['PB03_BEND_LIST_REVIEW.md','PB04_REVIEW.md']:
    p=W/n;p.write_text('> **GAP08 đã duyệt C35.** Active [PB03-B03](../../approved/PB03/B03/REVIEW.html) / [PB04-B02](../../approved/PB04/B02/REVIEW.html). Nội dung authoring bên dưới giữ lịch sử; GAP07 vẫn chưa duyệt.\n\n'+p.read_text(encoding='utf-8'),encoding='utf-8')
p=W/'REVIEW-PB03-PB04-GAP08.html';s=p.read_text(encoding='utf-8');s=s.replace('<main>','<main><div class="box"><strong>GAP08 đã duyệt C35.</strong> <a href="../../approved/PB03/B03/REVIEW.html">PB03-B03</a> · <a href="../../approved/PB04/B02/REVIEW.html">PB04-B02</a>. Nội dung trình bên dưới giữ lịch sử; baseline chốt là authority.</div>',1);p.write_text(s,encoding='utf-8')
p=D/'MANUAL_GAP_TASKS.json';tasks=read(p);task=tasks['tasks'][7];task.update(status='DONE',approval='C35',baselines=['PB03-B03','PB04-B02'],approved_date='2026-11-10');tasks['next_task']='PB-GAP-09';tasks['next_task_after_approval']='PB-GAP-10';save(p,tasks)
for group in ['approved','gap07']:
    for p,h in before[group].items():assert sha(R/p).lower()==h.lower(),p
save(A/'C35_FREEZE_VALIDATION.json',{'status':'PASS','approved_old_files_unchanged':len(before['approved']),'gap07_files_unchanged':len(before['gap07']),'native_images_preserved':62,'packages':['PB03-B03','PB04-B02'],'decision':'C35','product_acceptance':'60 NOT_RUN'})
print('Frozen C35 PB03-B03 / PB04-B02;62 native images and prior approved packages preserved.')
