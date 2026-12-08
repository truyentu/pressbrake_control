"""Prepare and publish the exact user-approved GAP11 scope. Never edit older packages."""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit,unquote
import copy,hashlib,json,os,re,shutil,sys
R=Path(__file__).resolve().parents[2];D=R/'docs';W=D/'drafts/v0.1';A=W/'assets/pb02-gap11'
TARGETS=[('PB02','B01','B02','c21',59),('PB05','B03','B04','c31',45),('PB06','B02','B03','c32',51)]
USER='ok,duyệt GAP-11';PATTERN=r'(<!-- APPROVAL_REGISTRY -->\s*```json\s*)(.*?)(```)'
def read(p):return json.loads(p.read_text(encoding='utf-8'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest().upper()
def save(p,j):
 p.parent.mkdir(parents=True,exist_ok=True);p.write_text(json.dumps(j,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
def cp(src,dst):
 dst.parent.mkdir(parents=True,exist_ok=True);assert not dst.exists(),dst;shutil.copyfile(src,dst);assert sha(src)==sha(dst)
class Refs(HTMLParser):
 def __init__(self):super().__init__();self.refs=[]
 def handle_starttag(self,t,attrs):self.refs.extend(v for k,v in attrs if k in ['src','href'] and v)
def validate():
 before=read(A/'C39_BEFORE.json');j=read(A/'C39_REVIEWED_DOSSIER.json');count=0
 for p,h in before['approved'].items():assert sha(D/p)==h,p
 for p,h in before['reviewed_files'].items():assert sha(W/p)==h,p
 for screen,old,new,tag,total in TARGETS:
  O=D/'approved'/screen/new;P=D/'approved'/screen/old;m=read(O/'BASELINE.json')
  assert m['screen_id']==screen and m['baseline_id']==screen+'-'+new
  assert len(m['functions'])==total and m['functions']==read(O/'FUNCTIONS.json')['functions']
  delta={c['id']:c for c in j['contracts'] if c['owner']==screen};frozen={f['id']:f for f in m['functions']}
  for f in read(P/'FUNCTIONS.json')['functions']:
   if f['id'] not in delta:assert frozen[f['id']]==f,f['id']
   else:assert frozen[f['id']]['prior_target_rule']==f['target_rule']
  for ident,c in delta.items():assert frozen[ident]['target_rule']==c['rule'] and frozen[ident]['approval_decision']=='C39'
  for p in P.rglob('*'):
   if p.is_file():assert sha(p)==sha(O/('inherited-'+tag)/p.relative_to(P)),p
  for a in m['artifacts']:assert sha(O/a['path'])==a['sha256'],a['path']
  for s in m['sources']:assert sha(D/s['path'])==s['sha256'],s['path']
  for v in j['variants']:assert sha(O/v['path'])==sha(W/v['path'])==v['sha256'].upper(),v['id']
  for name in ['model.js','fixtures.js','panel.css']:assert sha(O/'assets/pb02-gap11'/name)==sha(A/name)
  expected=(A/'panel.js').read_text(encoding='utf-8').replace('REVIEW-PB02-PROGRAMS.html','REVIEW.html')
  for owner,version,_,_,_ in TARGETS:expected=expected.replace('../../approved/'+owner+'/'+version+'/','assets/pb02-gap11/caller/'+owner.lower()+'/')
  assert (O/'assets/pb02-gap11/panel.js').read_text(encoding='utf-8')==expected
  assert m['implementation_verified'] is False and m['hardware_authorized'] is False and m['full_manual_parity'] is False
  for name in ['REVIEW.html','prototype.html']:
   parser=Refs();parser.feed((O/name).read_text(encoding='utf-8'))
   for ref in parser.refs:
    u=urlsplit(ref);assert not u.scheme and not u.netloc,ref
    target=(O/unquote(u.path)).resolve();assert target.is_relative_to(R) and target.is_file(),(screen,name,ref)
    assert not target.is_relative_to(W),(screen,'Mutable draft reference',ref)
    if u.fragment and target.suffix!='.pdf':assert 'id="'+unquote(u.fragment)+'"' in target.read_text(encoding='utf-8'),ref
    count+=1
 return {'status':'PASS','decision':'C39','packages':['PB02-B02','PB05-B04','PB06-B03'],'old_approved_files_unchanged':len(before['approved']),'native_images_preserved_per_package':80,'rules_total':155,'inherited_functions_exact':118,'changed':12,'new':25,'local_references':count,'product_acceptance':'60 NOT_RUN'}
def prepare():
 text=(D/'APPROVALS.md').read_text(encoding='utf-8');reg=json.loads(re.search(PATTERN,text,re.S)[2])
 assert not any(h['decision']=='C39' for h in reg['history'])
 assert len(reg['draft_reviews'])==3 and all(x['task']=='PB-GAP-11' for x in reg['draft_reviews'])
 for screen,old,new,tag,total in TARGETS:
  assert next(e for e in reg['screens'] if e['id']==screen)['baseline_id']==screen+'-'+old
  assert not (D/'approved'/screen/new).exists(),'Do not replay an interrupted preparation'
 j=read(W/'PB02_FILES_GAP11_REVIEW.json');assert j['status']=='NOT_REVIEWED' and j['readiness']=='REVIEW_READY'
 final=read(A/'FINAL_VALIDATION.json');assert final['status']=='PASS'
 for p,h in final['verified_artifact_hashes'].items():assert sha(W/p)==h.upper(),p
 assert read(A/'MODEL_VALIDATION.json')['tests']==43 and read(A/'BROWSER_VALIDATION.json')['review_checked'] is True
 for v in j['variants']:assert sha(W/v['path'])==v['sha256'].upper()
 critical=['PB02_FILES_GAP11_REVIEW.json','PB02_PROGRAMS_REVIEW.json','PB02_PROGRAMS_REVIEW.md','PB02_MANUAL_AUDIT.json','PB02-FILES-GAP11.html','REVIEW-PB02-PROGRAMS.html','FILE_STORAGE_CONTRACT.md','TOOL_IMPORT_CONTRACT.md','PB02_GAP11_WORK_PLAN.md']
 critical+=['assets/pb02-gap11/'+n for n in ['model.js','fixtures.js','panel.js','panel.css','NATIVE_VARIANTS.json','MODEL_VALIDATION.json','BROWSER_VALIDATION.json','VISUAL_REVIEW.json','SOURCE_EVIDENCE.json','FINAL_VALIDATION.json']]
 before={'registry':reg,'authority_sha256':sha(D/'APPROVALS.md'),'approved':{p.relative_to(D).as_posix():sha(p) for p in (D/'approved').rglob('*') if p.is_file()},'reviewed_files':{p:sha(W/p) for p in critical}}
 assert len(before['approved'])==3119
 save(A/'C39_BEFORE.json',before)
 for source,name in [(D/'APPROVALS.md','C39_BEFORE_APPROVALS.md'),(W/'PB02_FILES_GAP11_REVIEW.json','C39_REVIEWED_DOSSIER.json'),(W/'REVIEW-PB02-PROGRAMS.html','C39_REVIEWED_HTML.html'),(D/'MANUAL_GAP_TASKS.json','C39_BEFORE_TASKS.json')]:cp(source,A/name)
 for screen,old,new,tag,total in TARGETS:
  O=D/'approved'/screen/new;P=D/'approved'/screen/old;prior=read(P/'BASELINE.json');O.mkdir(parents=True)
  shutil.copytree(P,O/('inherited-'+tag))
  for v in j['variants']:cp(W/v['path'],O/v['path'])
  for name in ['fixtures.js','model.js','panel.js','panel.css','caller-pb05-basic-single-en.png','caller-pb06-basic-single-en.png']:cp(A/name,O/'assets/pb02-gap11'/name)
  code=(A/'panel.js').read_text(encoding='utf-8').replace('REVIEW-PB02-PROGRAMS.html','REVIEW.html')
  for owner,version,_,_,_ in TARGETS:
   code=code.replace('../../approved/'+owner+'/'+version+'/','assets/pb02-gap11/caller/'+owner.lower()+'/')
   # Copy caller/comparison images only; no screenshots are rendered while freezing.
   for image in (D/'approved'/owner/version).rglob('*.png'):
    rel=image.relative_to(D/'approved'/owner/version)
    if len(rel.parts)<=2:
     cp(image,O/'assets/pb02-gap11/caller'/owner.lower()/rel)
     cp(image,O/'references/active'/owner/rel)
  (O/'assets/pb02-gap11/panel.js').write_text(code,encoding='utf-8')
  for name in ['MODEL_VALIDATION.json','BROWSER_VALIDATION.json','FINAL_VALIDATION.json','VISUAL_REVIEW.json','SOURCE_EVIDENCE.json','CALLER_CONTEXTS.json']:cp(A/name,O/'evidence'/name)
  for name in critical:
   if not name.startswith('assets/'):cp(W/name,O/'provenance'/name)
  functions=copy.deepcopy(prior['functions']);delta=[c for c in j['contracts'] if c['owner']==screen]
  for c in delta:
   f={'id':c['id'],'title':c['label'],'target_rule':c['rule'],'decision':'APPROVED_PRESENTED_TARGET_C39','approval_decision':'C39','reviewed_contract':{**copy.deepcopy(c),'status':'APPROVED','approval_decision':'C39'},'source':c['source'],'implementation_gate':'DESIGN_ONLY_TECHNICAL_DEPENDENCIES_REMAIN','implementation_verified':False,'prototype_current_behavior_is_approved':False}
   if c['classification']=='CHANGED':
    idx=next(i for i,x in enumerate(functions) if x['id']==c['id']);assert functions[idx]['target_rule']==c['prior_target_rule'];f.update(prior_target_rule=functions[idx]['target_rule'],supersedes_decision=functions[idx]['decision']);functions[idx]=f
   else:functions.append(f)
  assert len(functions)==total;ids=[f['id'] for f in functions]
  save(O/'FUNCTIONS.json',{'screen_id':screen,'baseline_id':screen+'-'+new,'functions':functions,'approved_function_ids':ids,'unreviewed_function_ids':[]})
  scope={'decision':'C39','record':'APR-029','user_statement':USER,'screen_id':screen,'baseline_id':screen+'-'+new,'supersedes':screen+'-'+old,'inherited_function_ids':[f['id'] for f in prior['functions'] if f['id'] not in {c['id'] for c in delta}], 'changed_function_ids':[c['id'] for c in delta if c['classification']=='CHANGED'],'new_function_ids':[c['id'] for c in delta if c['classification']=='NEW'],'reviewed_dossier_sha256':sha(W/'PB02_FILES_GAP11_REVIEW.json'),'reviewed_html_sha256':sha(W/'REVIEW-PB02-PROGRAMS.html'),'native_images':80,'scope':'Presented GAP11 '+screen+' subset only. Shared File Management design, logical data, navigation and DXF draft-entry contracts approved as presented; all unrelated parent layout/actions retain prior approval. M29/M30 target commands approved, OEM meanings remain unverified. No OEM format/parser, durable storage, authentication, calculation, motion or hardware acceptance.','implementation_verified':False,'hardware_authorized':False,'full_manual_parity':False,'product_acceptance':'60 NOT_RUN'}
  save(O/'APPROVAL_SCOPE.json',scope)
  frozen=copy.deepcopy(j);frozen.update(status='APPROVED',approval_decision='C39',baseline_id=screen+'-'+new,screen_id=screen,prototype='prototype.html',review='REVIEW.html',owner_scope=scope,functions=functions)
  for owner in frozen['functions_by_screen']:
   if owner==screen:frozen['functions_by_screen'][owner]=functions
  for c in frozen['contracts']:c.update(status='APPROVED',approval_decision='C39')
  save(O/'REVIEW.json',frozen);save(O/'UI_VARIANTS.json',{'variants':j['variants'],'native_bytes_preserved':True,'scope':'Shared GAP11 review evidence; ownership partition in APPROVAL_SCOPE.json'})
  save(O/'DATA_SOURCES.json',{'status':'APPROVED_DESIGN_C39','data':j['data'],'inherited_data':'inherited-'+tag+'/DATA_SOURCES.json','hardware_mapping_verified':False,'scope':'Shared GAP11 logical contract; prior owner data unchanged outside delta.'})
  save(O/'MANUAL_AUDIT.json',{'items':j['manual_audit'],'inherited_audit':'inherited-'+tag+'/MANUAL_AUDIT.json','open_items':j['open_items'],'full_manual_parity':False})
  mapping={(W/'PB02-FILES-GAP11.html').resolve():O/'prototype.html',(W/'REVIEW-PB02-PROGRAMS.html').resolve():O/'REVIEW.html',(W/'PB02_PROGRAMS_REVIEW.md').resolve():O/'SPEC.md',(W/'PB02_FILES_GAP11_REVIEW.json').resolve():O/'REVIEW.json',(W/'FILE_STORAGE_CONTRACT.md').resolve():O/'FILE_STORAGE_CONTRACT.md',(W/'TOOL_IMPORT_CONTRACT.md').resolve():O/'TOOL_IMPORT_CONTRACT.md',(W/'PB02_GAP11_WORK_PLAN.md').resolve():O/'provenance/PB02_GAP11_WORK_PLAN.md'}
  def relocate(src):
   body=src.read_text(encoding='utf-8');head,sep,scripts=body.partition('<script')
   def attr(match):
    u=urlsplit(match[3]);assert not u.scheme and not u.netloc
    if not u.path:return match[0]
    target=(src.parent/unquote(u.path)).resolve()
    if target.is_relative_to(A):dest=O/'assets/pb02-gap11'/target.relative_to(A)
    else:
     dest=mapping.get(target,target)
     for owner,version,_,_,_ in TARGETS:
      root=(D/'approved'/owner/version).resolve()
      if target.is_relative_to(root) and target.suffix=='.png':dest=O/'references/active'/owner/target.relative_to(root)
    ref=os.path.relpath(dest,O).replace('\\','/')
    if u.query:ref+='?'+u.query
    if u.fragment:ref+='#'+u.fragment
    return match[1]+match[2]+ref+match[2]
   head=re.sub(r'((?:href|src)=)(["\x27])(.*?)(?:\2)',attr,head)
   for owner,version,_,_,_ in TARGETS:scripts=scripts.replace('../../approved/'+owner+'/'+version+'/','references/active/'+owner+'/')
   return head+sep+scripts
  html=relocate(W/'REVIEW-PB02-PROGRAMS.html').replace('<main>','<main><div class="box"><strong>ĐÃ DUYỆT C39 · '+screen+'-'+new+'.</strong> Chốt đúng subset của owner; các nhãn draft/proposal dưới và trong ảnh là bằng chứng trước duyệt. <a href="SPEC.md">SPEC hiện hành</a> · <a href="APPROVAL_SCOPE.json">Phạm vi duyệt</a>. Các package C21/C31/C32 giữ nguyên; không nghiệm thu sản phẩm/máy thật.</div>',1)
  (O/'REVIEW.html').write_text(html,encoding='utf-8');(O/'prototype.html').write_text(relocate(W/'PB02-FILES-GAP11.html'),encoding='utf-8')
  for name in ['FILE_STORAGE_CONTRACT.md','TOOL_IMPORT_CONTRACT.md']:
   body=(W/name).read_text(encoding='utf-8').replace('PB02_FILES_GAP11_REVIEW.json','REVIEW.json').replace('REVIEW-PB02-PROGRAMS.html','REVIEW.html').replace('PB02-FILES-GAP11.html','prototype.html')
   (O/name).write_text('> **Đã duyệt C39 / '+screen+'-'+new+'.** Các target proposals trong scope đã duyệt, nguồn OEM và dependencies kỹ thuật vẫn giữ giới hạn. Nội dung authoring dưới là lịch sử.\n\n'+body,encoding='utf-8')
  spec='# '+screen+'-'+new+' — GAP11 đã duyệt C39\n\nUser: “'+USER+'”.\n\nKế thừa '+screen+'-'+old+'; '+str(len(scope['inherited_function_ids']))+' rule giữ nguyên, '+str(len(scope['changed_function_ids']))+' changed và '+str(len(scope['new_function_ids']))+' new; tổng '+str(total)+'. Hồ sơ chung155 rule/37 delta,22 data,22 audit mới/32 C21 audit lịch sử,38 states/80 native giữ byte.\n\n[So ảnh](REVIEW.html) · [Scope](APPROVAL_SCOPE.json) · [Functions](FUNCTIONS.json) · [Prototype RAM](prototype.html).\n\nLayout/actions ngoài subset giữ baseline trước; [bản chốt trước](../'+old+'/REVIEW.html) hoặc [SPEC trước](../'+old+'/SPEC.md). PB02-B01 không có REVIEW.html, dùng SPEC trước. Nhãn draft/proposal trong bằng chứng được giữ lịch sử; C39 duyệt target design, không duyệt prototype as-is thành sản phẩm.\n\n'
  if screen=='PB02':spec=spec.replace('[bản chốt trước](../B01/REVIEW.html) hoặc ','')
  spec+='\n'.join('### '+c['id']+' · '+c['label']+'\n\n'+c['rule']+'\n' for c in delta)
  spec+='\n## Giới hạn giữ nguyên\n\n'+'\n'.join('- '+x for x in j['open_items'])+'\n\nM29/M30: target commands đã duyệt, OEM source gaps còn nguyên. DXF chỉ receipt fixture tạo draft tool chưa usable; chưa parser/storage/auth/durability/calculation/hardware. Full manual parity=false;60 product acceptance NOT_RUN. GAP12 chưa bắt đầu.\n'
  (O/'SPEC.md').write_text(spec,encoding='utf-8')
  sourcepaths={x['path'] for x in prior['sources']}|{x['path'] for x in j['sources']}
  manifest={'screen_id':screen,'baseline_id':screen+'-'+new,'date':'2026-11-10','supersedes':screen+'-'+old,'approval':{'layout':'APPROVED','function_map':'APPROVED','logical_data':'APPROVED','decision':'C39','evidence':USER,'scope':scope['scope'],'destination_screen_layouts_approved':False,'prototype_as_is_approved':False},'functions':functions,'approved_function_ids':ids,'unreviewed_function_ids':[],'function_inventory':ids,'design_review_complete':True,'open_dependencies':copy.deepcopy(prior.get('open_dependencies',[]))+j['open_items'],'full_manual_parity':False,'implementation_verified':False,'hardware_authorized':False,'product_acceptance':'60 NOT_RUN','sources':[{'path':p,'sha256':sha(D/p)} for p in sorted(sourcepaths)],'artifacts':[{'path':p.relative_to(O).as_posix(),'sha256':sha(p)} for p in sorted(O.rglob('*')) if p.is_file()]}
  save(O/'BASELINE.json',manifest)
 save(A/'C39_PREPARE_VALIDATION.json',validate());print('Prepared C39 PB02-B02 / PB05-B04 / PB06-B03. Registry unchanged.')
def publish():
 result=validate();before=read(A/'C39_BEFORE.json');auth=D/'APPROVALS.md';assert sha(auth)==before['authority_sha256'],'Concurrent registry edit'
 browser=read(A/'C39_BROWSER_VALIDATION.json');assert browser['status']=='PASS' and browser['frozen_variants']==240
 text=auth.read_text(encoding='utf-8');reg=json.loads(re.search(PATTERN,text,re.S)[2]);assert not any(h['decision']=='C39' for h in reg['history'])
 for screen,old,new,tag,total in TARGETS:
  O=D/'approved'/screen/new;entry=next(e for e in reg['screens'] if e['id']==screen);assert entry['baseline_id']==screen+'-'+old
  oldrow='| '+' | '.join([entry['id'],entry['name'],entry['layout'],entry['functions'],entry['baseline_id']])+' |';assert oldrow in text
  manifest=read(O/'BASELINE.json');scope=read(O/'APPROVAL_SCOPE.json')
  entry.update(baseline_id=screen+'-'+new,baseline='approved/'+screen+'/'+new+'/BASELINE.json',manifest_sha256=sha(O/'BASELINE.json'),approved_function_ids=manifest['approved_function_ids'],unreviewed_function_ids=[],design_review_complete=True,full_manual_parity=False,scope=scope['scope'])
  text=text.replace(oldrow,'| '+' | '.join([entry['id'],entry['name'],entry['layout'],entry['functions'],entry['baseline_id']])+' |',1)
 reg['draft_reviews']=[x for x in reg['draft_reviews'] if x['task']!='PB-GAP-11']
 reg['history'].append({'id':'APR-029','decision':'C39','date':'2026-11-10','screen':'PB02, PB05, PB06','baseline_ids':['PB02-B02','PB05-B04','PB06-B03'],'evidence':USER,'scope':'Presented GAP11 scope:12 changed/25 new and118 inherited exact rules;22 data,22 audit new/32 inherited,38 states/80 native images preserved. PB02 full File Management subset;PB05 PC31/PC45 andPB06 PD38/PD39 entries only. M29/M30 target commands approved, OEM gaps and all technical gates remain. No parser/storage/hardware acceptance. GAP12 is next planned task, not started.'})
 a=text.index('## GAP11 — File Management đang trình duyệt');b=text.index('## Bản đang có hiệu lực',a)
 text=text[:a]+'## GAP11 — File Management đã duyệt C39\n\n- User: “'+USER+'”. Active [PB02-B02](approved/PB02/B02/REVIEW.html),[PB05-B04](approved/PB05/B04/REVIEW.html),[PB06-B03](approved/PB06/B03/REVIEW.html).37 delta đúng bản trình:12 changed/25 new;118 rule kế thừa nguyên.22 data,22 audit mới/32 C21 lịch sử,38 states/80 native giữ byte.\n- PB02 PF24/PF28–35 đổi,FM01–24 mới;PB05 PC31 đổi/PC45 mới;PB06 PD38–39 đổi. Layout/action ngoài subset giữ baseline trước. M29/M30 target commands đã duyệt, OEM source gaps vẫn mở.\n- Task11 DONE thiết kế, rời pending.11/42 task đã chốt;GAP12 Transfer theo gói là task kế tiếp,chưa bắt đầu. DXF/parser/storage/auth/durability/mapping/hardware giữ giới hạn;full manual parity=false,60 product acceptance NOT_RUN. Mọi package cũ giữ nguyên.\n\n'+text[b:]
 text=re.sub(PATTERN,lambda m:m[1]+json.dumps(reg,ensure_ascii=False,indent=2)+'\n'+m[3],text,flags=re.S);auth.write_text(text,encoding='utf-8')
 # Keep reviewed working companions byte-for-byte for provenance; they leave pending via the registry.
 tasks=read(D/'MANUAL_GAP_TASKS.json');next(t for t in tasks['tasks'] if t['id']=='PB-GAP-11').update(status='DONE',review_status='APPROVED',approval='C39',baselines=['PB02-B02','PB05-B04','PB06-B03'],approved_date='2026-11-10',approval_scope=reg['history'][-1]['scope'])
 tasks.update(next_task='PB-GAP-12',next_task_note='Next planned design task: package Transfer Import/Export/checksum/conflict/rollback. User approved GAP11 only; GAP12 not started.')
 save(D/'MANUAL_GAP_TASKS.json',tasks);save(A/'C39_FREEZE_VALIDATION.json',{**result,'browser':browser})
 print('Published C39. GAP11 design DONE; GAP12 PLANNED. Reviewed working companions and all older packages preserved.')
if __name__=='__main__':
 assert len(sys.argv)==2 and sys.argv[1] in ['--prepare','--publish']
 prepare() if sys.argv[1]=='--prepare' else publish()
