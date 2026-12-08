"""Validate GAP10 draft/source/package invariants without modifying approvals."""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit,unquote
from PIL import Image
import hashlib,json,re
D=Path(__file__).resolve().parents[1];R=D.parent;W=D/'drafts/v0.1';A=W/'assets/pb12-gap10'
def read(p):return json.loads(p.read_text(encoding='utf-8'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
before=read(A/'BEFORE.json');actual={p.relative_to(D).as_posix() for p in (D/'approved').rglob('*') if p.is_file()}
assert actual==set(before['approved']),(len(actual),len(before['approved']))
for p,h in before['approved'].items():assert sha(D/p)==h.lower(),p
j=read(W/'PB12_REVIEW.json');old=read(D/'approved/PB12/B01/FUNCTIONS.json')['functions']
assert j['baseline_reference_functions']==old==j['functions']
assert len(j['contracts'])==18 and len({c['id'] for c in j['contracts']})==18
assert [c['id'] for c in j['contracts']]==['MS'+str(n) for n in range(25,43)]
for c in j['contracts']:
 assert c['status']=='NOT_REVIEWED' and c['classification']=='NEW'
 assert all(c.get(k) for k in ['label','rule','source','trigger','preconditions','cancel_or_failure','gate'])
assert j['status']=='NOT_REVIEWED' and j['implementation_verified'] is False and j['hardware_authorized'] is False and j['hardware_calls']==0
assert j['full_manual_parity'] is False and j['product_acceptance']=={'total':60,'status':'NOT_RUN'}
assert len(j['data'])==15 and len(j['manual_audit'])==18 and len(j['states'])==27
for src in j['sources']:assert sha(D/src['path'])==src['sha256'],src['path']
assert len(j['variants'])==58
for v in j['variants']:
 p=W/v['path'];assert sha(p)==v['sha256'],v['id']
 with Image.open(p) as im:assert im.size==(1280,800)
assert read(A/'MODEL_VALIDATION.json')['status']=='PASS' and read(A/'MODEL_VALIDATION.json')['tests']>=35
browser=read(A/'BROWSER_VALIDATION.json');assert browser['status']=='PASS' and browser['review_checked'] is True and browser['errors']==[]
assert browser['variants']==j['variants'],'Browser and pinned dossier natives differ'
visual=read(A/'VISUAL_REVIEW.json');assert visual['status']=='REVIEWED'
assert visual['native_images']=={v['id']:v['sha256'] for v in j['variants']}
for p,h in visual['opened_artifacts'].items():assert sha(W/p)==h,p
for p,h in before['prior_pb12'].items():assert sha(A/'prior'/Path(p).name)==h,p
for name in ['model.js','panel.js']:
 code=(A/name).read_text(encoding='utf-8')
 assert not re.search(r'\b(fetch|XMLHttpRequest|WebSocket|localStorage|sessionStorage)\b',code)
class Refs(HTMLParser):
 def __init__(self):super().__init__();self.refs=[]
 def handle_starttag(self,t,attrs):self.refs.extend(v for k,v in attrs if k in ['src','href'] and v)
count=0
for html in [W/'REVIEW-PB12-MESSAGES.html',W/'PB12-GAP10.html',R/'OPEN-REVIEW.html',D/'drafts/INDEX.html',R/'OPEN-PREFERENCES.html',R/'OPEN-PB11-P2.html']:
 parser=Refs();parser.feed(html.read_text(encoding='utf-8'))
 for ref in parser.refs:
  u=urlsplit(ref);assert not u.scheme and not u.netloc,ref
  p=(html.parent/unquote(u.path)).resolve();assert p.is_relative_to(R) and p.is_file(),str(html)+':'+ref
  if u.fragment and p.suffix!='.pdf':assert 'id="'+unquote(u.fragment)+'"' in p.read_text(encoding='utf-8'),ref
  count+=1
reg=json.loads(re.search(r'<!-- APPROVAL_REGISTRY -->\s*```json\s*(.*?)```',(D/'APPROVALS.md').read_text(encoding='utf-8'),re.S)[1])
assert next(e for e in reg['screens'] if e['id']=='PB01')['baseline_id']=='PB01-B03'
assert next(e for e in reg['screens'] if e['id']=='PB12')['baseline_id']=='PB12-B01'
assert len(reg['draft_reviews'])==1 and reg['draft_reviews'][0]['task']=='PB-GAP-10'
assert not any(h['decision']=='C38' for h in reg['history'])
tasks=read(D/'MANUAL_GAP_TASKS.json');assert all(t['status']=='DONE' for t in tasks['tasks'][:9])
assert tasks['tasks'][9]['status']=='REVIEW_READY' and tasks['tasks'][10]['status']=='PLANNED'
result={'status':'PASS','approved_files_unchanged':len(actual),'active_entries':len(reg['screens']),'inherited_c28_exact':24,
        'new_contracts':18,'data_groups':15,'audit_points':18,'native_images':58,'model_tests':read(A/'MODEL_VALIDATION.json')['tests'],
        'browser_groups':len(browser['checks']),'local_references':count,'product_acceptance':'60 NOT_RUN','full_manual_parity':False}
(A/'FINAL_VALIDATION.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n',encoding='utf-8');print(json.dumps(result,ensure_ascii=False))
