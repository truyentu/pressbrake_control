"""Prepare/publish the exact C40-reviewed Transfer destination; keep all prior packages immutable."""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit,unquote
import copy,hashlib,json,os,re,shutil,sys
R=Path(__file__).resolve().parents[2];D=R/'docs';W=D/'drafts/v0.1';A=W/'assets/transfer-gap12';O=D/'approved/TRANSFER/B01'
USER='duyệt GAP 12,tiếp tục fix gap tiếp theo';PAT=r'(<!-- APPROVAL_REGISTRY -->\s*```json\s*)(.*?)(```)'
def read(p):return json.loads(p.read_text(encoding='utf-8'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest().upper()
def save(p,j):p.parent.mkdir(parents=True,exist_ok=True);p.write_text(json.dumps(j,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
def cp(src,dst):dst.parent.mkdir(parents=True,exist_ok=True);assert not dst.exists(),dst;shutil.copyfile(src,dst);assert sha(src)==sha(dst)
class Refs(HTMLParser):
 def __init__(self):super().__init__();self.refs=[]
 def handle_starttag(self,t,attrs):self.refs.extend(v for k,v in attrs if k in ['src','href'] and v)
def validate():
 before=read(A/'C40_BEFORE.json');j=read(A/'C40_REVIEWED_DOSSIER.json');m=read(O/'BASELINE.json')
 for p,h in before['approved'].items():assert sha(D/p)==h,p
 for p,h in before['reviewed_files'].items():assert sha(W/p)==h,p
 for a in m['artifacts']:assert sha(O/a['path'])==a['sha256'],a['path']
 for s in m['sources']:assert sha(D/s['path'])==s['sha256'],s['path']
 assert len(m['functions'])==34 and m['functions']==read(O/'FUNCTIONS.json')['functions']
 for c,f in zip(j['contracts'],m['functions']):assert c['id']==f['id'] and c['rule']==f['target_rule'] and f['approval_decision']=='C40'
 for v in j['variants']:assert sha(O/v['path'])==sha(W/v['path'])==v['sha256'].upper(),v['id']
 for name in ['package.js','fixtures.js','model.js','panel.css']:assert sha(O/'assets/transfer-gap12'/name)==sha(A/name)
 expected=(A/'panel.js').read_text(encoding='utf-8').replace('../../approved/','assets/transfer-gap12/callers/').replace('REVIEW-TRANSFER.html','REVIEW.html');assert (O/'assets/transfer-gap12/panel.js').read_text(encoding='utf-8')==expected
 count=0
 for name in ['REVIEW.html','prototype.html']:
  parser=Refs();parser.feed((O/name).read_text(encoding='utf-8'))
  for ref in parser.refs:
   u=urlsplit(ref);assert not u.scheme and not u.netloc,ref
   p=(O/unquote(u.path)).resolve();assert p.is_relative_to(R) and p.is_file() and not p.is_relative_to(W),(name,ref)
   if u.fragment and p.suffix!='.pdf':assert 'id="'+unquote(u.fragment)+'"' in p.read_text(encoding='utf-8'),ref
   count+=1
 return {'status':'PASS','decision':'C40','baseline':'TRANSFER-B01','old_approved_files_unchanged':len(before['approved']),'new_rules':34,'native_images_preserved':84,'local_references':count,'product_acceptance':'60 NOT_RUN'}
def prepare():
 assert not O.exists(),'Do not replay interrupted preparation'
 auth=D/'APPROVALS.md';text=auth.read_text(encoding='utf-8');reg=json.loads(re.search(PAT,text,re.S)[2]);entry=next(e for e in reg['screens'] if e['id']=='TRANSFER');assert entry['layout']=='NOT_REVIEWED' and not entry['baseline'] and reg['history'][-1]['decision']=='C39'
 j=read(W/'TRANSFER_REVIEW.json');assert j['status']=='NOT_REVIEWED' and j['readiness']=='REVIEW_READY';final=read(A/'FINAL_VALIDATION.json');assert final['status']=='PASS'
 for p,h in final['verified_artifact_hashes'].items():assert sha(W/p)==h.upper(),p
 critical=['TRANSFER_REVIEW.json','REVIEW-TRANSFER.html','TRANSFER-GAP12.html','TRANSFER_REVIEW.md','TRANSFER_PACKAGE_CONTRACT.md','TRANSFER_GAP12_WORK_PLAN.md']+['assets/transfer-gap12/'+n for n in ['package.js','fixtures.js','model.js','panel.js','panel.css','MODEL_VALIDATION.json','BROWSER_VALIDATION.json','VISUAL_REVIEW.json','FINAL_VALIDATION.json','SOURCE_EVIDENCE.json','NATIVE_VARIANTS.json']]
 before={'registry':reg,'authority_sha256':sha(auth),'approved':{p.relative_to(D).as_posix():sha(p) for p in (D/'approved').rglob('*') if p.is_file()},'reviewed_files':{p:sha(W/p) for p in critical}}
 assert len(before['approved'])==4948;save(A/'C40_BEFORE.json',before)
 for src,name in [(auth,'C40_BEFORE_APPROVALS.md'),(W/'TRANSFER_REVIEW.json','C40_REVIEWED_DOSSIER.json'),(W/'REVIEW-TRANSFER.html','C40_REVIEWED_HTML.html'),(D/'MANUAL_GAP_TASKS.json','C40_BEFORE_TASKS.json')]:cp(src,A/name)
 O.mkdir(parents=True)
 for v in j['variants']:cp(W/v['path'],O/v['path'])
 for n in ['package.js','fixtures.js','model.js','panel.js','panel.css']:cp(A/n,O/'assets/transfer-gap12'/n)
 p=O/'assets/transfer-gap12/panel.js';p.write_text(p.read_text(encoding='utf-8').replace('../../approved/','assets/transfer-gap12/callers/').replace('REVIEW-TRANSFER.html','REVIEW.html'),encoding='utf-8')
 for screen,version,kind in [('PB05','B04','punch'),('PB06','B03','die')]:
  for profile in ['', '-single']:
   for lang in ['vi','en']:
    rel='assets/pb02-gap11/entry-'+kind+profile+'-'+lang+'.png';cp(D/'approved'/screen/version/rel,O/'assets/transfer-gap12/callers'/screen/version/rel)
 for n in ['MODEL_VALIDATION.json','BROWSER_VALIDATION.json','VISUAL_REVIEW.json','FINAL_VALIDATION.json','SOURCE_EVIDENCE.json']:cp(A/n,O/'evidence'/n)
 for n in critical:
  if not n.startswith('assets/'):cp(W/n,O/'provenance'/n)
 functions=[{**copy.deepcopy(c),'target_rule':c['rule'],'decision':'APPROVED_PRESENTED_TARGET_C40','approval_decision':'C40','status':'APPROVED','implementation_gate':'DESIGN_ONLY_TECHNICAL_DEPENDENCIES_REMAIN','prototype_current_behavior_is_approved':False} for c in j['contracts']];ids=[f['id'] for f in functions]
 save(O/'FUNCTIONS.json',{'screen_id':'TRANSFER','baseline_id':'TRANSFER-B01','functions':functions,'approved_function_ids':ids,'unreviewed_function_ids':[]})
 scope={'decision':'C40','record':'APR-030','user_statement':USER,'baseline_id':'TRANSFER-B01','new_function_ids':ids,'reviewed_dossier_sha256':sha(W/'TRANSFER_REVIEW.json'),'reviewed_html_sha256':sha(W/'REVIEW-TRANSFER.html'),'native_images':84,'scope':'Presented GAP12 Transfer destination:34new rules,20data,18audit,40states,84native bytes preserved. Target manifest/SHA-256/dependency/conflict/partial/rollback policies approved as presented. OEM SRC-07,ZIP/parser/auth/storage/durability/calc/hardware limits remain;parent layouts/rules unchanged. No product/hardware acceptance.','implementation_verified':False,'hardware_authorized':False,'full_manual_parity':False,'product_acceptance':'60 NOT_RUN'};save(O/'APPROVAL_SCOPE.json',scope)
 frozen=copy.deepcopy(j);frozen.update(status='APPROVED',approval_decision='C40',baseline_id='TRANSFER-B01',prototype='prototype.html',review='REVIEW.html',functions=functions)
 for c in frozen['contracts']:c.update(status='APPROVED',approval_decision='C40')
 save(O/'REVIEW.json',frozen);save(O/'UI_VARIANTS.json',{'variants':j['variants'],'native_bytes_preserved':True});save(O/'DATA_SOURCES.json',{'status':'APPROVED_DESIGN_C40','data':j['data'],'hardware_mapping_verified':False});save(O/'MANUAL_AUDIT.json',{'items':j['manual_audit'],'open_items':j['open_items'],'full_manual_parity':False})
 mapping={(W/'TRANSFER_REVIEW.json').resolve():O/'REVIEW.json',(W/'TRANSFER-GAP12.html').resolve():O/'prototype.html',(W/'REVIEW-TRANSFER.html').resolve():O/'REVIEW.html',(W/'TRANSFER_REVIEW.md').resolve():O/'SPEC.md',(W/'TRANSFER_PACKAGE_CONTRACT.md').resolve():O/'TRANSFER_PACKAGE_CONTRACT.md',(W/'TRANSFER_GAP12_WORK_PLAN.md').resolve():O/'provenance/TRANSFER_GAP12_WORK_PLAN.md'}
 def relocate(src):
  body=src.read_text(encoding='utf-8');head,sep,scripts=body.partition('<script')
  def attr(m):
   u=urlsplit(m[3]);assert not u.scheme and not u.netloc
   if not u.path:return m[0]
   target=(src.parent/unquote(u.path)).resolve();dest=O/'assets/transfer-gap12'/target.relative_to(A) if target.is_relative_to(A) else mapping.get(target,target)
   ref=os.path.relpath(dest,O).replace('\\','/')
   if u.query:ref+='?'+u.query
   if u.fragment:ref+='#'+u.fragment
   return m[1]+m[2]+ref+m[2]
  return re.sub(r'((?:href|src)=)(["\x27])(.*?)(?:\2)',attr,head)+sep+scripts
 html=relocate(W/'REVIEW-TRANSFER.html').replace('<main>','<main><div class="box"><strong>ĐÃ DUYỆT C40 · TRANSFER-B01.</strong> Chốt đúng GAP12 đã trình;nhãn draft/proposal dưới vàtrong ảnh giữ lịch sử. <a href="SPEC.md">SPEC hiện hành</a> · <a href="APPROVAL_SCOPE.json">Scope</a>. Không nghiệm thu parser/storage/hardware.</div>',1);(O/'REVIEW.html').write_text(html,encoding='utf-8');(O/'prototype.html').write_text(relocate(W/'TRANSFER-GAP12.html'),encoding='utf-8')
 (O/'TRANSFER_PACKAGE_CONTRACT.md').write_text('> **Đã duyệt C40 / TRANSFER-B01.** Target proposals trong scope đã duyệt;giới hạn OEM/kỹ thuật giữ nguyên,nội dung authoring dưới giữ lịch sử.\n\n'+(W/'TRANSFER_PACKAGE_CONTRACT.md').read_text(encoding='utf-8'),encoding='utf-8')
 spec='# TRANSFER-B01 — GAP12 đã duyệt C40\n\nUser: “'+USER+'”.\n\n34 rule/20 data/18 audit/40 states/84 native nguyên byte. [So ảnh](REVIEW.html) · [Scope](APPROVAL_SCOPE.json) · [Functions](FUNCTIONS.json) · [Contract](TRANSFER_PACKAGE_CONTRACT.md).\n\nParent C39 vàNM06 giữ nguyên. Các nhãn draft/proposal trong bằng chứng giữ lịch sử;target policies được duyệt theo scope,không duyệt prototype as-is thành phần mềm sản phẩm.\n\n'+'\n'.join('### '+c['id']+' · '+c['label']+'\n\n'+c['rule']+'\n' for c in j['contracts'])+'\n## Giới hạn giữ nguyên\n\n'+'\n'.join('- '+x for x in j['open_items'])+'\n\nFull manual parity=false;60 product acceptance NOT_RUN. User giao tiếp GAP13,không phải quyền tác động máy thật.\n';(O/'SPEC.md').write_text(spec,encoding='utf-8')
 manifest={'screen_id':'TRANSFER','baseline_id':'TRANSFER-B01','date':'2026-11-11','approval':{'layout':'APPROVED','function_map':'APPROVED','logical_data':'APPROVED','decision':'C40','evidence':USER,'scope':scope['scope'],'destination_screen_layouts_approved':False,'prototype_as_is_approved':False},'functions':functions,'approved_function_ids':ids,'unreviewed_function_ids':[],'function_inventory':ids,'design_review_complete':True,'open_dependencies':j['open_items'],'full_manual_parity':False,'implementation_verified':False,'hardware_authorized':False,'product_acceptance':'60 NOT_RUN','sources':[{'path':x['path'],'sha256':x['sha256'].upper()} for x in j['sources']],'artifacts':[{'path':p.relative_to(O).as_posix(),'sha256':sha(p)} for p in sorted(O.rglob('*')) if p.is_file()]};save(O/'BASELINE.json',manifest);save(A/'C40_PREPARE_VALIDATION.json',validate());print('Prepared TRANSFER-B01;registry unchanged.')
def publish():
 result=validate();before=read(A/'C40_BEFORE.json');auth=D/'APPROVALS.md';assert sha(auth)==before['authority_sha256'];browser=read(A/'C40_BROWSER_VALIDATION.json');assert browser['status']=='PASS' and browser['native_images']==84 and browser['review_checked']
 text=auth.read_text(encoding='utf-8');reg=json.loads(re.search(PAT,text,re.S)[2]);entry=next(e for e in reg['screens'] if e['id']=='TRANSFER');assert not entry['baseline'];scope=read(O/'APPROVAL_SCOPE.json');m=read(O/'BASELINE.json');entry.update(layout='APPROVED',functions='APPROVED',baseline_id='TRANSFER-B01',baseline='approved/TRANSFER/B01/BASELINE.json',manifest_sha256=sha(O/'BASELINE.json'),approved_function_ids=m['approved_function_ids'],unreviewed_function_ids=[],readiness='APPROVED',review='approved/TRANSFER/B01/REVIEW.html',scope=scope['scope'])
 reg['history'].append({'id':'APR-030','decision':'C40','date':'2026-11-11','screen':'TRANSFER','baseline_ids':['TRANSFER-B01'],'evidence':USER,'scope':scope['scope']+' User explicitly requests the next gap13 draft.'})
 text=text.replace('| TRANSFER | Transfer / Package Import-Export | NOT_REVIEWED | NOT_REVIEWED | — |','| TRANSFER | Transfer / Package Import-Export | APPROVED | APPROVED | TRANSFER-B01 |');a=text.index('## GAP12 — Transfer đang trình thiết kế mới');b=text.index('## Bản đang có hiệu lực',a);text=text[:a]+'## GAP12 — Transfer đã duyệt C40\n\n- User: “'+USER+'”. [TRANSFER-B01](approved/TRANSFER/B01/REVIEW.html) active;34 rule/20 data/18 audit/40 states/84 native giữ byte. Các target proposals được chốt đúng bản trình;OEM SRC-07 vàdependencies/parser/storage/auth/hardware giữ giới hạn.\n- Task12 DONE thiết kế,rời pending.12/42 task đã chốt. User giao tiếp GAP13 Backup/Restore cấu hình máy;không tự cấp quyền áp cấu hình lên controller. Parent C39/NM06 vàmọi package cũ giữ nguyên.60productacceptanceNOT_RUN;full_manual_parity=false.\n\n'+text[b:];text=re.sub(PAT,lambda m:m[1]+json.dumps(reg,ensure_ascii=False,indent=2)+'\n'+m[3],text,flags=re.S);auth.write_text(text,encoding='utf-8')
 tasks=read(D/'MANUAL_GAP_TASKS.json');tasks['tasks'][11].update(status='DONE',review_status='APPROVED',approval='C40',baselines=['TRANSFER-B01'],approved_date='2026-11-11');tasks['tasks'][12].update(status='IN_PROGRESS',started_date='2026-11-11',authorization=USER);tasks.update(next_task='PB-GAP-13',next_task_note='User approved GAP12 and explicitly requested the next GAP13 design draft;no product/hardware implementation.');save(D/'MANUAL_GAP_TASKS.json',tasks);save(A/'C40_FREEZE_VALIDATION.json',{**result,'browser':{'status':'PASS','native_images':84,'groups':len(browser['checks'])}});print('Published C40 TRANSFER-B01;GAP13 IN_PROGRESS under explicit instruction.')
if __name__=='__main__':
 assert len(sys.argv)==2 and sys.argv[1] in ['--prepare','--publish']
 prepare() if sys.argv[1]=='--prepare' else publish()
