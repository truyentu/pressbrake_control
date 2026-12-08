"""Validate the pending GAP13 design;only writes a draft evidence report."""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit,unquote
from PIL import Image
import json,re,hashlib
import record_transfer_gap12_approval_c40 as c40
from verify_approvals import verify
D=Path(__file__).resolve().parents[1];R=D.parent;W=D/'drafts/v0.1';A=W/'assets/backup-gap13'
def read(p):return json.loads(p.read_text(encoding='utf-8'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
b=read(A/'BEFORE.json');actual={p.relative_to(D).as_posix():sha(p) for p in (D/'approved').rglob('*') if p.is_file()};assert actual==b['approved'],'Approved inventory orbytes changed'
frozen=c40.validate();assert frozen['status']=='PASS' and read(W/'assets/transfer-gap12/C40_BROWSER_VALIDATION.json')['status']=='PASS'
j=read(W/'BACKUP_RESTORE_REVIEW.json');assert j['status']=='NOT_REVIEWED' and j['readiness']=='REVIEW_READY'
assert j['counts']=={'new_rules':32,'changed_baseline_rules':0,'data':18,'audit':16,'states':40,'native':84}
assert j['functions']==j['contracts'] and [c['id'] for c in j['contracts']]==[f'BR{i:02}' for i in range(1,33)]
assert j['baseline_reference_functions']==[] and j['baseline_functions_changed']==[]
for c in j['contracts']:assert c['classification']=='NEW' and c['status']=='NOT_REVIEWED' and all(c.get(k) for k in ['label','rule','source','trigger','preconditions','data_effect','cancel_or_failure','gate'])
assert len(j['data'])==18 and len(j['manual_audit'])==16 and len(j['navigation'])==4 and len(j['states'])==40
assert j['implementation_verified'] is False and j['hardware_authorized'] is False and j['hardware_calls']==0 and j['full_manual_parity'] is False and j['product_acceptance']=={'total':60,'status':'NOT_RUN'}
for src in j['sources']:assert sha(D/src['path'])==src['sha256'].lower(),src['path']
variants=read(A/'NATIVE_VARIANTS.json');assert j['variants']==variants and len(variants)==84
for v in variants:
 p=W/v['path'];assert sha(p)==v['sha256'],v['id']
 with Image.open(p) as im:assert im.size==(1280,800)
model=read(A/'MODEL_VALIDATION.json');assert model['status']=='PASS' and model['tests']==38
browser=read(A/'BROWSER_VALIDATION.json');assert browser['status']=='PASS' and len(browser['checks'])==13 and browser['review_checked'] and browser['errors']==[] and browser['variants']==variants
visual=read(A/'VISUAL_REVIEW.json');assert visual['status']=='REVIEWED' and len(visual['contact_sheets_opened'])==14 and visual['native_images']=={v['id']:v['sha256'] for v in variants}
for p,h in visual['opened_artifacts'].items():assert sha(W/p)==h,p
for n in ['codec.js','fixtures.js','model.js','panel.js']:assert not re.search(r'\b(fetch|XMLHttpRequest|WebSocket|localStorage|sessionStorage)\b',(A/n).read_text(encoding='utf-8'))
class Refs(HTMLParser):
 def __init__(self):super().__init__();self.refs=[]
 def handle_starttag(self,t,attrs):self.refs.extend(v for k,v in attrs if k in ['src','href'] and v)
links=0
for html in [W/'REVIEW-BACKUP-RESTORE.html',W/'BACKUP-RESTORE-GAP13.html',R/'OPEN-REVIEW.html',D/'drafts/INDEX.html',R/'OPEN-PREFERENCES.html',R/'OPEN-PB11-P2.html']:
 parser=Refs();parser.feed(html.read_text(encoding='utf-8'))
 for ref in parser.refs:
  u=urlsplit(ref);assert not u.scheme and not u.netloc,ref
  p=(html.parent/unquote(u.path)).resolve();assert p.is_relative_to(R) and p.is_file(),(html,ref)
  if u.fragment and p.suffix!='.pdf':assert 'id="'+unquote(u.fragment)+'"' in p.read_text(encoding='utf-8'),ref
  links+=1
reg=json.loads(re.search(r'<!-- APPROVAL_REGISTRY -->\s*```json\s*(.*?)```',(D/'APPROVALS.md').read_text(encoding='utf-8'),re.S)[1]);assert reg['screens'][:-1]==b['registry']['screens'] and len(reg['screens'])==24
new=reg['screens'][-1];assert new['id']=='BACKUP-RESTORE' and new['layout']==new['functions']=='NOT_REVIEWED' and not new['baseline'] and not new['baseline_id'] and new['unreviewed_function_ids']==[c['id'] for c in j['contracts']]
for k,v in b['registry'].items():
 if k!='screens':assert reg[k]==v,k
assert reg['history'][-1]['decision']=='C40' and reg['draft_reviews']==[]
tasks=read(D/'MANUAL_GAP_TASKS.json');assert all(t['status']=='DONE' for t in tasks['tasks'][:12]) and tasks['tasks'][12]['status']=='REVIEW_READY' and tasks['tasks'][13]['status']=='PLANNED' and tasks['next_task']=='PB-GAP-13'
approval=verify(D);assert approval['status']=='PASS',approval
assert 'Đang chờ duyệt (1 mục)' in (D/'drafts/INDEX.html').read_text(encoding='utf-8')
root=(R/'OPEN-REVIEW.html').read_text(encoding='utf-8');assert 'GAP13 · Draft đang chờ duyệt' in root and 'TRANSFER-B01</a></td>' in root
out={'status':'PASS','c40_baseline_verified':True,'prior_to_c40_files_unchanged':4948,'approved_files_unchanged':len(actual),'active_approved_entries':23,'new_unreviewed_destination':'BACKUP-RESTORE','new_rules':32,'changed_baseline_rules':0,'data_groups':18,'audit_points':16,'states':40,'native_images':84,'model_tests':38,'browser_groups':13,'local_references':links,'approved_design_tasks':12,'next_task_after_approval':'PB-GAP-14','product_acceptance':'60 NOT_RUN','full_manual_parity':False,'verified_artifact_hashes':{p.relative_to(W).as_posix():sha(p) for p in [W/'BACKUP_RESTORE_REVIEW.json',W/'REVIEW-BACKUP-RESTORE.html',W/'BACKUP-RESTORE-GAP13.html',W/'BACKUP_RESTORE_CONTRACT.md',A/'codec.js',A/'fixtures.js',A/'model.js',A/'panel.js',A/'panel.css',A/'MODEL_VALIDATION.json',A/'BROWSER_VALIDATION.json',A/'VISUAL_REVIEW.json']}}
(A/'FINAL_VALIDATION.json').write_text(json.dumps(out,ensure_ascii=False,indent=2)+'\n',encoding='utf-8');print(json.dumps({k:v for k,v in out.items() if k!='verified_artifact_hashes'},ensure_ascii=False))
