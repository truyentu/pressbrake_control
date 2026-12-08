"""Prepare then publish the exact C38-approved package; preserve earlier baselines."""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit,unquote
import copy,hashlib,json,os,re,shutil,sys

R=Path(__file__).resolve().parents[2];D=R/'docs';W=D/'drafts/v0.1';A=W/'assets/pb12-gap10'
O=D/'approved/PB12/B02';P=D/'approved/PB12/B01'
USER='ok,duyệt , GAP-10/PB12,draft tiếp là fix gap nào'
PATTERN=r'(<!-- APPROVAL_REGISTRY -->\s*```json\s*)(.*?)(```)'
def read(p):return json.loads(p.read_text(encoding='utf-8'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest().upper()
def save(p,j):p.parent.mkdir(parents=True,exist_ok=True);p.write_text(json.dumps(j,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
def cp(src,dst):
 dst.parent.mkdir(parents=True,exist_ok=True);assert not dst.exists(),dst;shutil.copyfile(src,dst);assert sha(src)==sha(dst)
class Refs(HTMLParser):
 def __init__(self):super().__init__();self.refs=[]
 def handle_starttag(self,t,attrs):self.refs.extend(v for k,v in attrs if k in ['src','href'] and v)
def validate():
 m=read(O/'BASELINE.json');old=read(P/'BASELINE.json');before=read(A/'C38_BEFORE.json')
 for p,h in before['approved'].items():assert sha(D/p)==h,p
 for p,h in before['reviewed_files'].items():assert sha(W/p)==h,p
 for a in m['artifacts']:assert sha(O/a['path'])==a['sha256'],a['path']
 for src in m['sources']:assert sha(D/src['path'])==src['sha256'],src['path']
 assert m['functions'][:24]==old['functions']
 assert len(m['functions'])==42
 for v in read(O/'UI_VARIANTS.json')['variants']:assert sha(O/v['path']).lower()==v['sha256'].lower(),v['id']
 for p in P.rglob('*'):
  if p.is_file():assert sha(p)==sha(O/'inherited-c28'/p.relative_to(P)),p
 count=0
 for name in ['REVIEW.html','prototype.html']:
  parser=Refs();parser.feed((O/name).read_text(encoding='utf-8'))
  for ref in parser.refs:
   u=urlsplit(ref);assert not u.scheme and not u.netloc,ref
   target=(O/unquote(u.path)).resolve();assert target.is_relative_to(R) and target.is_file(),(name,ref)
   if u.fragment and target.suffix!='.pdf':assert 'id="'+unquote(u.fragment)+'"' in target.read_text(encoding='utf-8'),ref
   count+=1
 return {'status':'PASS','baseline':'PB12-B02','prior_approved_files_unchanged':len(before['approved']),
         'native_images':58,'inherited_c28_functions_exact':24,'new_functions':18,'local_references':count}

def prepare():
 assert not O.exists(),'Do not replay an interrupted preparation'
 text=(D/'APPROVALS.md').read_text(encoding='utf-8');reg=json.loads(re.search(PATTERN,text,re.S)[2])
 assert next(e for e in reg['screens'] if e['id']=='PB12')['baseline_id']=='PB12-B01'
 assert not any(h['decision']=='C38' for h in reg['history'])
 j=read(W/'PB12_REVIEW.json');old=read(P/'BASELINE.json')
 assert j['status']=='NOT_REVIEWED' and j['readiness']=='REVIEW_READY'
 assert j['functions']==old['functions']==j['baseline_reference_functions']
 assert len(j['contracts'])==18 and len(j['variants'])==58
 assert read(A/'FINAL_VALIDATION.json')['status']=='PASS'
 assert read(A/'BROWSER_VALIDATION.json')['review_checked'] is True
 critical=['PB12_REVIEW.json','REVIEW-PB12-MESSAGES.html','PB12-GAP10.html','PB12_REVIEW.md','EVENT_CATALOGUE_CONTRACT.md','PB12_GAP10_WORK_PLAN.md']+['assets/pb12-gap10/'+n for n in ['model.js','panel.js','panel.css','CATALOGUE.json']]
 before={'registry':reg,'authority_sha256':sha(D/'APPROVALS.md'),
         'approved':{p.relative_to(D).as_posix():sha(p) for p in (D/'approved').rglob('*') if p.is_file()},
         'reviewed_files':{p:sha(W/p) for p in critical}}
 for v in j['variants']:assert sha(W/v['path']).lower()==v['sha256'].lower()
 save(A/'C38_BEFORE.json',before)
 for src,name in [(D/'APPROVALS.md','C38_BEFORE_APPROVALS.md'),(W/'PB12_REVIEW.json','C38_REVIEWED_DOSSIER.json'),(W/'REVIEW-PB12-MESSAGES.html','C38_REVIEWED_HTML.html'),(D/'MANUAL_GAP_TASKS.json','C38_BEFORE_TASKS.json')]:cp(src,A/name)
 O.mkdir(parents=True)
 shutil.copytree(P,O/'inherited-c28')
 for v in j['variants']:cp(W/v['path'],O/v['path'])
 for name in ['model.js','panel.js','panel.css','CATALOGUE.json']:
  cp(A/name,O/'assets/pb12-gap10'/name)
 # Only resource locations change. Native images and behavior remain reviewed bytes/semantics.
 p=O/'assets/pb12-gap10/model.js';code=p.read_text(encoding='utf-8').replace('../../../../approved/PB12/B01/assets/pb12/messages.js','../../inherited-c28/assets/pb12/messages.js');p.write_text(code,encoding='utf-8')
 p=O/'assets/pb12-gap10/panel.js';code=p.read_text(encoding='utf-8').replace('../../approved/PB01/B03/assets/pb01-gap07/','assets/pb12-gap10/caller/').replace('REVIEW-PB12-MESSAGES.html','REVIEW.html');p.write_text(code,encoding='utf-8')
 for suffix in ['-vi','-en','-single-vi','-single-en']:
  cp(D/('approved/PB01/B03/assets/pb01-gap07/overview'+suffix+'.png'),O/('assets/pb12-gap10/caller/overview'+suffix+'.png'))
 for name in ['MODEL_VALIDATION.json','BROWSER_VALIDATION.json','FINAL_VALIDATION.json','VISUAL_REVIEW.json','VISUAL_REVIEW.md','SOURCE_EVIDENCE.json']:
  cp(A/name,O/'evidence'/name)
 for name in ['PB12_REVIEW.json','REVIEW-PB12-MESSAGES.html','PB12_REVIEW.md','PB12_GAP10_WORK_PLAN.md','EVENT_CATALOGUE_CONTRACT.md']:
  cp(W/name,O/'provenance'/name)
 functions=copy.deepcopy(old['functions'])
 for c in j['contracts']:
  functions.append({**copy.deepcopy(c),'target_rule':c['rule'],'decision':'APPROVED_PRESENTED_TARGET_C38',
                    'status':'APPROVED','approval_decision':'C38','implementation_gate':'DESIGN_ONLY_TECHNICAL_DEPENDENCIES_REMAIN',
                    'prototype_current_behavior_is_approved':False})
 ids=[f['id'] for f in functions]
 save(O/'FUNCTIONS.json',{'screen_id':'PB12','baseline_id':'PB12-B02','functions':functions,'approved_function_ids':ids,'unreviewed_function_ids':[]})
 frozen=copy.deepcopy(j);frozen.update(status='APPROVED',approval_decision='C38',baseline_id='PB12-B02',prototype='prototype.html',review_entry='REVIEW.html')
 for c in frozen['contracts']:c.update(status='APPROVED',approval_decision='C38')
 save(O/'REVIEW.json',frozen);save(O/'UI_VARIANTS.json',{'variants':j['variants'],'native_bytes_preserved':True})
 save(O/'DATA_SOURCES.json',{'status':'APPROVED_DESIGN_C38','data':j['data'],'inherited_data':'inherited-c28/DATA_SOURCES.json','hardware_mapping_verified':False})
 save(O/'MANUAL_AUDIT.json',{'items':j['manual_audit'],'open_items':j['open_items'],'inherited_audit':'inherited-c28/MANUAL_AUDIT.json','full_manual_parity':False})
 scope={'decision':'C38','record':'APR-028','user_statement':USER,'baseline_id':'PB12-B02','supersedes':'PB12-B01',
        'inherited_function_ids':ids[:24],'new_function_ids':ids[24:],'reviewed_dossier_sha256':sha(W/'PB12_REVIEW.json'),
        'reviewed_html_sha256':sha(W/'REVIEW-PB12-MESSAGES.html'),'native_images':58,
        'scope':'Presented GAP10 PB12 design:18 new rules,15 logical data groups,18 audit points,27 states,58 native images;24 C28 rules inherited unchanged. Target policies approved within stated scope; OEM/mapping/storage/auth/runtime/hardware limits remain. Destination layouts and other gaps are not approved by cascade.',
        'implementation_verified':False,'hardware_authorized':False,'full_manual_parity':False,'product_acceptance':'60 NOT_RUN'}
 save(O/'APPROVAL_SCOPE.json',scope)
 mapping={(W/'PB12_REVIEW.json').resolve():O/'REVIEW.json',(W/'PB12-GAP10.html').resolve():O/'prototype.html',
          (W/'PB12_REVIEW.md').resolve():O/'SPEC.md',(W/'EVENT_CATALOGUE_CONTRACT.md').resolve():O/'EVENT_CATALOGUE_CONTRACT.md',
          (W/'PB12_GAP10_WORK_PLAN.md').resolve():O/'provenance/PB12_GAP10_WORK_PLAN.md',
          (W/'REVIEW-PB12-MESSAGES.html').resolve():O/'REVIEW.html'}
 def relocate(src):
  body=src.read_text(encoding='utf-8');head,sep,scripts=body.partition('<script')
  def attr(m):
   u=urlsplit(m[3]);assert not u.scheme and not u.netloc
   if not u.path:return m[0]
   target=(src.parent/unquote(u.path)).resolve()
   if target.is_relative_to(P):dest=O/'inherited-c28'/target.relative_to(P)
   elif m[3].startswith('assets/pb12-gap10/'):dest=O/m[3]
   else:dest=mapping.get(target,target)
   ref=os.path.relpath(dest,O).replace('\\','/')
   if u.query:ref+='?'+u.query
   if u.fragment:ref+='#'+u.fragment
   return m[1]+m[2]+ref+m[2]
  head=re.sub(r'((?:href|src)=)([\"\x27])(.*?)(?:\2)',attr,head)
  scripts=scripts.replace('../../approved/PB12/B01/','inherited-c28/')
  return head+sep+scripts
 html=relocate(W/'REVIEW-PB12-MESSAGES.html').replace('<main>','<main><div class="box"><strong>ĐÃ DUYỆT C38 · PB12-B02.</strong> Chốt đúng GAP10 đã trình; nhãn draft/proposal bên dưới giữ lịch sử. <a href="SPEC.md">SPEC hiện hành</a> · <a href="APPROVAL_SCOPE.json">Phạm vi duyệt</a>. Không approval sản phẩm hoặc máy thật.</div>',1)
 (O/'REVIEW.html').write_text(html,encoding='utf-8')
 (O/'prototype.html').write_text(relocate(W/'PB12-GAP10.html'),encoding='utf-8')
 contract=(W/'EVENT_CATALOGUE_CONTRACT.md').read_text(encoding='utf-8').replace('PB12_REVIEW.json','REVIEW.json').replace('REVIEW-PB12-MESSAGES.html','REVIEW.html')
 (O/'EVENT_CATALOGUE_CONTRACT.md').write_text('> **Đã duyệt C38 / PB12-B02.** Các target proposals trong phạm vi trình đã được duyệt; giới hạn nguồn và kỹ thuật vẫn giữ. Câu chữ authoring dưới giữ lịch sử.\n\n'+contract,encoding='utf-8')
 spec='# PB12-B02 — GAP10 đã duyệt C38\n\nUser: “'+USER+'”.\n\n42 rule:24 C28 kế thừa nguyên và18 bổ sung MS25–MS42;15 nhóm dữ liệu,18 audit,27 trạng thái,58 native VI/EN,Y/Y1-Y2 giữ nguyên byte.\n\n[So ảnh](REVIEW.html) · [Phạm vi](APPROVAL_SCOPE.json) · [Functions](FUNCTIONS.json) · [Event contract](EVENT_CATALOGUE_CONTRACT.md).\n\nC38 duyệt target design đã trình, gồm Wizard theo phản hồi, No Axis, retention/delete/export và ACK/reset/recovery. Các số5s/30ngày/1000records là thiết kế/fixture trong scope, không là thông số máy đã xác minh. Prototype chỉ giúp kiểm RAM, không được duyệt as-is thành sản phẩm.\n\n'
 spec+='\n'.join('### '+c['id']+' · '+c['label']+'\n\n'+c['rule']+'\n' for c in j['contracts'])
 spec+='\n## Giới hạn giữ nguyên\n\n'+'\n'.join('- '+x for x in j['open_items'])+'\n\nC28 và mọi package cũ bất biến. Full manual parity=false;60 product acceptance NOT_RUN. GAP11 chưa bắt đầu; người dùng đang hỏi gap kế tiếp.\n'
 (O/'SPEC.md').write_text(spec,encoding='utf-8')
 sourcepaths={x['path'] for x in old['sources']}|{x['path'] for x in j['sources']}
 manifest={'screen_id':'PB12','baseline_id':'PB12-B02','date':'2026-11-10','supersedes':'PB12-B01',
           'approval':{'layout':'APPROVED','function_map':'APPROVED','logical_data':'APPROVED','decision':'C38','evidence':USER,'scope':scope['scope'],
                       'destination_screen_layouts_approved':False,'prototype_as_is_approved':False},
           'functions':functions,'approved_function_ids':ids,'unreviewed_function_ids':[],'function_inventory':ids,'design_review_complete':True,
           'open_dependencies':j['open_items'],'full_manual_parity':False,'implementation_verified':False,'hardware_authorized':False,'product_acceptance':'60 NOT_RUN',
           'sources':[{'path':p,'sha256':sha(D/p)} for p in sorted(sourcepaths)],
           'artifacts':[{'path':p.relative_to(O).as_posix(),'sha256':sha(p)} for p in sorted(O.rglob('*')) if p.is_file()]}
 save(O/'BASELINE.json',manifest);save(A/'C38_PREPARE_VALIDATION.json',validate());print('Prepared C38 candidate PB12-B02; registry unchanged.')

def publish():
 result=validate();before=read(A/'C38_BEFORE.json');auth=D/'APPROVALS.md';assert sha(auth)==before['authority_sha256'],'Concurrent registry edit'
 assert read(A/'C38_BROWSER_VALIDATION.json')['status']=='PASS'
 text=auth.read_text(encoding='utf-8');reg=json.loads(re.search(PATTERN,text,re.S)[2]);entry=next(e for e in reg['screens'] if e['id']=='PB12');assert entry['baseline_id']=='PB12-B01'
 m=read(O/'BASELINE.json');scope=read(O/'APPROVAL_SCOPE.json')
 entry.update(baseline_id='PB12-B02',baseline='approved/PB12/B02/BASELINE.json',manifest_sha256=sha(O/'BASELINE.json'),approved_function_ids=m['approved_function_ids'],unreviewed_function_ids=[],scope=scope['scope'])
 reg['draft_reviews']=[x for x in reg['draft_reviews'] if x['task']!='PB-GAP-10']
 reg['history'].append({'id':'APR-028','decision':'C38','date':'2026-11-10','screen':'PB12','baseline_ids':['PB12-B02'],'evidence':USER,'scope':scope['scope']+' User asked which draft comes next; GAP11 identified, not started.'})
 text=text.replace('| PB12 | Messages | APPROVED | APPROVED | PB12-B01 |','| PB12 | Messages | APPROVED | APPROVED | PB12-B02 |')
 start=text.index('## PB12 — GAP10 đang trình bổ sung');end=text.index('## Bản đang có hiệu lực',start)
 text=text[:start]+'## PB12 — GAP10 đã duyệt C38\n\n- User: “'+USER+'”. [PB12-B02](approved/PB12/B02/REVIEW.html) active.24 rule C28 nguyên;18 mới MS25–MS42,15 data,18 audit,27 states và58 native giữ byte.\n- Chốt đúng target design đã trình; OEM Wizard/history/recovery và mapping/auth/storage/hardware vẫn giữ giới hạn. Không tự Ready/Run; ACK khác source-clear/latch/reset/completion. Full manual parity=false;60 product acceptance NOT_RUN.\n- Task10 DONE thiết kế. GAP11 — PB02/thư viện File Management và nhập/xuất là draft kế tiếp trong kế hoạch, chưa bắt đầu. Các package trước giữ nguyên.\n\n'+text[end:]
 text=re.sub(PATTERN,lambda m:m[1]+json.dumps(reg,ensure_ascii=False,indent=2)+'\n'+m[3],text,flags=re.S);auth.write_text(text,encoding='utf-8')
 j=read(W/'PB12_REVIEW.json');j.update(status='APPROVED',approval_decision='C38',approved_package='approved/PB12/B02')
 for c in j['contracts']:c.update(status='APPROVED',approval_decision='C38')
 save(W/'PB12_REVIEW.json',j)
 for name in ['PB12_REVIEW.md','PB12_GAP10_WORK_PLAN.md','EVENT_CATALOGUE_CONTRACT.md']:
  p=W/name;p.write_text('> **GAP10 đã duyệt C38.** Active [PB12-B02](../../approved/PB12/B02/REVIEW.html); nội dung authoring dưới giữ lịch sử.\n\n'+p.read_text(encoding='utf-8'),encoding='utf-8')
 p=W/'REVIEW-PB12-MESSAGES.html';p.write_text(p.read_text(encoding='utf-8').replace('<main>','<main><div class="box"><strong>GAP10 đã duyệt C38.</strong> <a href="../../approved/PB12/B02/REVIEW.html">PB12-B02 active</a>. Bản trình dưới giữ lịch sử; baseline chốt là authority.</div>',1),encoding='utf-8')
 tasks=read(D/'MANUAL_GAP_TASKS.json');next(t for t in tasks['tasks'] if t['id']=='PB-GAP-10').update(status='DONE',review_status='APPROVED',approval='C38',baselines=['PB12-B02'],approved_date='2026-11-10')
 tasks.update(next_task='PB-GAP-11',next_task_note='Next planned draft: PB02/libraries File Management and import/export. User asked next scope; GAP11 has not started.')
 save(D/'MANUAL_GAP_TASKS.json',tasks)
 save(A/'C38_FREEZE_VALIDATION.json',{**result,'decision':'C38','browser':read(A/'C38_BROWSER_VALIDATION.json')})
 print('Published C38 PB12-B02;58 native bytes and all earlier packages preserved. GAP11 remains PLANNED.')

if __name__=='__main__':
 assert len(sys.argv)==2 and sys.argv[1] in ['--prepare','--publish']
 prepare() if sys.argv[1]=='--prepare' else publish()
