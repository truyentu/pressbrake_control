"""Freeze only the user-approved GAP16 dossier;previous approved packages remain immutable."""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit,unquote
import copy,hashlib,json,re,shutil,os,sys
R=Path(__file__).resolve().parents[2];D=R/'docs';W=D/'drafts/v0.1';A=W/'assets/service-logs-gap16';O=D/'approved/SERVICE-LOGS/B01'
USER='duyệt GAP-16,tiếp tục **GAP-17 — Parameters/Quit**.';PAT=r'(<!-- APPROVAL_REGISTRY -->\s*```json\s*)(.*?)(```)'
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
 b=read(A/'C44_BEFORE.json');j=read(A/'C44_REVIEWED_DOSSIER.json');m=read(O/'BASELINE.json')
 for p,h in b['approved'].items():assert sha(D/p)==h,p
 for p,h in b['reviewed_files'].items():assert sha(W/p)==h,p
 for v in m['artifacts']:assert sha(O/v['path'])==v['sha256'],v['path']
 for s in m['sources']:assert sha(D/s['path'])==s['sha256'],s['path']
 assert len(m['functions'])==36 and m['functions']==read(O/'FUNCTIONS.json')['functions']
 for c,f in zip(j['contracts'],m['functions']):assert c['id']==f['id'] and c['rule']==f['target_rule'] and f['approval_decision']=='C44'
 for v in j['variants']:assert sha(O/v['path'])==sha(W/v['path'])==v['sha256'].upper()
 for n in ['model.js','panel.css']:assert sha(O/'assets/service-logs-gap16'/n)==sha(A/n)
 assert (O/'assets/service-logs-gap16/panel.js').read_text(encoding='utf-8')==(A/'panel.js').read_text(encoding='utf-8').replace('REVIEW-SERVICE-LOGS.html','REVIEW.html')
 count=0
 for n in ['REVIEW.html','prototype.html']:
  parser=Refs();parser.feed((O/n).read_text(encoding='utf-8'))
  for ref in parser.refs:
   u=urlsplit(ref);assert not u.scheme and not u.netloc,ref;p=(O/unquote(u.path)).resolve();assert p.is_relative_to(R) and p.is_file() and not p.is_relative_to(W),(n,ref)
   if u.fragment and p.suffix=='.html':q=Refs();q.feed(p.read_text(encoding='utf-8'));assert u.fragment in q.ids
   count+=1
 return dict(status='PASS',decision='C44',baseline='SERVICE-LOGS-B01',old_approved_files_unchanged=len(b['approved']),new_rules=36,native_images_preserved=68,local_references=count,product_acceptance='60 NOT_RUN')
