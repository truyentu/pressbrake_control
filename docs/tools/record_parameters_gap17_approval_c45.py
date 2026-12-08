"""Freeze only the user-approved GAP17 dossier;previous approved packages remain immutable."""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit,unquote
import copy,hashlib,json,re,shutil,os,sys
R=Path(__file__).resolve().parents[2];D=R/'docs';W=D/'drafts/v0.1';A=W/'assets/parameters-gap17';O=D/'approved/PARAMETERS-QUIT/B01'
USER='ok,duyệt GAP-17 — Parameters/Quit và check xem có thể làm draft toàn bộ các GAP còn lại 1 lần để tôi duyệt 1 lần luôn dc ko ?';PAT=r'(<!-- APPROVAL_REGISTRY -->\s*```json\s*)(.*?)(```)'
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
 b=read(A/'C45_BEFORE.json');j=read(A/'C45_REVIEWED_DOSSIER.json');m=read(O/'BASELINE.json')
 for p,h in b['approved'].items():assert sha(D/p)==h,p
 for p,h in b['reviewed_files'].items():assert sha(W/p)==h,p
 for v in m['artifacts']:assert sha(O/v['path'])==v['sha256'],v['path']
 for s in m['sources']:assert sha(D/s['path'])==s['sha256'],s['path']
 assert len(m['functions'])==40 and m['functions']==read(O/'FUNCTIONS.json')['functions']
 assert [f['id'] for f in m['functions']]==[f'CP{i:02}' for i in range(1,25)]+[f'QT{i:02}' for i in range(1,17)]
 for contract in ['PARAMETERS_CONTRACT.md','QUIT_CONTRACT.md']:
  assert (O/contract).read_text(encoding='utf-8').endswith((W/contract).read_text(encoding='utf-8'))
 for c,f in zip(j['contracts'],m['functions']):assert c['id']==f['id'] and c['rule']==f['target_rule'] and f['approval_decision']=='C45'
 for v in j['variants']:assert sha(O/v['path'])==sha(W/v['path'])==v['sha256'].upper()
 for n in ['model.js','panel.css']:assert sha(O/'assets/parameters-gap17'/n)==sha(A/n)
 assert (O/'assets/parameters-gap17/panel.js').read_text(encoding='utf-8')==(A/'panel.js').read_text(encoding='utf-8').replace('REVIEW-PARAMETERS.html','REVIEW.html')
 count=0
 for n in ['REVIEW.html','prototype.html']:
  parser=Refs();parser.feed((O/n).read_text(encoding='utf-8'))
  for ref in parser.refs:
   u=urlsplit(ref);assert not u.scheme and not u.netloc,ref;p=(O/unquote(u.path)).resolve();assert p.is_relative_to(R) and p.is_file() and not p.is_relative_to(W),(n,ref)
   if u.fragment and p.suffix=='.html':q=Refs();q.feed(p.read_text(encoding='utf-8'));assert u.fragment in q.ids
   count+=1
 return dict(status='PASS',decision='C45',baseline='PARAMETERS-QUIT-B01',old_approved_files_unchanged=len(b['approved']),new_rules=40,native_images_preserved=68,local_references=count,product_acceptance='60 NOT_RUN')
