"""Freeze only the user-approved GAP14 dossier;previous approved packages remain immutable."""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit,unquote
import copy,hashlib,json,re,shutil,os,sys
R=Path(__file__).resolve().parents[2];D=R/'docs';W=D/'drafts/v0.1';A=W/'assets/information-gap14';O=D/'approved/INFORMATION/B01'
USER='duyệt GAP 14,tiếp tục gap tiếp';PAT=r'(<!-- APPROVAL_REGISTRY -->\s*```json\s*)(.*?)(```)'
def read(p):return json.loads(p.read_text(encoding='utf-8'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest().upper()
def save(p,x):p.parent.mkdir(parents=True,exist_ok=True);p.write_text(json.dumps(x,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
def cp(src,dst):dst.parent.mkdir(parents=True,exist_ok=True);assert not dst.exists(),dst;shutil.copyfile(src,dst);assert sha(src)==sha(dst)
class Refs(HTMLParser):
 def __init__(self):super().__init__();self.refs=[];self.ids=set()
 def handle_starttag(self,t,attrs):
  a=dict(attrs);self.refs.extend(a[k] for k in ['src','href'] if a.get(k))
  if 'id' in a:self.ids.add(a['id'])
def validate():
 b=read(A/'C42_BEFORE.json');j=read(A/'C42_REVIEWED_DOSSIER.json');m=read(O/'BASELINE.json')
 for p,h in b['approved'].items():assert sha(D/p)==h,p
 for p,h in b['reviewed_files'].items():assert sha(W/p)==h,p
 for v in m['artifacts']:assert sha(O/v['path'])==v['sha256'],v['path']
 for s in m['sources']:assert sha(D/s['path'])==s['sha256'],s['path']
 assert len(m['functions'])==24 and m['functions']==read(O/'FUNCTIONS.json')['functions']
 for c,f in zip(j['contracts'],m['functions']):assert c['id']==f['id'] and c['rule']==f['target_rule'] and f['approval_decision']=='C42'
 for v in j['variants']:assert sha(O/v['path'])==sha(W/v['path'])==v['sha256'].upper()
 for n in ['model.js','panel.css']:assert sha(O/'assets/information-gap14'/n)==sha(A/n)
 assert (O/'assets/information-gap14/panel.js').read_text(encoding='utf-8')==(A/'panel.js').read_text(encoding='utf-8').replace('REVIEW-INFORMATION.html','REVIEW.html')
 count=0
 for n in ['REVIEW.html','prototype.html']:
  parser=Refs();parser.feed((O/n).read_text(encoding='utf-8'))
  for ref in parser.refs:
   u=urlsplit(ref);assert not u.scheme and not u.netloc,ref;p=(O/unquote(u.path)).resolve();assert p.is_relative_to(R) and p.is_file() and not p.is_relative_to(W),(n,ref)
   if u.fragment and p.suffix=='.html':q=Refs();q.feed(p.read_text(encoding='utf-8'));assert u.fragment in q.ids
   count+=1
 return dict(status='PASS',decision='C42',baseline='INFORMATION-B01',old_approved_files_unchanged=len(b['approved']),new_rules=24,native_images_preserved=52,local_references=count,product_acceptance='60 NOT_RUN')
def prepare():
 assert not O.exists(),'Do not replay interrupted preparation'
 auth=D/'APPROVALS.md';reg=json.loads(re.search(PAT,auth.read_text(encoding='utf-8'),re.S)[2]);entry=next(e for e in reg['screens'] if e['id']=='INFORMATION');assert not entry['baseline'] and reg['history'][-1]['decision']=='C41'
 j=read(W/'INFORMATION_REVIEW.json');assert j['status']=='NOT_REVIEWED' and j['readiness']=='REVIEW_READY' and j['counts']==dict(new_rules=24,data=11,audit=12,states=24,native_images=52)
 final=read(A/'FINAL_VALIDATION.json');assert final['status']=='PASS' and final['browser_groups']==12 and final['model_tests']==29
 for p,h in final['artifacts'].items():assert sha(W/p)==h.upper(),p
 names=['INFORMATION_REVIEW.json','REVIEW-INFORMATION.html','INFORMATION-GAP14.html','INFORMATION_REVIEW.md','INFORMATION_CONTRACT.md','INFORMATION_GAP14_WORK_PLAN.md'];reports=['NATIVE_VARIANTS.json','MODEL_VALIDATION.json','BROWSER_VALIDATION.json','VISUAL_REVIEW.json','SOURCE_EVIDENCE.json','FINAL_VALIDATION.json'];runtime=['model.js','panel.js','panel.css'];critical=names+['assets/information-gap14/'+n for n in reports+runtime]
 before=dict(registry=reg,authority_sha256=sha(auth),approved={p.relative_to(D).as_posix():sha(p) for p in (D/'approved').rglob('*') if p.is_file()},reviewed_files={p:sha(W/p) for p in critical});assert len(before['approved'])==5178;save(A/'C42_BEFORE.json',before)
 for src,n in [(auth,'C42_BEFORE_APPROVALS.md'),(W/'INFORMATION_REVIEW.json','C42_REVIEWED_DOSSIER.json'),(W/'REVIEW-INFORMATION.html','C42_REVIEWED_HTML.html'),(D/'MANUAL_GAP_TASKS.json','C42_BEFORE_TASKS.json')]:cp(src,A/n)
 O.mkdir(parents=True)
 for v in j['variants']:cp(W/v['path'],O/v['path'])
 for n in runtime:cp(A/n,O/'assets/information-gap14'/n)
 p=O/'assets/information-gap14/panel.js';p.write_text(p.read_text(encoding='utf-8').replace('REVIEW-INFORMATION.html','REVIEW.html'),encoding='utf-8')
 for n in reports:cp(A/n,O/'evidence'/n)
 for n in names:cp(W/n,O/'provenance'/n)
 fs=[{**copy.deepcopy(c),'target_rule':c['rule'],'decision':'APPROVED_PRESENTED_TARGET_C42','approval_decision':'C42','status':'APPROVED','implementation_gate':'DESIGN_ONLY_PRODUCTION_PROVIDERS_AUTH_HARDWARE_UNVERIFIED','prototype_current_behavior_is_approved':False} for c in j['contracts']];ids=[f['id'] for f in fs]
 scope=dict(decision='C42',record='APR-032',user_statement=USER,baseline_id='INFORMATION-B01',new_function_ids=ids,reviewed_dossier_sha256=sha(W/'INFORMATION_REVIEW.json'),reviewed_html_sha256=sha(W/'REVIEW-INFORMATION.html'),native_images=52,scope='Presented GAP14 Information destination:24 new rules,11 data fields,12 audit,24 states,52 native bytes preserved. Read-only versions/capabilities/provenance/quality/refresh/detail/caller-return target rules approved as presented. DEMO values,TTL/roles/provider/per-axis mapping/trust/OS/auth/controller remain technical dependencies. NM08 andall prior parent scopes unchanged. No product/hardware acceptance.',implementation_verified=False,hardware_authorized=False,full_manual_parity=False,product_acceptance='60 NOT_RUN');save(O/'APPROVAL_SCOPE.json',scope)
 save(O/'FUNCTIONS.json',dict(screen_id='INFORMATION',baseline_id='INFORMATION-B01',functions=fs,approved_function_ids=ids,unreviewed_function_ids=[]))
 frozen=copy.deepcopy(j);frozen.update(status='APPROVED',readiness='APPROVED',approval_decision='C42',baseline_id='INFORMATION-B01',functions=fs,contracts=copy.deepcopy(fs),prototype='prototype.html',review='REVIEW.html');save(O/'REVIEW.json',frozen);save(O/'UI_VARIANTS.json',dict(variants=j['variants'],native_bytes_preserved=True));save(O/'DATA_SOURCES.json',dict(status='APPROVED_DESIGN_C42',data=j['data'],hardware_mapping_verified=False));save(O/'MANUAL_AUDIT.json',dict(items=j['manual_audit']['items'],open_items=j['open_items'],status='APPROVED_DESIGN_SCOPE_C42',full_manual_parity=False))
 mapping={(W/src).resolve():O/dst for src,dst in [('INFORMATION_REVIEW.json','REVIEW.json'),('REVIEW-INFORMATION.html','REVIEW.html'),('INFORMATION-GAP14.html','prototype.html'),('INFORMATION_REVIEW.md','SPEC.md'),('INFORMATION_CONTRACT.md','INFORMATION_CONTRACT.md'),('INFORMATION_GAP14_WORK_PLAN.md','provenance/INFORMATION_GAP14_WORK_PLAN.md')]}
 mapping.update({(A/n).resolve():O/'evidence'/n for n in reports})
 def relocate(src):
  body=src.read_text(encoding='utf-8');head,sep,scripts=body.partition('<script')
  def attr(m):
   u=urlsplit(m[3]);assert not u.scheme and not u.netloc
   if not u.path:return m[0]
   target=(src.parent/unquote(u.path)).resolve();dest=mapping.get(target,O/'assets/information-gap14'/target.relative_to(A) if target.is_relative_to(A) else target);ref=os.path.relpath(dest,O).replace('\\','/')
   if u.fragment:ref+='#'+u.fragment
   return m[1]+m[2]+ref+m[2]
  return re.sub(r'((?:href|src)=)(["\x27])(.*?)(?:\2)',attr,head)+sep+scripts
 html=relocate(W/'REVIEW-INFORMATION.html').replace('<main>','<main><div class="box"><strong>ĐÃ DUYỆT C42 · INFORMATION-B01.</strong> Chốt đúng GAP14 đã trình;nhãn draft/proposal trong bằng chứng giữ lịch sử. <a href="SPEC.md">SPEC</a> · <a href="APPROVAL_SCOPE.json">Scope</a>. Design-only;production provider/auth/controller/hardware chưa xác minh.</div>',1);(O/'REVIEW.html').write_text(html,encoding='utf-8');(O/'prototype.html').write_text(relocate(W/'INFORMATION-GAP14.html'),encoding='utf-8')
 (O/'INFORMATION_CONTRACT.md').write_text('> **Đã duyệt C42 / INFORMATION-B01.** Target design được duyệt đúng bản trình;source/technical gates giữ nguyên. Authoring labels dưới là lịch sử.\n\n'+(W/'INFORMATION_CONTRACT.md').read_text(encoding='utf-8'),encoding='utf-8')
 spec='# INFORMATION-B01 — GAP14 đã duyệt C42\n\nUser: “'+USER+'”.\n\n24 rule,11 fields,12 audit,24 states,52 native giữ byte. [Review](REVIEW.html) · [Scope](APPROVAL_SCOPE.json) · [Functions](FUNCTIONS.json) · [Contract](INFORMATION_CONTRACT.md).\n\nNM08/parent vàmọi package trước giữ nguyên. Draft/proposal labels giữ lịch sử;đây là duyệt thiết kế,không nghiệm thu prototype thành sản phẩm.\n\n'+'\n'.join('### '+c['id']+' · '+c['label']+'\n\n'+c['rule']+'\n' for c in j['contracts'])+'\n## Open dependencies\n\n'+'\n'.join('- '+s for s in j['open_items'])+'\n\n60product acceptance NOT_RUN;full_manual_parity=false. User giao tiếp GAP15 Statistics;không hardware permission.\n';(O/'SPEC.md').write_text(spec,encoding='utf-8')
 sourcepaths=[(R/s['path']).relative_to(D).as_posix() for s in j['sources']]+['approved/NAV-MENU/B01/BASELINE.json']
 manifest=dict(screen_id='INFORMATION',baseline_id='INFORMATION-B01',date='2026-11-11',approval=dict(layout='APPROVED',function_map='APPROVED',logical_data='APPROVED',decision='C42',evidence=USER,scope=scope['scope'],destination_screen_layouts_approved=False,prototype_as_is_approved=False),functions=fs,approved_function_ids=ids,unreviewed_function_ids=[],function_inventory=ids,design_review_complete=True,open_dependencies=j['open_items'],full_manual_parity=False,implementation_verified=False,hardware_authorized=False,product_acceptance='60 NOT_RUN',sources=[dict(path=p,sha256=sha(D/p)) for p in sourcepaths],artifacts=[dict(path=p.relative_to(O).as_posix(),sha256=sha(p)) for p in sorted(O.rglob('*')) if p.is_file()]);save(O/'BASELINE.json',manifest);save(A/'C42_PREPARE_VALIDATION.json',validate());print('Prepared INFORMATION-B01;registry unchanged.')
def publish():
 result=validate();before=read(A/'C42_BEFORE.json');auth=D/'APPROVALS.md';assert sha(auth)==before['authority_sha256'];browser=read(A/'C42_BROWSER_VALIDATION.json');assert browser['status']=='PASS' and browser['native_images']==52 and browser['review_checked'] and len(browser['checks'])==12
 text=auth.read_text(encoding='utf-8');reg=json.loads(re.search(PAT,text,re.S)[2]);entry=next(e for e in reg['screens'] if e['id']=='INFORMATION');assert not entry['baseline'];scope=read(O/'APPROVAL_SCOPE.json');m=read(O/'BASELINE.json');entry.update(layout='APPROVED',functions='APPROVED',baseline_id='INFORMATION-B01',baseline='approved/INFORMATION/B01/BASELINE.json',manifest_sha256=sha(O/'BASELINE.json'),approved_function_ids=m['approved_function_ids'],unreviewed_function_ids=[],readiness='APPROVED',review='approved/INFORMATION/B01/REVIEW.html',scope=scope['scope']);reg['history'].append(dict(id='APR-032',decision='C42',date='2026-11-11',screen='INFORMATION',baseline_ids=['INFORMATION-B01'],evidence=USER,scope=scope['scope']+' User requests next GAP15 Statistics draft.'))
 text=text.replace('| INFORMATION | Information / System versions and capabilities | NOT_REVIEWED | NOT_REVIEWED | — |','| INFORMATION | Information / System versions and capabilities | APPROVED | APPROVED | INFORMATION-B01 |');a=text.index('## GAP14 — Information đang trình thiết kế mới');b=text.index('## Bản đang có hiệu lực',a);note='## GAP14 — Information đã duyệt C42\n\n- User: “'+USER+'”. [INFORMATION-B01](approved/INFORMATION/B01/REVIEW.html) active;24rule/11fields/12audit/24states/52native đúng byte bản trình. Version/capability/provenance/quality/read-refresh/detail/return được duyệt;DEMO/provider/auth/OS/controller/per-axis/time/trust giữ giới hạn.\n- Task14 DONE thiết kế,rời pending.14/42task đã chốt. User giao tiếp GAP15 Statistics;NM08 vàmọi package cũ giữ nguyên.60product acceptance NOT_RUN;full_manual_parity=false.\n\n';text=text[:a]+note+text[b:];text=re.sub(PAT,lambda m:m[1]+json.dumps(reg,ensure_ascii=False,indent=2)+'\n'+m[3],text,flags=re.S);auth.write_text(text,encoding='utf-8')
 tasks=read(D/'MANUAL_GAP_TASKS.json');tasks['tasks'][13].update(status='DONE',review_status='APPROVED',approval='C42',baselines=['INFORMATION-B01'],approved_date='2026-11-11');tasks['tasks'][14].update(status='IN_PROGRESS',started_date='2026-11-11',authorization=USER);tasks.update(next_task='PB-GAP-15',next_task_after_approval='PB-GAP-16',next_task_note='GAP14 approved C42;user requests next Statistics draft. No product/hardware implementation.');save(D/'MANUAL_GAP_TASKS.json',tasks);save(A/'C42_FREEZE_VALIDATION.json',{**result,'browser_groups':len(browser['checks'])});print('Published C42 INFORMATION-B01;GAP15 IN_PROGRESS.')
if __name__=='__main__':
 assert len(sys.argv)==2 and sys.argv[1] in ['--prepare','--publish']
 prepare() if sys.argv[1]=='--prepare' else publish()
