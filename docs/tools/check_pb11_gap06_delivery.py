"""Read-only authority/source checks; writes only the task06 validation report."""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit,unquote
import hashlib,json,re,subprocess,sys
R=Path(__file__).resolve().parents[2];D=R/'docs';W=D/'drafts/v0.1';A=W/'assets/pb11-gap06'
read=lambda p:json.loads(p.read_text(encoding='utf-8'));sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
before=read(A/'BEFORE.json');s=(D/'APPROVALS.md').read_text(encoding='utf-8');reg=json.loads(re.search(r'<!-- APPROVAL_REGISTRY -->\s*```json\s*(.*?)```',s,re.S)[1]);d=read(W/'PREFERENCES_REVIEW.json')
for p,h in before['approved'].items():assert sha(D/p)==h,p+' approved drift'
assert len(before['approved'])==1690
assert reg['screens']==before['registry']['screens'] and reg['history']==before['registry']['history']
for e in reg['screens']:
 assert sha(D/e['baseline']).upper()==e['manifest_sha256']
active_function_count=sum(len(read(D/e['baseline'])['functions']) for e in reg['screens']);assert active_function_count==523
pending=reg['draft_reviews'];assert len(pending)==3 and {e['screen_id'] for e in pending}=={s['id'] for s in d['screens']}
assert all(x['status']=='NOT_REVIEWED' and x['task']=='PB-GAP-06' and x['anchor']==x['screen_id'] for x in pending)
assert d['review_status']=='NOT_REVIEWED' and d['readiness']=='REVIEW_READY'
assert [len(d[k]) for k in ['screens','functions','data','manual_audit','scenarios','native_images']]==[3,73,16,27,34,68]
assert sum(f['delta_kind']=='INHERITED' for f in d['functions'])==38 and sum(f['delta_kind']=='CHANGED' for f in d['functions'])==27
for sc in d['screens']:
 e=next(e for e in reg['screens'] if e['id']==sc['id']);assert e['baseline_id']==sc['based_on'];old={f['id']:f for f in read(D/e['baseline'])['functions']}
 for f in [f for f in d['functions'] if f['screen_id']==sc['id'] and f['delta_kind']=='INHERITED']:
  assert f['target_rule']==old[f['id']]['target_rule'] and f['decision']==old[f['id']]['decision']
for src in d['sources']:assert sha(D/src['path'])==src['sha256'],src['id']
contracts=read(A/'CONTROL_CONTRACTS.json');assert len(contracts['resolved'])==44
for item in contracts['resolved']:
 sid,fid=item['reference'].split(':',1);e=next(e for e in reg['screens'] if e['id']==sid);assert e['baseline_id']==item['baseline'];f=next(f for f in read(D/e['baseline'])['functions'] if f['id']==fid);assert f['target_rule']==item['rule']

captures=read(A/'CAPTURES.json');assert captures==d['native_images']
for im in captures:assert sha(W/im['path'])==im['sha256']
model=read(A/'MODEL_VALIDATION.json');assert model['status']=='PASS' and model['pass']==model['total']==35 and model['model_sha256']==sha(A/'model.js')
browser=read(A/'BROWSER_VALIDATION.json');assert browser['status']=='PASS' and browser['review_checked'] and len(browser['checks'])==15 and not browser['errors']
assert browser['renderer_hashes']=={n:sha(A/n) for n in ['model.js','panel.js','panel.css']}
visual=read(A/'VISUAL_REVIEW.json');assert visual['status']=='PASS' and visual['native_images_inspected']==68 and visual['native_hashes']=={im['path']:im['sha256'] for im in captures}
plan=read(D/'MANUAL_GAP_TASKS.json');assert len(plan['tasks'])==42 and [t['status'] for t in plan['tasks'][:6]]==['DONE']*5+['REVIEW_READY'] and plan['next_task']=='PB-GAP-06' and plan['tasks'][6]['status']=='PLANNED'
assert not d['full_manual_parity'] and not d['product_implementation'] and not d['hardware_requests_implemented'] and not d['persistence_implemented'] and d['product_acceptance']=='60 NOT_RUN'
class Refs(HTMLParser):
 def __init__(self):super().__init__();self.refs=[];self.ids=set()
 def handle_starttag(self,tag,attrs):
  a=dict(attrs)
  if 'id' in a:self.ids.add(a['id'])
  if tag in ['a','link'] and a.get('href'):self.refs.append(a['href'])
  if tag in ['img','script'] and a.get('src'):self.refs.append(a['src'])