def prepare():
 assert not O.exists(),'Do not replay interrupted preparation'
 auth=D/'APPROVALS.md';reg=json.loads(re.search(PAT,auth.read_text(encoding='utf-8'),re.S)[2]);entry=next(e for e in reg['screens'] if e['id']=='SERVICE-LOGS');assert not entry['baseline'] and reg['history'][-1]['decision']=='C43'
 j=read(W/'SERVICE_LOGS_REVIEW.json');assert j['status']=='NOT_REVIEWED' and j['readiness']=='REVIEW_READY' and j['counts']==dict(new_rules=36,data=18,audit=14,states=32,native_images=68)
 final=read(A/'FINAL_VALIDATION.json');assert final['status']=='PASS' and final['browser_groups']==15 and final['model_tests']==41
 for p,h in final['artifacts'].items():assert sha(W/p)==h.upper(),p
 names=['SERVICE_LOGS_REVIEW.json','REVIEW-SERVICE-LOGS.html','SERVICE-LOGS-GAP16.html','SERVICE_LOGS_REVIEW.md','SERVICE_LOGS_CONTRACT.md','SERVICE_LOGS_GAP16_WORK_PLAN.md'];reports=['NATIVE_VARIANTS.json','MODEL_VALIDATION.json','BROWSER_VALIDATION.json','VISUAL_REVIEW.json','SOURCE_EVIDENCE.json','FINAL_VALIDATION.json'];runtime=['model.js','panel.js','panel.css'];critical=names+['assets/service-logs-gap16/'+n for n in reports+runtime]
 before=dict(registry=reg,authority_sha256=sha(auth),approved={p.relative_to(D).as_posix():sha(p) for p in (D/'approved').rglob('*') if p.is_file()},reviewed_files={p:sha(W/p) for p in critical});assert len(before['approved'])==5350;save(A/'C44_BEFORE.json',before)
 for src,n in [(auth,'C44_BEFORE_APPROVALS.md'),(W/'SERVICE_LOGS_REVIEW.json','C44_REVIEWED_DOSSIER.json'),(W/'REVIEW-SERVICE-LOGS.html','C44_REVIEWED_HTML.html'),(D/'MANUAL_GAP_TASKS.json','C44_BEFORE_TASKS.json')]:cp(src,A/n)
 O.mkdir(parents=True)
 for v in j['variants']:cp(W/v['path'],O/v['path'])
 for n in runtime:cp(A/n,O/'assets/service-logs-gap16'/n)
 p=O/'assets/service-logs-gap16/panel.js';p.write_text(p.read_text(encoding='utf-8').replace('REVIEW-SERVICE-LOGS.html','REVIEW.html'),encoding='utf-8')
 for n in reports:cp(A/n,O/'evidence'/n)
 for n in names:cp(W/n,O/'provenance'/n)
 fs=[{**copy.deepcopy(c),'target_rule':c['rule'],'decision':'APPROVED_PRESENTED_TARGET_C44','approval_decision':'C44','status':'APPROVED','implementation_gate':'DESIGN_ONLY_PRODUCTION_PROVIDERS_AUTH_HARDWARE_UNVERIFIED','prototype_current_behavior_is_approved':False} for c in j['contracts']];ids=[f['id'] for f in fs]
 scope=dict(decision='C44',record='APR-034',user_statement=USER,baseline_id='SERVICE-LOGS-B01',new_function_ids=ids,reviewed_dossier_sha256=sha(W/'SERVICE_LOGS_REVIEW.json'),reviewed_html_sha256=sha(W/'REVIEW-SERVICE-LOGS.html'),native_images=68,scope='Presented GAP16 Service Logs target adaptation:36 new rules,18 data,14 audit,32 states,68 native bytes preserved. Service-onlysnapshot/filter/UTC/detail/exactPB12read-onlycontext,redaction/retention/export/exact-IDdelete/rotation/receipt/reconcile policies approved as presented. OEM Logs destination andNM10 OPEN/HOLD sourcegap remain. PB12/Transfer/parents unchanged. Production collector/auth/clock/redactionpolicy/durableaudit/storage/CAS/export/hardware unverified. No product/hardware acceptance.',implementation_verified=False,hardware_authorized=False,full_manual_parity=False,product_acceptance='60 NOT_RUN');save(O/'APPROVAL_SCOPE.json',scope)
 save(O/'FUNCTIONS.json',dict(screen_id='SERVICE-LOGS',baseline_id='SERVICE-LOGS-B01',functions=fs,approved_function_ids=ids,unreviewed_function_ids=[]))
 frozen=copy.deepcopy(j);frozen.update(status='APPROVED',readiness='APPROVED',approval_decision='C44',baseline_id='SERVICE-LOGS-B01',functions=fs,contracts=copy.deepcopy(fs),prototype='prototype.html',review='REVIEW.html');save(O/'REVIEW.json',frozen);save(O/'UI_VARIANTS.json',dict(variants=j['variants'],native_bytes_preserved=True));save(O/'DATA_SOURCES.json',dict(status='APPROVED_DESIGN_C44',data=j['data'],hardware_mapping_verified=False));save(O/'MANUAL_AUDIT.json',dict(items=j['manual_audit']['items'],open_items=j['open_items'],status='APPROVED_DESIGN_SCOPE_C44',full_manual_parity=False))
 mapping={(W/src).resolve():O/dst for src,dst in [('SERVICE_LOGS_REVIEW.json','REVIEW.json'),('REVIEW-SERVICE-LOGS.html','REVIEW.html'),('SERVICE-LOGS-GAP16.html','prototype.html'),('SERVICE_LOGS_REVIEW.md','SPEC.md'),('SERVICE_LOGS_CONTRACT.md','SERVICE_LOGS_CONTRACT.md'),('SERVICE_LOGS_GAP16_WORK_PLAN.md','provenance/SERVICE_LOGS_GAP16_WORK_PLAN.md')]}
 mapping.update({(A/n).resolve():O/'evidence'/n for n in reports})
 def relocate(src):
  body=src.read_text(encoding='utf-8');head,sep,scripts=body.partition('<script')
  def attr(m):
   u=urlsplit(m[3]);assert not u.scheme and not u.netloc
   if not u.path:return m[0]
   target=(src.parent/unquote(u.path)).resolve();dest=mapping.get(target,O/'assets/service-logs-gap16'/target.relative_to(A) if target.is_relative_to(A) else target);ref=os.path.relpath(dest,O).replace('\\','/')
   if u.fragment:ref+='#'+u.fragment
   return m[1]+m[2]+ref+m[2]
  return re.sub(r'((?:href|src)=)(["\x27])(.*?)(?:\2)',attr,head)+sep+scripts
 html=relocate(W/'REVIEW-SERVICE-LOGS.html').replace('<main>','<main><div class="box"><strong>ĐÃ DUYỆT C44 · SERVICE-LOGS-B01.</strong> Chốt đúng GAP16 đã trình;nhãn draft/proposal trong bằng chứng giữ lịch sử. <a href="SPEC.md">SPEC</a> · <a href="APPROVAL_SCOPE.json">Scope</a>. Design-only;production provider/auth/controller/hardware chưa xác minh.</div>',1);(O/'REVIEW.html').write_text(html,encoding='utf-8');(O/'prototype.html').write_text(relocate(W/'SERVICE-LOGS-GAP16.html'),encoding='utf-8')
 (O/'SERVICE_LOGS_CONTRACT.md').write_text('> **Đã duyệt C44 / SERVICE-LOGS-B01.** Target design được duyệt đúng bản trình;source/technical gates giữ nguyên. Authoring labels dưới là lịch sử.\n\n'+(W/'SERVICE_LOGS_CONTRACT.md').read_text(encoding='utf-8'),encoding='utf-8')
 spec='# SERVICE-LOGS-B01 — GAP16 đã duyệt C44\n\nUser: “'+USER+'”.\n\n36 rule,18 data,14 audit,32 states,68 native giữ byte. [Review](REVIEW.html) · [Scope](APPROVAL_SCOPE.json) · [Functions](FUNCTIONS.json) · [Contract](SERVICE_LOGS_CONTRACT.md).\n\nNM10/parent vàmọi package trước giữ nguyên. Draft/proposal labels giữ lịch sử;đây là duyệt thiết kế,không nghiệm thu prototype thành sản phẩm.\n\n'+'\n'.join('### '+c['id']+' · '+c['label']+'\n\n'+c['rule']+'\n' for c in j['contracts'])+'\n## Open dependencies\n\n'+'\n'.join('- '+s for s in j['open_items'])+'\n\n60product acceptance NOT_RUN;full_manual_parity=false. User giao tiếp GAP17 Parameters/Quit;không hardware permission.\n';(O/'SPEC.md').write_text(spec,encoding='utf-8')
 sourcepaths=[(R/s['path']).relative_to(D).as_posix() for s in j['sources']]+['approved/NAV-MENU/B01/BASELINE.json']
 manifest=dict(screen_id='SERVICE-LOGS',baseline_id='SERVICE-LOGS-B01',date='2026-11-11',approval=dict(layout='APPROVED',function_map='APPROVED',logical_data='APPROVED',decision='C44',evidence=USER,scope=scope['scope'],destination_screen_layouts_approved=False,prototype_as_is_approved=False),functions=fs,approved_function_ids=ids,unreviewed_function_ids=[],function_inventory=ids,design_review_complete=True,open_dependencies=j['open_items'],full_manual_parity=False,implementation_verified=False,hardware_authorized=False,product_acceptance='60 NOT_RUN',sources=[dict(path=p,sha256=sha(D/p)) for p in sourcepaths],artifacts=[dict(path=p.relative_to(O).as_posix(),sha256=sha(p)) for p in sorted(O.rglob('*')) if p.is_file()]);save(O/'BASELINE.json',manifest);save(A/'C44_PREPARE_VALIDATION.json',validate());print('Prepared SERVICE-LOGS-B01;registry unchanged.')
