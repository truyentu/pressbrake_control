"""Prepare/publish the exact C41-reviewed Backup design. Never modify previous approved packages."""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit,unquote
import copy,hashlib,json,os,re,shutil,sys
R=Path(__file__).resolve().parents[2];D=R/'docs';W=D/'drafts/v0.1';A=W/'assets/backup-gap13';O=D/'approved/BACKUP-RESTORE/B01'
USER='duyệt GAP-13 — Backup/Restore,fix gap tiếp theo';PAT=r'(<!-- APPROVAL_REGISTRY -->\s*```json\s*)(.*?)(```)'
def read(p):return json.loads(p.read_text(encoding='utf-8'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest().upper()
def save(p,x):p.parent.mkdir(parents=True,exist_ok=True);p.write_text(json.dumps(x,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
def cp(src,dst):dst.parent.mkdir(parents=True,exist_ok=True);assert not dst.exists(),dst;shutil.copyfile(src,dst);assert sha(src)==sha(dst)
class Refs(HTMLParser):
 def __init__(self):super().__init__();self.refs=[]
 def handle_starttag(self,t,attrs):self.refs.extend(v for k,v in attrs if k in ['src','href'] and v)
def validate():
 before=read(A/'C41_BEFORE.json');j=read(A/'C41_REVIEWED_DOSSIER.json');m=read(O/'BASELINE.json')
 for p,h in before['approved'].items():assert sha(D/p)==h,p
 for p,h in before['reviewed_files'].items():assert sha(W/p)==h,p
 for a in m['artifacts']:assert sha(O/a['path'])==a['sha256'],a['path']
 for s in m['sources']:assert sha(D/s['path'])==s['sha256'],s['path']
 assert len(m['functions'])==32 and m['functions']==read(O/'FUNCTIONS.json')['functions']
 for c,f in zip(j['contracts'],m['functions']):assert c['id']==f['id'] and c['rule']==f['target_rule'] and f['approval_decision']=='C41'
 for v in j['variants']:assert sha(O/v['path'])==sha(W/v['path'])==v['sha256'].upper(),v['id']
 for n in ['codec.js','fixtures.js','model.js','panel.css']:assert sha(O/'assets/backup-gap13'/n)==sha(A/n)
 assert (O/'assets/backup-gap13/panel.js').read_text(encoding='utf-8')==(A/'panel.js').read_text(encoding='utf-8').replace('REVIEW-BACKUP-RESTORE.html','REVIEW.html')
 count=0
 for n in ['REVIEW.html','prototype.html']:
  parser=Refs();parser.feed((O/n).read_text(encoding='utf-8'))
  for ref in parser.refs:
   u=urlsplit(ref);assert not u.scheme and not u.netloc,ref
   p=(O/unquote(u.path)).resolve();assert p.is_relative_to(R) and p.is_file() and not p.is_relative_to(W),(n,ref)
   if u.fragment and p.suffix!='.pdf':assert 'id="'+unquote(u.fragment)+'"' in p.read_text(encoding='utf-8'),ref
   count+=1
 return {'status':'PASS','decision':'C41','baseline':'BACKUP-RESTORE-B01','old_approved_files_unchanged':len(before['approved']),'new_rules':32,'native_images_preserved':84,'local_references':count,'product_acceptance':'60 NOT_RUN'}
def prepare():
 assert not O.exists(),'Do not replay an interrupted preparation'
 auth=D/'APPROVALS.md';reg=json.loads(re.search(PAT,auth.read_text(encoding='utf-8'),re.S)[2]);entry=next(e for e in reg['screens'] if e['id']=='BACKUP-RESTORE');assert not entry['baseline'] and entry['layout']=='NOT_REVIEWED' and reg['history'][-1]['decision']=='C40'
 j=read(W/'BACKUP_RESTORE_REVIEW.json');assert j['status']=='NOT_REVIEWED' and j['readiness']=='REVIEW_READY' and j['counts']=={'new_rules':32,'changed_baseline_rules':0,'data':18,'audit':16,'states':40,'native':84}
 final=read(A/'FINAL_VALIDATION.json');assert final['status']=='PASS'
 for p,h in final['verified_artifact_hashes'].items():assert sha(W/p)==h.upper(),p
 names=['BACKUP_RESTORE_REVIEW.json','REVIEW-BACKUP-RESTORE.html','BACKUP-RESTORE-GAP13.html','BACKUP_RESTORE_REVIEW.md','BACKUP_RESTORE_CONTRACT.md','BACKUP_GAP13_WORK_PLAN.md'];critical=names+['assets/backup-gap13/'+n for n in ['codec.js','fixtures.js','model.js','panel.js','panel.css','NATIVE_VARIANTS.json','MODEL_VALIDATION.json','BROWSER_VALIDATION.json','VISUAL_REVIEW.json','SOURCE_EVIDENCE.json','FINAL_VALIDATION.json']]
 before={'registry':reg,'authority_sha256':sha(auth),'approved':{p.relative_to(D).as_posix():sha(p) for p in (D/'approved').rglob('*') if p.is_file()},'reviewed_files':{p:sha(W/p) for p in critical}};assert len(before['approved'])==5067;save(A/'C41_BEFORE.json',before)
 for src,n in [(auth,'C41_BEFORE_APPROVALS.md'),(W/'BACKUP_RESTORE_REVIEW.json','C41_REVIEWED_DOSSIER.json'),(W/'REVIEW-BACKUP-RESTORE.html','C41_REVIEWED_HTML.html'),(D/'MANUAL_GAP_TASKS.json','C41_BEFORE_TASKS.json')]:cp(src,A/n)
 O.mkdir(parents=True)
 for v in j['variants']:cp(W/v['path'],O/v['path'])
 for n in ['codec.js','fixtures.js','model.js','panel.js','panel.css']:cp(A/n,O/'assets/backup-gap13'/n)
 p=O/'assets/backup-gap13/panel.js';p.write_text(p.read_text(encoding='utf-8').replace('REVIEW-BACKUP-RESTORE.html','REVIEW.html'),encoding='utf-8')
 for n in ['MODEL_VALIDATION.json','BROWSER_VALIDATION.json','VISUAL_REVIEW.json','SOURCE_EVIDENCE.json','FINAL_VALIDATION.json']:cp(A/n,O/'evidence'/n)
 for n in names:cp(W/n,O/'provenance'/n)
 fs=[{**copy.deepcopy(c),'target_rule':c['rule'],'decision':'APPROVED_PRESENTED_TARGET_C41','approval_decision':'C41','status':'APPROVED','implementation_gate':'DESIGN_ONLY_TECHNICAL_DEPENDENCIES_REMAIN','prototype_current_behavior_is_approved':False} for c in j['contracts']];ids=[f['id'] for f in fs]
 save(O/'FUNCTIONS.json',{'screen_id':'BACKUP-RESTORE','baseline_id':'BACKUP-RESTORE-B01','functions':fs,'approved_function_ids':ids,'unreviewed_function_ids':[]})
 scope={'decision':'C41','record':'APR-031','user_statement':USER,'baseline_id':'BACKUP-RESTORE-B01','new_function_ids':ids,'reviewed_dossier_sha256':sha(W/'BACKUP_RESTORE_REVIEW.json'),'reviewed_html_sha256':sha(W/'REVIEW-BACKUP-RESTORE.html'),'native_images':84,'scope':'Presented GAP13 Backup/Restore destination:32 new rules,18 data,16 audit,40 states,84 native bytes preserved. Target Service/binding/trust/dry-run/preimage/rollback/restart/post-verify policies approved as presented. Opaque DEMO tokens are not actual parameter schema;OEM/auth/storage/durability/controller/hardware limits remain. Parent layouts/rules unchanged;no product/hardware acceptance.','implementation_verified':False,'hardware_authorized':False,'full_manual_parity':False,'product_acceptance':'60 NOT_RUN'};save(O/'APPROVAL_SCOPE.json',scope)
 frozen=copy.deepcopy(j);frozen.update(status='APPROVED',approval_decision='C41',baseline_id='BACKUP-RESTORE-B01',functions=fs,prototype='prototype.html',review='REVIEW.html')
 for c in frozen['contracts']:c.update(status='APPROVED',approval_decision='C41')
 save(O/'REVIEW.json',frozen);save(O/'UI_VARIANTS.json',{'variants':j['variants'],'native_bytes_preserved':True});save(O/'DATA_SOURCES.json',{'status':'APPROVED_DESIGN_C41','data':j['data'],'hardware_mapping_verified':False});save(O/'MANUAL_AUDIT.json',{'items':j['manual_audit'],'open_items':j['open_items'],'full_manual_parity':False})
 mapping={(W/src).resolve():O/dst for src,dst in [('BACKUP_RESTORE_REVIEW.json','REVIEW.json'),('REVIEW-BACKUP-RESTORE.html','REVIEW.html'),('BACKUP-RESTORE-GAP13.html','prototype.html'),('BACKUP_RESTORE_REVIEW.md','SPEC.md'),('BACKUP_RESTORE_CONTRACT.md','BACKUP_RESTORE_CONTRACT.md'),('BACKUP_GAP13_WORK_PLAN.md','provenance/BACKUP_GAP13_WORK_PLAN.md')]}
 def relocate(src):
  body=src.read_text(encoding='utf-8');head,sep,scripts=body.partition('<script')
  def attr(m):
   u=urlsplit(m[3]);assert not u.scheme and not u.netloc
   if not u.path:return m[0]
   target=(src.parent/unquote(u.path)).resolve();dest=O/'assets/backup-gap13'/target.relative_to(A) if target.is_relative_to(A) else mapping.get(target,target);ref=os.path.relpath(dest,O).replace('\\','/')
   if u.query:ref+='?'+u.query
   if u.fragment:ref+='#'+u.fragment
   return m[1]+m[2]+ref+m[2]
  return re.sub(r'((?:href|src)=)(["\x27])(.*?)(?:\2)',attr,head)+sep+scripts
 html=relocate(W/'REVIEW-BACKUP-RESTORE.html').replace('<main>','<main><div class="box"><strong>ĐÃ DUYỆT C41 · BACKUP-RESTORE-B01.</strong> Chốt đúng GAP13 đã trình;nhãn draft/proposal bên dưới vàtrong ảnh giữ lịch sử. <a href="SPEC.md">SPEC hiện hành</a> · <a href="APPROVAL_SCOPE.json">Scope</a>. Không nghiệm thu parameter/controller write/restart/hardware.</div>',1);(O/'REVIEW.html').write_text(html,encoding='utf-8');(O/'prototype.html').write_text(relocate(W/'BACKUP-RESTORE-GAP13.html'),encoding='utf-8')
 (O/'BACKUP_RESTORE_CONTRACT.md').write_text('> **Đã duyệt C41 / BACKUP-RESTORE-B01.** Chốt target policies đúng scope;giới hạn nguồn/kỹ thuật giữ nguyên. Nội dung authoring dưới giữ lịch sử.\n\n'+(W/'BACKUP_RESTORE_CONTRACT.md').read_text(encoding='utf-8'),encoding='utf-8')
 spec='# BACKUP-RESTORE-B01 — GAP13 đã duyệt C41\n\nUser: “'+USER+'”.\n\n32 rule,18 data,16 audit,40 states,84 native giữ nguyên byte. [So ảnh](REVIEW.html) · [Scope](APPROVAL_SCOPE.json) · [Functions](FUNCTIONS.json) · [Contract](BACKUP_RESTORE_CONTRACT.md).\n\nParent C33/C39/C40 vàNM11 giữ nguyên. Nhãn draft/proposal trong bằng chứng là lịch sử;C41 duyệt target design,không duyệt prototype as-is thành sản phẩm.\n\n'+'\n'.join('### '+c['id']+' · '+c['label']+'\n\n'+c['rule']+'\n' for c in j['contracts'])+'\n## Giới hạn giữ nguyên\n\n'+'\n'.join('- '+x for x in j['open_items'])+'\n\nFull manual parity=false;60 product acceptance NOT_RUN. User giao tiếp GAP14 Information;không quyền ghi hoặc khởi động máy thật.\n';(O/'SPEC.md').write_text(spec,encoding='utf-8')
 manifest={'screen_id':'BACKUP-RESTORE','baseline_id':'BACKUP-RESTORE-B01','date':'2026-11-11','approval':{'layout':'APPROVED','function_map':'APPROVED','logical_data':'APPROVED','decision':'C41','evidence':USER,'scope':scope['scope'],'destination_screen_layouts_approved':False,'prototype_as_is_approved':False},'functions':fs,'approved_function_ids':ids,'unreviewed_function_ids':[],'function_inventory':ids,'design_review_complete':True,'open_dependencies':j['open_items'],'full_manual_parity':False,'implementation_verified':False,'hardware_authorized':False,'product_acceptance':'60 NOT_RUN','sources':[{'path':x['path'],'sha256':x['sha256'].upper()} for x in j['sources']],'artifacts':[{'path':p.relative_to(O).as_posix(),'sha256':sha(p)} for p in sorted(O.rglob('*')) if p.is_file()]};save(O/'BASELINE.json',manifest);save(A/'C41_PREPARE_VALIDATION.json',validate());print('Prepared BACKUP-RESTORE-B01;registry unchanged.')
def publish():
 result=validate();before=read(A/'C41_BEFORE.json');auth=D/'APPROVALS.md';assert sha(auth)==before['authority_sha256'];browser=read(A/'C41_BROWSER_VALIDATION.json');assert browser['status']=='PASS' and browser['native_images']==84 and browser['review_checked']
 text=auth.read_text(encoding='utf-8');reg=json.loads(re.search(PAT,text,re.S)[2]);entry=next(e for e in reg['screens'] if e['id']=='BACKUP-RESTORE');assert not entry['baseline'];m=read(O/'BASELINE.json');scope=read(O/'APPROVAL_SCOPE.json');entry.update(layout='APPROVED',functions='APPROVED',baseline_id='BACKUP-RESTORE-B01',baseline='approved/BACKUP-RESTORE/B01/BASELINE.json',manifest_sha256=sha(O/'BASELINE.json'),approved_function_ids=m['approved_function_ids'],unreviewed_function_ids=[],readiness='APPROVED',review='approved/BACKUP-RESTORE/B01/REVIEW.html',scope=scope['scope']);reg['history'].append({'id':'APR-031','decision':'C41','date':'2026-11-11','screen':'BACKUP-RESTORE','baseline_ids':['BACKUP-RESTORE-B01'],'evidence':USER,'scope':scope['scope']+' User explicitly requests the next GAP14 draft.'})
 text=text.replace('| BACKUP-RESTORE | Backup / Restore configuration | NOT_REVIEWED | NOT_REVIEWED | — |','| BACKUP-RESTORE | Backup / Restore configuration | APPROVED | APPROVED | BACKUP-RESTORE-B01 |');a=text.index('## GAP13 — Backup / Restore đang trình thiết kế mới');b=text.index('## Bản đang có hiệu lực',a);text=text[:a]+'## GAP13 — Backup / Restore đã duyệt C41\n\n- User: “'+USER+'”. [BACKUP-RESTORE-B01](approved/BACKUP-RESTORE/B01/REVIEW.html) active;32 rule/18data/16audit/40states/84native giữ byte. Target Service/binding/trust/dry-run/preimage/rollback/restart/post-verify chốt đúng bản trình;opaque DEMO không làparameter schema hoặchardware authorization.\n- Task13 DONE thiết kế,rời pending.13/42 task đã chốt. User giao tiếp GAP14 Information. Mọi package cũ vàparent C33/C39/C40/NM11 giữ nguyên;source/auth/storage/durability/controller/hardware giữ giới hạn.60productacceptanceNOT_RUN;full_manual_parity=false.\n\n'+text[b:];text=re.sub(PAT,lambda m:m[1]+json.dumps(reg,ensure_ascii=False,indent=2)+'\n'+m[3],text,flags=re.S);auth.write_text(text,encoding='utf-8')
 tasks=read(D/'MANUAL_GAP_TASKS.json');tasks['tasks'][12].update(status='DONE',review_status='APPROVED',approval='C41',baselines=['BACKUP-RESTORE-B01'],approved_date='2026-11-11');tasks['tasks'][13].update(status='IN_PROGRESS',started_date='2026-11-11',authorization=USER);tasks.update(next_task='PB-GAP-14',next_task_note='User approved GAP13 andexplicitly requested the next Information design draft. No product/hardware implementation.');save(D/'MANUAL_GAP_TASKS.json',tasks);save(A/'C41_FREEZE_VALIDATION.json',{**result,'browser_groups':len(browser['checks'])});print('Published C41 BACKUP-RESTORE-B01;GAP14 IN_PROGRESS.')
if __name__=='__main__':
 assert len(sys.argv)==2 and sys.argv[1] in ['--prepare','--publish']
 prepare() if sys.argv[1]=='--prepare' else publish()