files=[R/'OPEN-REVIEW.html',R/'OPEN-PREFERENCES.html',R/'OPEN-PB11-P2.html',D/'drafts/INDEX.html',W/'REVIEW-PREFERENCES.html',W/'PREFERENCES-GAP06.html',W/'REVIEW-PB06-DIES.html']
files += [D/Path(e['baseline']).parent/'REVIEW.html' for e in reg['screens'] if (D/Path(e['baseline']).parent/'REVIEW.html').exists()]
refs=anchors=spa=0
for f in files:
 parser=Refs();parser.feed(f.read_text(encoding='utf-8'))
 for ref in parser.refs:
  u=urlsplit(ref)
  if u.scheme in ['https','http','mailto','data']:continue
  assert not u.scheme,ref
  target=(f.parent/unquote(u.path)).resolve() if u.path else f
  assert target.is_relative_to(R) and target.is_file(),str(f)+': '+ref
  refs+=1
  if u.fragment and target.suffix.lower()=='.html':
   page=target.read_text(encoding='utf-8');pa=Refs();pa.feed(page);frag=unquote(u.fragment)
   if target.name=='REVIEW-PREFERENCES-C20-COMPANION.html':assert frag in page;spa+=1
   else:assert frag in pa.ids,str(f)+': missing anchor '+ref;anchors+=1
# Entries still opening P2/P5 through a legacy SPA may be retained as explicit companion routes.
v=subprocess.run([sys.executable,'-B',str(D/'tools/verify_approvals.py')],cwd=R,capture_output=True,text=True,encoding='utf-8');assert v.returncode==0,v.stdout+v.stderr;verification=json.loads(v.stdout);assert verification['status']=='PASS'
evidence=[D/'APPROVALS.md',D/'PROJECT_STATUS.md',D/'NEXT_TASK_BRIEF.md',D/'MANUAL_GAP_TASKS.json',D/'drafts/INDEX.html',R/'OPEN-REVIEW.html',W/'PREFERENCES_REVIEW.json',W/'PREFERENCES_REVIEW.md',W/'REVIEW-PREFERENCES.html',W/'PREFERENCES-GAP06.html',W/'PB11_GAP06_WORK_PLAN.md',W/'tools/check_pb11_gap06_model.cjs',W/'tools/check_pb11_gap06_browser.cjs',D/'tools/prepare_pb11_gap06_dossier.py',D/'tools/build_pb11_gap06_review.py',Path(__file__)]
evidence += [A/n for n in ['model.js','panel.js','panel.css','CONTROL_CONTRACTS.json','CAPTURES.json','HOTSPOTS.json','MODEL_VALIDATION.json','BROWSER_VALIDATION.json','VISUAL_REVIEW.json','VISUAL_REVIEW.md']]
result=dict(status='PASS',date='2026-11-10',task='PB-GAP-06',readiness='REVIEW_READY',review_status='NOT_REVIEWED',approved_files_unchanged=1690,active_registry_and_history_unchanged=True,active_approved_entries=22,active_function_entries=523,pending_child_deltas=3,model_tests=35,browser_groups=15,native_images=68,inherited_rules_unchanged=38,changed_rules=27,new_rules=8,local_references_checked=refs,anchors_checked=anchors,legacy_spa_routes_checked=spa,full_manual_parity=False,product_acceptance='60 NOT_RUN',hardware_requests=False,approval_verifier=verification,evidence_hashes={p.relative_to(R).as_posix():sha(p) for p in evidence})
(A/'FINAL_VALIDATION.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n',encoding='utf-8');print(json.dumps({k:v for k,v in result.items() if k not in ['approval_verifier','evidence_hashes']},ensure_ascii=False))