def publish():
 result=validate();before=read(A/'C44_BEFORE.json');auth=D/'APPROVALS.md';assert sha(auth)==before['authority_sha256'];browser=read(A/'C44_BROWSER_VALIDATION.json');assert browser['status']=='PASS' and browser['native_images']==68 and browser['review_checked'] and len(browser['checks'])==15
 text=auth.read_text(encoding='utf-8');reg=json.loads(re.search(PAT,text,re.S)[2]);entry=next(e for e in reg['screens'] if e['id']=='SERVICE-LOGS');assert not entry['baseline'];scope=read(O/'APPROVAL_SCOPE.json');m=read(O/'BASELINE.json');entry.update(layout='APPROVED',functions='APPROVED',baseline_id='SERVICE-LOGS-B01',baseline='approved/SERVICE-LOGS/B01/BASELINE.json',manifest_sha256=sha(O/'BASELINE.json'),approved_function_ids=m['approved_function_ids'],unreviewed_function_ids=[],readiness='APPROVED',review='approved/SERVICE-LOGS/B01/REVIEW.html',scope=scope['scope']);reg['history'].append(dict(id='APR-034',decision='C44',date='2026-11-11',screen='SERVICE-LOGS',baseline_ids=['SERVICE-LOGS-B01'],evidence=USER,scope=scope['scope']+' User requests next GAP17 Parameters/Quit draft.'))
 text=text.replace('| SERVICE-LOGS | Service Logs / Diagnostic log viewer | NOT_REVIEWED | NOT_REVIEWED | — |','| SERVICE-LOGS | Service Logs / Diagnostic log viewer | APPROVED | APPROVED | SERVICE-LOGS-B01 |');a=text.index('## GAP16 — Service Logs đang trình target adaptation');b=text.index('## Bản đang có hiệu lực',a);note='## GAP16 — Service Logs đã duyệt C44\n\n- User: “'+USER+'”. [SERVICE-LOGS-B01](approved/SERVICE-LOGS/B01/REVIEW.html) active;36rule/18data/14audit/32states/68native đúng byte bản trình. Service-only Logs target adaptation được duyệt;OEMdestination/NM10 OPEN/HOLD vàprovider/auth/clock/storage/export/PB12scope giữ giới hạn.\n- Task16 DONE thiết kế,rời pending.16/42task đã chốt. User giao tiếp GAP17 Parameters/Quit;NM10 vàmọi package cũ giữ nguyên.60product acceptance NOT_RUN;full_manual_parity=false.\n\n';text=text[:a]+note+text[b:];text=re.sub(PAT,lambda m:m[1]+json.dumps(reg,ensure_ascii=False,indent=2)+'\n'+m[3],text,flags=re.S);auth.write_text(text,encoding='utf-8')
 tasks=read(D/'MANUAL_GAP_TASKS.json');tasks['tasks'][15].update(status='DONE',review_status='APPROVED',approval='C44',baselines=['SERVICE-LOGS-B01'],approved_date='2026-11-11');tasks['tasks'][16].update(status='IN_PROGRESS',started_date='2026-11-11',authorization=USER);tasks.update(next_task='PB-GAP-17',next_task_after_approval='PB-GAP-18',next_task_note='GAP16 approved C44;user requests next Parameters/Quit draft. No product/hardware implementation.');save(D/'MANUAL_GAP_TASKS.json',tasks);save(A/'C44_FREEZE_VALIDATION.json',{**result,'browser_groups':len(browser['checks'])});print('Published C44 SERVICE-LOGS-B01;GAP17 IN_PROGRESS.')
if __name__=='__main__':
 assert len(sys.argv)==2 and sys.argv[1] in ['--prepare','--publish']
 prepare() if sys.argv[1]=='--prepare' else publish()