def prepare():
 assert not O.exists(),'Do not replay interrupted preparation'
 auth=D/'APPROVALS.md';reg=json.loads(re.search(PAT,auth.read_text(encoding='utf-8'),re.S)[2]);entry=next(e for e in reg['screens'] if e['id']=='PARAMETERS-QUIT');assert not entry['baseline'] and reg['history'][-1]['decision']=='C44'
 j=read(W/'PARAMETERS_REVIEW.json');assert j['status']=='NOT_REVIEWED' and j['readiness']=='REVIEW_READY' and j['counts']==dict(new_rules=40,data=20,audit=16,states=32,native_images=68)
 final=read(A/'FINAL_VALIDATION.json');assert final['status']=='PASS' and final['browser_groups']==15 and final['model_tests']==46
 for p,h in final['artifacts'].items():assert sha(W/p)==h.upper(),p
 names=['PARAMETERS_REVIEW.json','REVIEW-PARAMETERS.html','PARAMETERS-GAP17.html','PARAMETERS_REVIEW.md','PARAMETERS_CONTRACT.md','QUIT_CONTRACT.md','PARAMETERS_GAP17_WORK_PLAN.md'];reports=['NATIVE_VARIANTS.json','MODEL_VALIDATION.json','BROWSER_VALIDATION.json','VISUAL_REVIEW.json','SOURCE_EVIDENCE.json','FINAL_VALIDATION.json'];runtime=['model.js','panel.js','panel.css'];critical=names+['assets/parameters-gap17/'+n for n in reports+runtime]
 before=dict(registry=reg,authority_sha256=sha(auth),approved={p.relative_to(D).as_posix():sha(p) for p in (D/'approved').rglob('*') if p.is_file()},reviewed_files={p:sha(W/p) for p in critical});assert len(before['approved'])==5444;save(A/'C45_BEFORE.json',before)
 for src,n in [(auth,'C45_BEFORE_APPROVALS.md'),(W/'PARAMETERS_REVIEW.json','C45_REVIEWED_DOSSIER.json'),(W/'REVIEW-PARAMETERS.html','C45_REVIEWED_HTML.html'),(D/'MANUAL_GAP_TASKS.json','C45_BEFORE_TASKS.json')]:cp(src,A/n)
 O.mkdir(parents=True)
 for v in j['variants']:cp(W/v['path'],O/v['path'])
 for n in runtime:cp(A/n,O/'assets/parameters-gap17'/n)
 p=O/'assets/parameters-gap17/panel.js';p.write_text(p.read_text(encoding='utf-8').replace('REVIEW-PARAMETERS.html','REVIEW.html'),encoding='utf-8')
 for n in reports:cp(A/n,O/'evidence'/n)
 for n in names:cp(W/n,O/'provenance'/n)
 fs=[{**copy.deepcopy(c),'target_rule':c['rule'],'decision':'APPROVED_PRESENTED_TARGET_C45','approval_decision':'C45','status':'APPROVED','implementation_gate':'DESIGN_ONLY_PRODUCTION_PROVIDERS_AUTH_HARDWARE_UNVERIFIED','prototype_current_behavior_is_approved':False} for c in j['contracts']];ids=[f['id'] for f in fs]
 scope=dict(decision='C45',record='APR-035',user_statement=USER,baseline_id='PARAMETERS-QUIT-B01',new_function_ids=ids,reviewed_dossier_sha256=sha(W/'PARAMETERS_REVIEW.json'),reviewed_html_sha256=sha(W/'REVIEW-PARAMETERS.html'),native_images=68,scope='Presented GAP17 Parameters/Quit target proposals:40 new rules CP01-CP24/QT01-QT16,20 data,16 audit,32 states,68 native bytes preserved. Real controller/calibration/limits remain NO_SCHEMA/locked. DEMO_EDITOR/1 only tests Service/raw/validation/diff/Save/Cancel/revision/receipt/runtime/restart/audit contracts. Root-menu HMI Quit checks dirty owners/fresh independent Stopped/pending jobs/binding/ownership release/lifecycle receipts/error/unknown/reconcile;not physical Stop or real process/OS close. NM07/NM03 source OPEN/HOLD and all parent scope unchanged. Production auth/schema/config journal/CAS/storage/runtime/boot/ownership/lifecycle/owner registry/hardware unverified. Both Parameters and Quit contracts included. No product/hardware acceptance',implementation_verified=False,hardware_authorized=False,full_manual_parity=False,product_acceptance='60 NOT_RUN');save(O/'APPROVAL_SCOPE.json',scope)
 save(O/'FUNCTIONS.json',dict(screen_id='PARAMETERS-QUIT',baseline_id='PARAMETERS-QUIT-B01',functions=fs,approved_function_ids=ids,unreviewed_function_ids=[]))
 frozen=copy.deepcopy(j);frozen.update(status='APPROVED',readiness='APPROVED',approval_decision='C45',baseline_id='PARAMETERS-QUIT-B01',functions=fs,contracts=copy.deepcopy(fs),prototype='prototype.html',review='REVIEW.html');save(O/'REVIEW.json',frozen);save(O/'UI_VARIANTS.json',dict(variants=j['variants'],native_bytes_preserved=True));save(O/'DATA_SOURCES.json',dict(status='APPROVED_DESIGN_C45',data=j['data'],hardware_mapping_verified=False));save(O/'MANUAL_AUDIT.json',dict(items=j['manual_audit']['items'],open_items=j['open_items'],status='APPROVED_DESIGN_SCOPE_C45',full_manual_parity=False))
 mapping={(W/src).resolve():O/dst for src,dst in [('PARAMETERS_REVIEW.json','REVIEW.json'),('REVIEW-PARAMETERS.html','REVIEW.html'),('PARAMETERS-GAP17.html','prototype.html'),('PARAMETERS_REVIEW.md','SPEC.md'),('PARAMETERS_CONTRACT.md','PARAMETERS_CONTRACT.md'),('QUIT_CONTRACT.md','QUIT_CONTRACT.md'),('PARAMETERS_GAP17_WORK_PLAN.md','provenance/PARAMETERS_GAP17_WORK_PLAN.md')]}
 mapping.update({(A/n).resolve():O/'evidence'/n for n in reports})
 def relocate(src):
  body=src.read_text(encoding='utf-8');head,sep,scripts=body.partition('<script')
  def attr(m):
   u=urlsplit(m[3]);assert not u.scheme and not u.netloc
   if not u.path:return m[0]
   target=(src.parent/unquote(u.path)).resolve();dest=mapping.get(target,O/'assets/parameters-gap17'/target.relative_to(A) if target.is_relative_to(A) else target);ref=os.path.relpath(dest,O).replace('\\','/')
   if u.fragment:ref+='#'+u.fragment
   return m[1]+m[2]+ref+m[2]
  return re.sub(r'((?:href|src)=)(["\x27])(.*?)(?:\2)',attr,head)+sep+scripts
 html=relocate(W/'REVIEW-PARAMETERS.html').replace('<main>','<main><div class="box"><strong>ĐÃ DUYỆT C45 · PARAMETERS-QUIT-B01.</strong> Chốt đúng GAP17 đã trình;nhãn draft/proposal trong bằng chứng giữ lịch sử. <a href="SPEC.md">SPEC</a> · <a href="APPROVAL_SCOPE.json">Scope</a>. Design-only;production provider/auth/controller/hardware chưa xác minh.</div>',1);(O/'REVIEW.html').write_text(html,encoding='utf-8');(O/'prototype.html').write_text(relocate(W/'PARAMETERS-GAP17.html'),encoding='utf-8')
 for contract in ['PARAMETERS_CONTRACT.md','QUIT_CONTRACT.md']:
  (O/contract).write_text('> **Đã duyệt C45 / PARAMETERS-QUIT-B01.** Chốt đúng thiết kế đã trình; source/technical gates giữ nguyên. Authoring labels dưới là lịch sử.\n\n'+(W/contract).read_text(encoding='utf-8'),encoding='utf-8')
 spec='# PARAMETERS-QUIT-B01 — GAP17 đã duyệt C45\n\nUser: “'+USER+'”.\n\n40 rule,20 data,16 audit,32 states,68 native giữ byte. [Review](REVIEW.html) · [Scope](APPROVAL_SCOPE.json) · [Functions](FUNCTIONS.json) · [Parameters contract](PARAMETERS_CONTRACT.md) · [Quit contract](QUIT_CONTRACT.md).\n\nNM03/NM07 và mọi parent/package trước giữ nguyên. Source schema/access/Quit semantics của OEM vẫn OPEN/HOLD. Parameters thật NO_SCHEMA/khóa; DEMO_EDITOR/1 không phải tham số máy. Quit là đề xuất HMI_CLOSE;không phát Stop hoặc đóng process/OS thật. Draft/proposal labels giữ lịch sử;đây là duyệt thiết kế,không nghiệm thu prototype thành sản phẩm.\n\n'+'\n'.join('### '+c['id']+' · '+c['label']+'\n\n'+c['rule']+'\n' for c in j['contracts'])+'\n## Open dependencies\n\n'+'\n'.join('- '+x for x in j['open_items'])+'\n\n60 product acceptance NOT_RUN;full_manual_parity=false. User yêu cầu đánh giá khả năng gom draft các GAP còn lại;chưa duyệt các scope đó và không cấp hardware permission.\n';(O/'SPEC.md').write_text(spec,encoding='utf-8')
 sourcepaths=[(R/s['path']).relative_to(D).as_posix() for s in j['sources']]+['approved/NAV-MENU/B01/BASELINE.json']
 manifest=dict(screen_id='PARAMETERS-QUIT',baseline_id='PARAMETERS-QUIT-B01',date='2026-11-11',approval=dict(layout='APPROVED',function_map='APPROVED',logical_data='APPROVED',decision='C45',evidence=USER,scope=scope['scope'],destination_screen_layouts_approved=False,prototype_as_is_approved=False),functions=fs,approved_function_ids=ids,unreviewed_function_ids=[],function_inventory=ids,design_review_complete=True,open_dependencies=j['open_items'],full_manual_parity=False,implementation_verified=False,hardware_authorized=False,product_acceptance='60 NOT_RUN',sources=[dict(path=p,sha256=sha(D/p)) for p in sourcepaths],artifacts=[dict(path=p.relative_to(O).as_posix(),sha256=sha(p)) for p in sorted(O.rglob('*')) if p.is_file()]);save(O/'BASELINE.json',manifest);save(A/'C45_PREPARE_VALIDATION.json',validate());print('Prepared PARAMETERS-QUIT-B01;registry unchanged.')
