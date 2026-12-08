"""Read-only audit of the published C39 packages and project entry points."""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit,unquote
import json,re
import record_pb02_gap11_approval_c39 as freeze
from verify_approvals import verify
D=Path(__file__).resolve().parents[1];R=D.parent;W=D/'drafts/v0.1';A=W/'assets/pb02-gap11'
result=freeze.validate();before=freeze.read(A/'C39_BEFORE.json');text=(D/'APPROVALS.md').read_text(encoding='utf-8');reg=json.loads(re.search(freeze.PATTERN,text,re.S)[2])
assert reg['history'][:-1]==before['registry']['history'] and reg['history'][-1]['decision']=='C39'
assert reg['history'][-1]['evidence']=='ok,duyệt GAP-11'
assert reg['draft_reviews']==[x for x in before['registry']['draft_reviews'] if x['task']!='PB-GAP-11']==[]
changed={'PB02':'PB02-B02','PB05':'PB05-B04','PB06':'PB06-B03'}
for entry in reg['screens']:
 prior=next(e for e in before['registry']['screens'] if e['id']==entry['id'])
 if entry['id'] not in changed:assert entry==prior,entry['id']
 else:
  assert entry['baseline_id']==changed[entry['id']]
  assert entry['manifest_sha256']==freeze.sha(D/entry['baseline'])
for k,v in before['registry'].items():
 if k not in ['screens','history','draft_reviews']:assert reg[k]==v,k
tasks=freeze.read(D/'MANUAL_GAP_TASKS.json');assert len(tasks['tasks'])==42
assert all(t['status']=='DONE' for t in tasks['tasks'][:11]) and tasks['tasks'][11]['status']=='PLANNED' and tasks['next_task']=='PB-GAP-12'
assert tasks['tasks'][10]['approval']=='C39'
class Refs(HTMLParser):
 def __init__(self):super().__init__();self.refs=[]
 def handle_starttag(self,t,attrs):self.refs.extend(v for k,v in attrs if k in ['src','href'] and v)
links=0
for html in [R/'OPEN-REVIEW.html',D/'drafts/INDEX.html',R/'OPEN-PREFERENCES.html',R/'OPEN-PB11-P2.html']:
 parser=Refs();parser.feed(html.read_text(encoding='utf-8'))
 for ref in parser.refs:
  u=urlsplit(ref);assert not u.scheme and not u.netloc,ref
  target=(html.parent/unquote(u.path)).resolve();assert target.is_relative_to(R) and target.is_file(),(html,ref)
  if u.fragment and target.suffix!='.pdf':assert 'id="'+unquote(u.fragment)+'"' in target.read_text(encoding='utf-8'),ref
  links+=1
index=(D/'drafts/INDEX.html').read_text(encoding='utf-8');assert 'Đang chờ duyệt (0 mục)' in index and 'GAP11 chưa bắt đầu' not in index
root=(R/'OPEN-REVIEW.html').read_text(encoding='utf-8');assert 'GAP11 · Draft đang chờ duyệt' not in root and 'GAP11 đã chốt C39' in root
status=(D/'PROJECT_STATUS.md').read_text(encoding='utf-8');assert '## Checkpoint hiện hành — GAP11 đã duyệt C39' in status
browser=freeze.read(A/'C39_BROWSER_VALIDATION.json');assert browser['status']=='PASS' and browser['frozen_variants']==240 and browser['errors']==[]
approval=verify(D);assert approval['status']=='PASS',approval
result.update(active_entries=approval['screens'],pending_scopes=0,design_tasks_approved=11,total_tasks=42,next_task='PB-GAP-12',next_task_status='PLANNED',entry_point_links=links,frozen_browser_renders=240,approval_verifier='PASS')
freeze.save(A/'C39_FINAL_VALIDATION.json',result);print(json.dumps(result,ensure_ascii=False))
