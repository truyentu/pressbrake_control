"""Read-only verification; only the draft evidence report is written."""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit,unquote
import json,re,hashlib,sys
from PIL import Image
from verify_approvals import verify
from record_backup_gap13_approval_c41 import validate as verify_c41
R=Path(__file__).resolve().parents[2];D=R/'docs';W=D/'drafts/v0.1';A=W/'assets/information-gap14'
def read(p):return json.loads(p.read_text(encoding='utf-8'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def check():
 before=read(A/'BEFORE.json');approved={p.relative_to(R).as_posix():sha(p) for p in (D/'approved').rglob('*') if p.is_file()};assert approved==before['approved_files'] and len(approved)==5178,'Approved drift'
 for p,h in before['sources'].items():assert sha(R/p)==h,p
 result=verify(D);assert result['status']=='PASS',result;assert len(result['checked'])==24
 text=(D/'APPROVALS.md').read_text(encoding='utf-8');reg=json.loads(re.search(r'<!-- APPROVAL_REGISTRY -->\s*```json\s*(.*?)```',text,re.S)[1]);old=before['registry'];assert [e for e in reg['screens'] if e['id']!='INFORMATION']==old['screens'];assert reg['history']==old['history'];assert reg.get('draft_reviews',[])==old.get('draft_reviews',[])
 pending=[e for e in reg['screens'] if e['layout']=='NOT_REVIEWED' or e['functions']=='NOT_REVIEWED'];assert len(pending)==1 and pending[0]['id']=='INFORMATION' and pending[0]['baseline'] is None and pending[0]['readiness']=='REVIEW_READY';assert reg['history'][-1]['decision']=='C41'
 tasks=read(D/'MANUAL_GAP_TASKS.json');assert tasks['next_task']=='PB-GAP-14' and tasks['next_task_after_approval']=='PB-GAP-15';assert not tasks['implementation_started'];assert tasks['tasks'][12]['status']=='DONE' and tasks['tasks'][12]['approval']=='C41';assert tasks['tasks'][13]['status']=='REVIEW_READY' and tasks['tasks'][14]['status']=='PLANNED';assert sum(t['status']=='DONE' for t in tasks['tasks'])==13
 d=read(W/'INFORMATION_REVIEW.json');assert d['status']=='NOT_REVIEWED' and d['readiness']=='REVIEW_READY';assert d['counts']==dict(new_rules=24,data=11,audit=12,states=24,native_images=52);assert [f['id'] for f in d['functions']]==[f'IF{i:02}' for i in range(1,25)];assert all(f['status']=='NOT_REVIEWED' and f['classification']=='NEW' and f['rule'] and f['source'] for f in d['functions']);assert d['contracts']==d['functions'];assert not d['baseline_functions_changed'] and not d['baseline_reference_functions'];assert d['navigation_trace']==[dict(id='NM08',baseline='NAV-MENU-B01',scope='Navigation/return only')];assert len(d['data'])==11 and len(d['manual_audit']['items'])==12 and len(d['states'])==24
 assert not d['implementation_verified'] and not d['hardware_authorized'] and not d['full_manual_parity'] and d['hardware_calls']==0 and d['product_acceptance']==dict(total=60,status='NOT_RUN')
 model=read(A/'MODEL_VALIDATION.json');browser=read(A/'BROWSER_VALIDATION.json');visual=read(A/'VISUAL_REVIEW.json');assert model['status']=='PASS' and model['count']==29;assert browser['status']=='PASS' and browser['review_checked'] and len(browser['checks'])==12 and not browser['errors'];assert visual['status']=='PASS'
 vs=read(A/'NATIVE_VARIANTS.json');assert len(vs)==52 and vs==d['variants']==browser['variants'];assert len({v['id'] for v in vs})==52
 for v in vs:
  p=W/v['path'];assert sha(p)==v['sha256'];assert Image.open(p).size==(1280,800)
 for p,h in visual['opened_files'].items():assert sha(W/p)==h,p
 assert visual['native_hashes']=={v['path']:v['sha256'] for v in vs}
 class Links(HTMLParser):
  def __init__(self):super().__init__();self.refs=[];self.ids=set()
  def handle_starttag(self,tag,attrs):
   a=dict(attrs)
   if 'id'in a:self.ids.add(a['id'])
   for k in ('href','src'):
    if k in a:self.refs.append(a[k])
 refs=0
 for p in [R/'OPEN-REVIEW.html',D/'drafts/INDEX.html',W/'REVIEW-INFORMATION.html',W/'INFORMATION-GAP14.html']:
  parser=Links();parser.feed(p.read_text(encoding='utf-8'))
  for ref in parser.refs:
   u=urlsplit(ref);assert not u.scheme and not u.netloc,(p,ref);dest=(p.parent/unquote(u.path)).resolve() if u.path else p;assert dest.is_relative_to(R) and dest.is_file(),(p,ref);refs+=1
   if u.fragment and dest.suffix=='.html':
    other=Links();other.feed(dest.read_text(encoding='utf-8'));assert unquote(u.fragment) in other.ids,(p,ref)
 c41=verify_c41();assert c41['status']=='PASS' and c41['native_images_preserved']==84
 paths=[W/n for n in ['INFORMATION_REVIEW.json','INFORMATION_REVIEW.md','INFORMATION_CONTRACT.md','INFORMATION_GAP14_WORK_PLAN.md','REVIEW-INFORMATION.html','INFORMATION-GAP14.html']]+[A/n for n in ['model.js','panel.js','panel.css','NATIVE_VARIANTS.json','MODEL_VALIDATION.json','BROWSER_VALIDATION.json','VISUAL_REVIEW.json','SOURCE_EVIDENCE.json']]
 report=dict(status='PASS',screen='INFORMATION',task='PB-GAP-14',approval='NOT_REVIEWED',last_decision='C41',active_approved=24,approved_files_unchanged=len(approved),rules=24,data=11,audit=12,states=24,native_images=52,model_tests=model['count'],browser_groups=len(browser['checks']),local_references=refs,c41_frozen_native=84,full_manual_parity=False,product_acceptance='60 NOT_RUN',artifacts={p.relative_to(W).as_posix():sha(p) for p in paths})
 (A/'FINAL_VALIDATION.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n',encoding='utf-8');return {k:v for k,v in report.items() if k!='artifacts'}
if __name__=='__main__':
 try:print(json.dumps(check(),ensure_ascii=False))
 except Exception as ex:print(type(ex).__name__+':'+str(ex),file=sys.stderr);raise