def publish():
 result=validate();before=read(A/'C45_BEFORE.json');auth=D/'APPROVALS.md';assert sha(auth)==before['authority_sha256'];browser=read(A/'C45_BROWSER_VALIDATION.json');assert browser['status']=='PASS' and browser['native_images']==68 and browser['review_checked'] and len(browser['checks'])==15
 text=auth.read_text(encoding='utf-8');reg=json.loads(re.search(PAT,text,re.S)[2]);entry=next(e for e in reg['screens'] if e['id']=='PARAMETERS-QUIT');assert not entry['baseline'];scope=read(O/'APPROVAL_SCOPE.json');m=read(O/'BASELINE.json');entry.update(layout='APPROVED',functions='APPROVED',baseline_id='PARAMETERS-QUIT-B01',baseline='approved/PARAMETERS-QUIT/B01/BASELINE.json',manifest_sha256=sha(O/'BASELINE.json'),approved_function_ids=m['approved_function_ids'],unreviewed_function_ids=[],readiness='APPROVED',review='approved/PARAMETERS-QUIT/B01/REVIEW.html',scope=scope['scope']);reg['history'].append(dict(id='APR-035',decision='C45',date='2026-11-11',screen='PARAMETERS-QUIT',baseline_ids=['PARAMETERS-QUIT-B01'],evidence=USER,scope=scope['scope']+' User asks assessment of one combined draft/review for remaining GAPs;no approval of unpresented scope.'))
 row='| PARAMETERS-QUIT | Parameters / Quit - Service editing and HMI exit | NOT_REVIEWED | NOT_REVIEWED | — |';assert row in text;text=text.replace(row,'| PARAMETERS-QUIT | Parameters / Quit - Service editing and HMI exit | APPROVED | APPROVED | PARAMETERS-QUIT-B01 |');a=text.index('## GAP17 — Parameters / Quit đang trình target proposals');b=text.index('## Bản đang có hiệu lực',a);note='## GAP17 — Parameters / Quit đã duyệt C45\n\n- User: “'+USER+'”. [PARAMETERS-QUIT-B01](approved/PARAMETERS-QUIT/B01/REVIEW.html) active;40 rule/20 data/16 audit/32 states/68 native đúng byte bản trình. Chốt cả Parameters và Quit contract. Real parameters NO_SCHEMA/khóa;DEMO_EDITOR/1 không là tham số máy. Quit HMI_CLOSE proposal không là Stop hoặc đóng OS/process thật.\n- NM03/NM07 OPEN/HOLD và mọi parent/package cũ giữ nguyên. Production auth/schema/config journal/runtime/boot/ownership/lifecycle/owner registry/hardware giữ giới hạn. Task17 DONE thiết kế,rời pending;17/42 task đã chốt. User yêu cầu đánh giá gom draft các GAP còn lại;chưa duyệt scope mới.60 product acceptance NOT_RUN;full_manual_parity=false.\n\n';text=text[:a]+note+text[b:];text=re.sub(PAT,lambda m:m[1]+json.dumps(reg,ensure_ascii=False,indent=2)+'\n'+m[3],text,flags=re.S);auth.write_text(text,encoding='utf-8')
 tasks=read(D/'MANUAL_GAP_TASKS.json');tasks['tasks'][16].update(status='DONE',review_status='APPROVED',approval='C45',baselines=['PARAMETERS-QUIT-B01'],approved_date='2026-11-11');assert tasks['tasks'][17]['status']=='PLANNED';tasks.update(next_task='PB-GAP-18',next_task_after_approval=None,next_task_note='GAP17 approved C45;assess combined draft/review for remaining GAPs. GAP18 not started;19-28/41 remain planned,29-40 deferred,42 separate. No approval or product/hardware execution for remaining scope.');save(D/'MANUAL_GAP_TASKS.json',tasks);save(A/'C45_FREEZE_VALIDATION.json',{**result,'browser_groups':len(browser['checks'])});print('Published C45 PARAMETERS-QUIT-B01;remaining-task statuses unchanged.')
if __name__=='__main__':
 assert len(sys.argv)==2 and sys.argv[1] in ['--prepare','--publish']
 prepare() if sys.argv[1]=='--prepare' else publish()
