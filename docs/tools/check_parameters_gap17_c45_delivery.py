"""Read-only approval/batch-assessment checks; writes only C45 draft evidence."""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit,unquote
from collections import Counter
import hashlib,json,re
from verify_approvals import verify
from record_parameters_gap17_approval_c45 import validate,USER
R=Path(__file__).resolve().parents[2];D=R/'docs';W=D/'drafts/v0.1';A=W/'assets/parameters-gap17';O=D/'approved/PARAMETERS-QUIT/B01'
def read(p):return json.loads(p.read_text(encoding='utf-8'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest().upper()
def check():
 f=validate();assert f['status']=='PASS' and f['native_images_preserved']==68 and f['new_rules']==40
 v=verify(D);assert v['status']=='PASS' and len(v['checked'])==28,v
 b=read(A/'C45_BEFORE.json');auth=(D/'APPROVALS.md').read_text(encoding='utf-8');reg=json.loads(re.search(r'<!-- APPROVAL_REGISTRY -->\s*```json\s*(.*?)```',auth,re.S)[1]);old=b['registry'];assert reg['history'][:-1]==old['history'];assert reg['history'][-1]['decision']=='C45' and reg['history'][-1]['evidence']==USER
 assert [x for x in reg['screens'] if x['id']!='PARAMETERS-QUIT']==[x for x in old['screens'] if x['id']!='PARAMETERS-QUIT'];assert reg.get('draft_reviews',[])==old.get('draft_reviews',[])
 e=next(x for x in reg['screens'] if x['id']=='PARAMETERS-QUIT');assert e['baseline_id']=='PARAMETERS-QUIT-B01' and e['layout']==e['functions']=='APPROVED';assert not [x for x in reg['screens'] if x['layout']=='NOT_REVIEWED' or x['functions']=='NOT_REVIEWED']
 allfiles={p.relative_to(D).as_posix():sha(p) for p in (D/'approved').rglob('*') if p.is_file()};assert len(allfiles)==5540;assert all(allfiles[p]==h for p,h in b['approved'].items());assert len(b['approved'])==5444
 t=read(D/'MANUAL_GAP_TASKS.json');previous=read(A/'C45_BEFORE_TASKS.json');assert t['tasks'][:16]==previous['tasks'][:16] and t['tasks'][17:]==previous['tasks'][17:];assert t['tasks'][16]['status']=='DONE' and t['tasks'][16]['approval']=='C45';assert t['next_task']=='PB-GAP-18' and not t['implementation_started'];assert dict(Counter(x['status'] for x in t['tasks']))==dict(DONE=17,PLANNED=12,DEFERRED=12,SEPARATE_PHASE=1)
 browser=read(A/'C45_BROWSER_VALIDATION.json');assert browser['status']=='PASS' and browser['review_checked'] and len(browser['checks'])==15 and browser['native_images']==68 and not browser['errors'];assert browser['variants']==read(A/'NATIVE_VARIANTS.json');assert read(O/'evidence/MODEL_VALIDATION.json')['count']==46
 for name in ['PARAMETERS_CONTRACT.md','QUIT_CONTRACT.md']:assert name in {x['path'] for x in read(O/'BASELINE.json')['artifacts']}
 a=read(D/'remaining-gaps-batch-assessment.json');assert a['status']=='ASSESSMENT_COMPLETE_NOT_A_DRAFT_BUNDLE' and a['based_on_decision']=='C45';assert a['remaining_tasks']==25 and len(a['tasks'])==25 and a['possible_single_design_plan_review'] and not a['possible_preapproval_of_results'] and not a['remaining_bundle_started'] and not a['hardware_execution_authorized'];assert a['product_acceptance']=='60 NOT_RUN' and not a['full_manual_parity']
 for p,h in a['sources'].items():assert sha(D/p)==h.upper(),p
 assert [x['id'] for x in a['tasks']]==[x['id'] for x in t['tasks'][17:]]
 assert Counter(x['batch_class'] for x in a['tasks'])==Counter(DESIGN=1,RESEARCH_DESIGN=6,EXECUTION_EVIDENCE=5,DEFERRED_OPTION=12,SEPARATE_PROCEDURE=1)
 for x,y in zip(a['tasks'],t['tasks'][17:]):assert x['current_status']==y['status'] and x['depends_on']==y['depends_on'] and x['canonical_deliverables']==y['deliverables'] and not x['approval_now'] and not x['execution_done']
 tasks={x['id']:x for x in t['tasks']}
 def walk(k,ancestors):
  assert k not in ancestors,'Dependency cycle';assert k in tasks
  for dep in tasks[k]['depends_on']:walk(dep,ancestors|{k})
 for x in a['tasks']:walk(x['id'],set())
 class Links(HTMLParser):
  def __init__(self):super().__init__();self.refs=[];self.ids=set()
  def handle_starttag(self,tag,attrs):
   z=dict(attrs);self.refs.extend(z[k] for k in ['href','src'] if z.get(k))
   if 'id' in z:self.ids.add(z['id'])
 refs=0
 for p in [R/'OPEN-REVIEW.html',D/'drafts/INDEX.html']:
  body=p.read_text(encoding='utf-8');assert 'approved/PARAMETERS-QUIT/B01/REVIEW.html' in body and 'plan-remaining-gaps-batch-review.md' in body
  parser=Links();parser.feed(body)
  for ref in parser.refs:
   u=urlsplit(ref);assert not u.scheme and not u.netloc;dest=(p.parent/unquote(u.path)).resolve() if u.path else p;assert dest.is_relative_to(R) and dest.is_file(),(p,ref);refs+=1
   if u.fragment and dest.suffix=='.html':other=Links();other.feed(dest.read_text(encoding='utf-8'));assert unquote(u.fragment) in other.ids
 index=(D/'drafts/INDEX.html').read_text(encoding='utf-8');assert 'Đang chờ duyệt (0 mục)' in index
 plan=(D/'plan-remaining-gaps-batch-review.md').read_text(encoding='utf-8');assert len(re.findall(r'^\| \d{2} ·',plan,re.M))==25
 assert 'C45 đã chốt' in (D/'PROJECT_STATUS.md').read_text(encoding='utf-8').split('## Checkpoint trước C45')[0]
 paths=[D/'plan-remaining-gaps-batch-review.md',D/'remaining-gaps-batch-assessment.json',D/'MANUAL_GAP_TASKS.json',D/'PROJECT_STATUS.md',D/'NEXT_TASK_BRIEF.md',R/'OPEN-REVIEW.html',D/'drafts/INDEX.html']
 out=dict(status='PASS',decision='C45',baseline='PARAMETERS-QUIT-B01',active_scopes=28,approved_files=5540,old_approved_unchanged=5444,native_images_preserved=68,model_tests_in_reviewed_evidence=46,frozen_browser_groups=15,root_index_local_references=refs,remaining_assessed=25,remaining_statuses_unchanged=True,pending=0,bundle_started=False,implementation_verified=False,hardware_authorized=False,full_manual_parity=False,product_acceptance='60 NOT_RUN',artifacts={p.relative_to(R).as_posix():sha(p) for p in paths},opened_frozen_review_images={n:sha(A/n) for n in ['C45-review-desktop.png','C45-review-mobile.png']})
 (A/'C45_DELIVERY_VALIDATION.json').write_text(json.dumps(out,ensure_ascii=False,indent=2)+'\n',encoding='utf-8');return {k:z for k,z in out.items() if k not in ['artifacts','opened_frozen_review_images']}
if __name__=='__main__':print(json.dumps(check(),ensure_ascii=False))
