"""Read-only GAP12 draft delivery verification; only writes its draft report."""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit,unquote
from PIL import Image
import json,re,hashlib
D=Path(__file__).resolve().parents[1];R=D.parent;W=D/'drafts/v0.1';A=W/'assets/transfer-gap12'
def read(p):return json.loads(p.read_text(encoding='utf-8'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
before=read(A/'BEFORE.json');actual={p.relative_to(D).as_posix():sha(p) for p in (D/'approved').rglob('*') if p.is_file()}
assert actual==before['approved'],'Approved package inventory or bytes changed'
j=read(W/'TRANSFER_REVIEW.json');assert j['status']=='NOT_REVIEWED' and j['readiness']=='REVIEW_READY'
assert j['counts']=={'new_rules':34,'changed_baseline_rules':0,'data':20,'audit':18,'states':40,'native':84}
assert j['baseline_reference_functions']==[] and j['baseline_functions_changed']==[]
assert j['functions']==j['contracts'] and [c['id'] for c in j['contracts']]==[f'TR{n:02}' for n in range(1,35)]
for c in j['contracts']:
 assert c['status']=='NOT_REVIEWED' and c['classification']=='NEW'
 assert all(c.get(k) for k in ['label','rule','source','trigger','preconditions','data_effect','cancel_or_failure','gate'])
assert len(j['data'])==20 and len(j['manual_audit'])==18 and len(j['states'])==40 and len(j['navigation'])==4
assert j['implementation_verified'] is False and j['hardware_authorized'] is False and j['hardware_calls']==0 and j['full_manual_parity'] is False
assert j['product_acceptance']=={'total':60,'status':'NOT_RUN'}
for src in j['sources']:assert sha(D/src['path'])==src['sha256'].lower(),src['path']
variants=read(A/'NATIVE_VARIANTS.json');assert variants==j['variants'] and len(variants)==84
for v in variants:
 p=W/v['path'];assert sha(p)==v['sha256'],v['id']
 with Image.open(p) as im:assert im.size==(1280,800),v['id']
model=read(A/'MODEL_VALIDATION.json');assert model['status']=='PASS' and model['tests']==31
browser=read(A/'BROWSER_VALIDATION.json');assert browser['status']=='PASS' and browser['review_checked'] is True and browser['errors']==[] and len(browser['checks'])==12
assert browser['variants']==variants
visual=read(A/'VISUAL_REVIEW.json');assert visual['status']=='REVIEWED' and visual['native_images']=={v['id']:v['sha256'] for v in variants}
for p,h in visual['opened_artifacts'].items():assert sha(W/p)==h,p
assert len(visual['contact_sheets_opened'])==14
for f in ['package.js','fixtures.js','model.js','panel.js']:
 code=(A/f).read_text(encoding='utf-8');assert not re.search(r'\b(fetch|XMLHttpRequest|WebSocket|localStorage|sessionStorage)\b',code)
class Refs(HTMLParser):
 def __init__(self):super().__init__();self.refs=[]
 def handle_starttag(self,t,attrs):self.refs.extend(v for k,v in attrs if k in ['src','href'] and v)
count=0
for html in [W/'REVIEW-TRANSFER.html',W/'TRANSFER-GAP12.html',R/'OPEN-REVIEW.html',D/'drafts/INDEX.html',R/'OPEN-PREFERENCES.html',R/'OPEN-PB11-P2.html']:
 parser=Refs();parser.feed(html.read_text(encoding='utf-8'))
 for ref in parser.refs:
  u=urlsplit(ref);assert not u.scheme and not u.netloc,ref
  target=(html.parent/unquote(u.path)).resolve();assert target.is_relative_to(R) and target.is_file(),(html,ref)
  if u.fragment and target.suffix!='.pdf':assert 'id="'+unquote(u.fragment)+'"' in target.read_text(encoding='utf-8'),ref
  count+=1
reg=json.loads(re.search(r'<!-- APPROVAL_REGISTRY -->\s*```json\s*(.*?)```',(D/'APPROVALS.md').read_text(encoding='utf-8'),re.S)[1])
assert reg['screens'][:-1]==before['registry']['screens'] and len(reg['screens'])==23
new=reg['screens'][-1];assert new['id']=='TRANSFER' and new['layout']==new['functions']=='NOT_REVIEWED' and not new['baseline'] and not new['baseline_id']
assert new['unreviewed_function_ids']==[c['id'] for c in j['contracts']]
for k,v in before['registry'].items():
 if k not in ['screens','updated']:assert reg[k]==v,k
assert reg['history'][-1]['decision']=='C39' and reg['draft_reviews']==[]
tasks=read(D/'MANUAL_GAP_TASKS.json');assert all(t['status']=='DONE' for t in tasks['tasks'][:11])
assert tasks['tasks'][11]['status']=='REVIEW_READY' and tasks['tasks'][12]['status']=='PLANNED' and tasks['next_task']=='PB-GAP-12'
assert 'Đang chờ duyệt (1 mục)' in (D/'drafts/INDEX.html').read_text(encoding='utf-8')
result={'status':'PASS','approved_files_unchanged':len(actual),'active_approved_entries':22,'new_unreviewed_destination':'TRANSFER','new_rules':34,'changed_baseline_rules':0,'data_groups':20,'audit_points':18,'states':40,'native_images':84,'model_tests':31,'browser_groups':12,'local_references':count,'product_acceptance':'60 NOT_RUN','full_manual_parity':False,'verified_artifact_hashes':{p.relative_to(W).as_posix():sha(p) for p in [W/'TRANSFER_REVIEW.json',W/'REVIEW-TRANSFER.html',W/'TRANSFER-GAP12.html',W/'TRANSFER_PACKAGE_CONTRACT.md',A/'package.js',A/'fixtures.js',A/'model.js',A/'panel.js',A/'panel.css',A/'MODEL_VALIDATION.json',A/'BROWSER_VALIDATION.json',A/'VISUAL_REVIEW.json']}}
(A/'FINAL_VALIDATION.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n',encoding='utf-8');print(json.dumps({k:v for k,v in result.items() if k!='verified_artifact_hashes'},ensure_ascii=False))
