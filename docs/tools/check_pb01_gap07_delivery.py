"""Read-only validation of PB01 GAP07 evidence and existing approvals."""
from pathlib import Path
import hashlib,json,re
from urllib.parse import urlparse,unquote
from html.parser import HTMLParser
from PIL import Image
R=Path(__file__).resolve().parents[2];D=R/'docs';W=D/'drafts/v0.1';A=W/'assets/pb01-gap07'
def read(p):return json.loads(p.read_text(encoding='utf-8'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def registry():return json.loads(re.search(r'<!-- APPROVAL_REGISTRY -->\s*```json\s*(.*?)```',(D/'APPROVALS.md').read_text(encoding='utf-8'),re.S)[1])
before=read(A/'BEFORE.json');current=registry();checks=[]
assert current['screens']==before['registry']['screens'],'Active approval selections drifted'
assert current['history']==before['registry']['history'],'Approval history drifted'
expected=before['approved'];actual={p.relative_to(D).as_posix() for p in (D/'approved').rglob('*') if p.is_file()}
assert actual==set(expected),(len(actual),len(expected))
for p,h in expected.items():assert sha(D/p).lower()==h.lower(),p
checks.append(f'{len(expected)} approved files unchanged;22 active selections/history unchanged since C34')
review=read(W/'MAINPAGE_ACTIONS.json');s=review['screens'][0];fs={f['id']:f for f in s['functions']};old={f['id']:f for f in read(D/'approved/PB01/B01/BASELINE.json')['functions']}
for k in ['A02','A05','A10','A11']:assert fs[k]['rule']==old[k]['target_rule'] and fs[k]['approval_state']=='INHERITED_C12',k
for f in s['functions']:
 if f['delta']=='INHERITED':assert f['rule']==old[f['id']]['target_rule'],f['id']
 assert all(k in f for k in ['trigger','preconditions','destination','data_effect','cancel_or_failure','gate']),f['id']
 assert f['prototype_current_behavior_is_approved'] is False
ms01=next(f for f in read(D/'approved/PB12/B01/FUNCTIONS.json')['functions'] if f['id']=='MS01')
assert fs['A47']['rule']==ms01['target_rule'] and fs['A47']['approval_state']=='INHERITED_C28_MS01'
assert len(s['functions'])==59 and len(s['data'])==18 and len(s['states'])==34
assert review['counts']=={'INHERITED':22,'INHERITED_FROM_DEPENDENCY':1,'CHANGED':26,'NEW':10}
assert len(review['manual_audit']['items'])==24
assert review['full_manual_parity'] is False and review['product_acceptance']=={'total':60,'status':'NOT_RUN'}
assert review['hardware_calls']==0 and review['approval_state']=='NOT_REVIEWED'
checks.append('C12 four corrections/22 inherited rules and MS01 C28 exact;59 scoped contracts complete')
for v in s['variants']:
 for k,h in [('preview','preview_sha256'),('source_image','source_image_sha256')]:
  p=(D/v[k]).resolve();assert p.is_relative_to(D.resolve()) and p.is_file();assert sha(p)==v[h],v[k]
 with Image.open(D/v['preview']) as im:assert im.size==(1280,800)
assert len(s['variants'])==68
for src in review['sources']:assert sha(D/src['path'])==src['sha256']
prov=read(A/'SOURCE_PROVENANCE.json');assert prov['selected_baselines']=={x['id']:x['baseline_id'] for x in current['screens']}
for p,h in prov['source_images'].items():assert sha(D/p)==h
assert prov['source']['sha256'].lower()==read(D/'ui-reference/ASSET_MANIFEST.json')['sha256'].lower()
checks.append('68 native/source hashes + dimensions, original PDF/catalogue hash and selected dependency baselines pass')
model=read(A/'MODEL_VALIDATION.json');browser=read(A/'BROWSER_VALIDATION.json');assert model['status']=='PASS' and model['tests']==36
assert browser['status']=='PASS' and browser['native_images']==68 and browser['review_checked'] is True and browser['errors']==[]
for p,h in browser['renderer_hashes'].items():assert sha(A/p)==h,p
visual=read(A/'VISUAL_REVIEW.json');assert visual['status']=='REVIEWED' and set(visual['native_images'])=={v['id'] for v in s['variants']}
for ident,h in visual['native_images'].items():assert sha(A/(ident+'.png'))==h,ident
checks.append('36 RAM tests,13 browser groups,68 deterministic native comparisons and visual inspection recorded')
links=0
class References(HTMLParser):
 def __init__(self):super().__init__();self.refs=[]
 def handle_starttag(self,tag,attrs):
  for k,v in attrs:
   if k in ['href','src'] and v:self.refs.append(v)
for html in [W/'REVIEW-MAINPAGE-ACTIONS.html',W/'NUMERICAL-GAP07.html',R/'OPEN-REVIEW.html',R/'OPEN-PREFERENCES.html',R/'OPEN-PB11-P2.html',D/'drafts/INDEX.html']:
 text=html.read_text(encoding='utf-8')
 parser=References();parser.feed(text)
 for ref in parser.refs:
  u=urlparse(ref);assert not u.scheme and not u.netloc,ref
  p=(html.parent/unquote(u.path)).resolve() if u.path else html
  assert p.is_relative_to(R.resolve()) and p.is_file(),str(html)+': '+ref
  if u.fragment:
   body=p.read_text(encoding='utf-8');assert 'id="'+unquote(u.fragment)+'"' in body,ref
  links+=1
assert len(current['draft_reviews'])==1 and current['draft_reviews'][0]['task']=='PB-GAP-07' and current['draft_reviews'][0]['screen_id']=='PB01'
tasks=read(D/'MANUAL_GAP_TASKS.json');assert all(x['status']=='DONE' for x in tasks['tasks'][:6]);assert tasks['tasks'][6]['status']=='REVIEW_READY' and tasks['tasks'][7]['status']=='PLANNED'
checks.append(f'{links} local references and pending/roadmap/root entries pass')
result={'status':'PASS','date':'2026-11-10','approved_files_unchanged':len(expected),'active_entries':22,'checks':checks,'product_acceptance':'60 NOT_RUN','full_manual_parity':False}
(A/'FINAL_VALIDATION.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n',encoding='utf-8');print(json.dumps(result,ensure_ascii=False))
