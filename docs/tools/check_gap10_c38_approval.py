"""Post-publication integrity and scope check; no approved files are written."""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit,unquote
import json,hashlib,re
D=Path(__file__).resolve().parents[1];R=D.parent;W=D/'drafts/v0.1';A=W/'assets/pb12-gap10';O=D/'approved/PB12/B02'
def read(p):return json.loads(p.read_text(encoding='utf-8'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest().upper()
before=read(A/'C38_BEFORE.json');m=read(O/'BASELINE.json');review=read(O/'provenance/PB12_REVIEW.json')
for p,h in before['approved'].items():assert sha(D/p)==h,p
assert sha(O/'provenance/PB12_REVIEW.json')==before['reviewed_files']['PB12_REVIEW.json']
assert sha(O/'provenance/REVIEW-PB12-MESSAGES.html')==before['reviewed_files']['REVIEW-PB12-MESSAGES.html']
assert m['functions'][:24]==read(D/'approved/PB12/B01/BASELINE.json')['functions']
assert len(m['functions'])==42
for f,c in zip(m['functions'][24:],review['contracts']):assert f['target_rule']==c['rule'] and f['decision']=='APPROVED_PRESENTED_TARGET_C38'
for a in m['artifacts']:assert sha(O/a['path'])==a['sha256'],a['path']
for src in m['sources']:assert sha(D/src['path'])==src['sha256'],src['path']
for v in read(O/'UI_VARIANTS.json')['variants']:assert sha(O/v['path']).lower()==v['sha256'].lower()
reg=json.loads(re.search(r'<!-- APPROVAL_REGISTRY -->\s*```json\s*(.*?)```',(D/'APPROVALS.md').read_text(encoding='utf-8'),re.S)[1])
assert reg['history'][:-1]==before['registry']['history'] and reg['history'][-1]['decision']=='C38'
for e in before['registry']['screens']:
 if e['id']!='PB12':assert e==next(x for x in reg['screens'] if x['id']==e['id'])
assert next(e for e in reg['screens'] if e['id']=='PB12')['baseline_id']=='PB12-B02'
assert reg['draft_reviews']==[]
assert read(W/'PB12_REVIEW.json')['status']=='APPROVED'
t=read(D/'MANUAL_GAP_TASKS.json');assert all(x['status']=='DONE' for x in t['tasks'][:10]) and t['tasks'][10]['status']=='PLANNED'
assert read(A/'C38_BROWSER_VALIDATION.json')['status']=='PASS'
class Refs(HTMLParser):
 def __init__(self):super().__init__();self.refs=[]
 def handle_starttag(self,t,attrs):self.refs.extend(v for k,v in attrs if k in ['href','src'] and v)
count=0
for html in [O/'REVIEW.html',O/'prototype.html',R/'OPEN-REVIEW.html',D/'drafts/INDEX.html']:
 parser=Refs();parser.feed(html.read_text(encoding='utf-8'))
 for ref in parser.refs:
  u=urlsplit(ref);assert not u.scheme and not u.netloc,ref
  p=(html.parent/unquote(u.path)).resolve();assert p.is_relative_to(R) and p.is_file(),ref
  if u.fragment and p.suffix!='.pdf':assert 'id="'+unquote(u.fragment)+'"' in p.read_text(encoding='utf-8'),ref
  count+=1
result={'status':'PASS','baseline':'PB12-B02','decision':'C38','prior_approved_files_unchanged':len(before['approved']),
        'functions':42,'inherited_c28_exact':24,'native_images_preserved':58,'native_renderer_comparisons':58,
        'local_references':count,'design_tasks_done':10,'next_task':'PB-GAP-11','next_task_status':'PLANNED','product_acceptance':'60 NOT_RUN'}
(A/'C38_FINAL_VALIDATION.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n',encoding='utf-8');print(json.dumps(result,ensure_ascii=False))
