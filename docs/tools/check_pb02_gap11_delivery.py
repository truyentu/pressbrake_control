"""Validate the pending GAP11 dossier; never rewrites approved files or hashes."""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit,unquote
from PIL import Image
import hashlib,json,re
D=Path(__file__).resolve().parents[1];R=D.parent;W=D/'drafts/v0.1';A=W/'assets/pb02-gap11'
def read(p):return json.loads(p.read_text(encoding='utf-8'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
before=read(A/'BEFORE.json')
actual={p.relative_to(D).as_posix() for p in (D/'approved').rglob('*') if p.is_file()}
assert actual==set(before['approved']),(len(actual),len(before['approved']))
for p,h in before['approved'].items():assert sha(D/p)==h,p
j=read(W/'PB02_FILES_GAP11_REVIEW.json');assert j==read(W/'PB02_PROGRAMS_REVIEW.json')
assert j['counts']=={'baseline_rules':130,'inherited':118,'changed':12,'new':25,'rules_total':155,'data':22,'audit_new':22,'audit_inherited':32,'scenarios':38,'native':80}
assert j['status']=='NOT_REVIEWED' and j['readiness']=='REVIEW_READY'
assert j['implementation_verified'] is False and j['hardware_authorized'] is False and j['hardware_calls']==0
assert j['full_manual_parity'] is False and j['product_acceptance']=={'total':60,'status':'NOT_RUN'}
changed={'PB02':{'PF24',*[f'PF{n}' for n in range(28,36)]},'PB05':{'PC31'},'PB06':{'PD38','PD39'}}
new={'PB02':{f'FM{n:02}' for n in range(1,25)},'PB05':{'PC45'},'PB06':set()}
delta_counts={'INHERITED':0,'CHANGED':0,'NEW':0}
for owner,b in {'PB02':'B01','PB05':'B03','PB06':'B02'}.items():
 old=read(D/'approved'/owner/b/'FUNCTIONS.json')['functions'];assert j['baseline_reference_functions'][owner]==old
 prior={f['id']:f for f in old};fs=j['functions_by_screen'][owner]
 assert len(fs)==len({f['id'] for f in fs})
 assert {f['id'] for f in fs}==set(prior)|new[owner]
 for f in fs:
  ident=f['id'];kind=f['delta'];delta_counts[kind]+=1
  if ident in changed[owner]:assert kind=='CHANGED'
  elif ident in new[owner]:assert kind=='NEW'
  else:assert kind=='INHERITED' and f['target_rule']==prior[ident]['target_rule']
 for c in [x for x in j['contracts'] if x['owner']==owner]:
  assert c['status']=='NOT_REVIEWED' and all(c.get(k) for k in ['label','rule','source','trigger','preconditions','cancel_or_failure','gate'])
  assert c['rule']==next(f['target_rule'] for f in fs if f['id']==c['id'])
  if c['classification']=='CHANGED':assert c['prior_target_rule']==prior[c['id']]['target_rule']
  else:assert c['classification']=='NEW' and c['id'] in new[owner]
assert delta_counts=={'INHERITED':118,'CHANGED':12,'NEW':25}
assert len(j['contracts'])==len({(c['owner'],c['id']) for c in j['contracts']})==37
assert len(j['data'])==22 and len(j['manual_audit']['items'])==22 and len(j['states'])==38
old_audit=read(A/'prior/PB02_MANUAL_AUDIT.json')['items']
assert j['manual_audit']['inherited_items']==old_audit and len(old_audit)==32
audit=read(W/'PB02_MANUAL_AUDIT.json');assert audit['inherited_items']==old_audit and audit['items']==old_audit+j['manual_audit']['items']
for src in j['sources']:assert sha(D/src['path'])==src['sha256'],src['path']
assert len(j['variants'])==80 and j['variants']==read(A/'NATIVE_VARIANTS.json')
for v in j['variants']:
 p=W/v['path'];assert sha(p)==v['sha256'],v['id']
 with Image.open(p) as im:assert im.size==(1280,800)
for context in read(A/'CALLER_CONTEXTS.json'):
 assert sha(D/context['source'])==context['source_sha256']
 assert sha(A/context['path'])==context['sha256']
model=read(A/'MODEL_VALIDATION.json');assert model['status']=='PASS' and model['tests']==43
browser=read(A/'BROWSER_VALIDATION.json');assert browser['status']=='PASS' and browser['review_checked'] is True and browser['errors']==[]
assert browser['variants']==j['variants'] and len(browser['checks'])==15
visual=read(A/'VISUAL_REVIEW.json');assert visual['status']=='REVIEWED'
assert visual['native_images']=={v['id']:v['sha256'] for v in j['variants']}
for p,h in visual['opened_artifacts'].items():assert sha(W/p)==h,p
for p,h in before['prior_drafts'].items():assert sha(A/'prior'/Path(p).name)==h,p
for name in ['model.js','panel.js']:
 code=(A/name).read_text(encoding='utf-8')
 assert not re.search(r'\b(fetch|XMLHttpRequest|WebSocket|localStorage|sessionStorage)\b',code)
class Refs(HTMLParser):
 def __init__(self):super().__init__();self.refs=[]
 def handle_starttag(self,t,attrs):self.refs.extend(v for k,v in attrs if k in ['src','href'] and v)
count=0
for html in [W/'REVIEW-PB02-PROGRAMS.html',W/'PB02-FILES-GAP11.html',R/'OPEN-REVIEW.html',D/'drafts/INDEX.html',R/'OPEN-PREFERENCES.html',R/'OPEN-PB11-P2.html']:
 parser=Refs();parser.feed(html.read_text(encoding='utf-8'))
 for ref in parser.refs:
  u=urlsplit(ref);assert not u.scheme and not u.netloc,ref
  p=(html.parent/unquote(u.path)).resolve();assert p.is_relative_to(R) and p.is_file(),str(html)+':'+ref
  if u.fragment and p.suffix!='.pdf':assert 'id="'+unquote(u.fragment)+'"' in p.read_text(encoding='utf-8'),ref
  count+=1
reg=json.loads(re.search(r'<!-- APPROVAL_REGISTRY -->\s*```json\s*(.*?)```',(D/'APPROVALS.md').read_text(encoding='utf-8'),re.S)[1])
for k,v in before['registry'].items():
 if k!='draft_reviews':assert reg[k]==v,k
drafts=reg['draft_reviews'];assert len(drafts)==3 and {d['screen_id'] for d in drafts}=={'PB02','PB05','PB06'}
for d in drafts:
 assert d['task']=='PB-GAP-11' and d['status']=='NOT_REVIEWED' and d['readiness']=='REVIEW_READY'
 assert d['based_on']==j['based_on'][d['screen_id']] and d['review']=='drafts/v0.1/REVIEW-PB02-PROGRAMS.html'
 assert 'id="'+d['anchor']+'"' in (D/d['review']).read_text(encoding='utf-8')
tasks=read(D/'MANUAL_GAP_TASKS.json');assert all(t['status']=='DONE' for t in tasks['tasks'][:10])
assert tasks['tasks'][10]['status']=='REVIEW_READY' and tasks['tasks'][11]['status']=='PLANNED'
assert 'GAP11 chưa bắt đầu' not in (R/'OPEN-REVIEW.html').read_text(encoding='utf-8')
result={'status':'PASS','approved_files_unchanged':len(actual),'active_entries':len(reg['screens']),'rules':delta_counts,'contracts_pending':37,'data_groups':22,'audit_new':22,'audit_inherited':32,'native_images':80,'model_tests':43,'browser_groups':15,'local_references':count,'product_acceptance':'60 NOT_RUN','full_manual_parity':False,
 'verified_artifact_hashes':{p.relative_to(W).as_posix():sha(p) for p in [W/'REVIEW-PB02-PROGRAMS.html',W/'PB02-FILES-GAP11.html',A/'model.js',A/'panel.js',A/'panel.css',A/'fixtures.js',W/'PB02_FILES_GAP11_REVIEW.json',A/'MODEL_VALIDATION.json',A/'BROWSER_VALIDATION.json',A/'VISUAL_REVIEW.json']}}
(A/'FINAL_VALIDATION.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print(json.dumps({k:v for k,v in result.items() if k!='verified_artifact_hashes'},ensure_ascii=False))
