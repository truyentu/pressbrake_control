"""Verify the current GAP16 draft andunchanged approval bytes;only writes draft evidence."""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit,unquote
import hashlib,json,re,sys
from PIL import Image
from verify_approvals import verify
from record_statistics_gap15_approval_c43 import validate as verify_c43
R=Path(__file__).resolve().parents[2];D=R/'docs';W=D/'drafts/v0.1';A=W/'assets/service-logs-gap16'
def read(p):return json.loads(p.read_text(encoding='utf-8'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def check():
 b=read(A/'BEFORE.json');approved={p.relative_to(R).as_posix():sha(p) for p in (D/'approved').rglob('*') if p.is_file()};assert approved==b['approved_files'] and len(approved)==5350,'Approved drift'
 for p,h in b['sources'].items():assert sha(R/p)==h,p
 v=verify(D);assert v['status']=='PASS',v;assert len(v['checked'])==26
 auth=(D/'APPROVALS.md').read_text(encoding='utf-8');reg=json.loads(re.search(r'<!-- APPROVAL_REGISTRY -->\s*```json\s*(.*?)```',auth,re.S)[1]);old=b['registry'];assert [x for x in reg['screens'] if x['id']!='SERVICE-LOGS']==old['screens'];assert reg['history']==old['history'] and reg['history'][-1]['decision']=='C43';assert reg.get('draft_reviews',[])==old.get('draft_reviews',[])
 pending=[x for x in reg['screens'] if x['layout']=='NOT_REVIEWED' or x['functions']=='NOT_REVIEWED'];assert len(pending)==1 and pending[0]['id']=='SERVICE-LOGS' and pending[0]['baseline'] is None and pending[0]['readiness']=='REVIEW_READY'
 t=read(D/'MANUAL_GAP_TASKS.json');assert t['next_task']=='PB-GAP-16' and t['next_task_after_approval']=='PB-GAP-17' and not t['implementation_started'];assert t['tasks'][14]['status']=='DONE' and t['tasks'][14]['approval']=='C43';assert t['tasks'][15]['status']=='REVIEW_READY' and t['tasks'][16]['status']=='PLANNED';assert sum(x['status']=='DONE' for x in t['tasks'])==15
 d=read(W/'SERVICE_LOGS_REVIEW.json');assert d['status']=='NOT_REVIEWED' and d['readiness']=='REVIEW_READY';assert d['counts']==dict(new_rules=36,data=18,audit=14,states=32,native_images=68);assert [x['id'] for x in d['functions']]==[f'SL{i:02}' for i in range(1,37)];assert all(x['status']=='NOT_REVIEWED' and x['classification']=='NEW' and x['rule'] and x['source'] for x in d['functions']);assert d['contracts']==d['functions'];assert not d['baseline_functions_changed'] and not d['baseline_reference_functions'];assert d['navigation_trace']==[dict(id='NM10',baseline='NAV-MENU-B01',scope='Approved entry only;destination OPEN/HOLD unchanged')];assert len(d['data'])==18 and len(d['manual_audit']['items'])==14 and len(d['states'])==32
 assert not d['implementation_verified'] and not d['hardware_authorized'] and not d['full_manual_parity'] and d['hardware_calls']==0 and d['product_acceptance']==dict(total=60,status='NOT_RUN')
 model=read(A/'MODEL_VALIDATION.json');browser=read(A/'BROWSER_VALIDATION.json');visual=read(A/'VISUAL_REVIEW.json');assert model['status']=='PASS' and model['count']==41;assert browser['status']=='PASS' and browser['review_checked'] and len(browser['checks'])==15 and not browser['errors'];assert visual['status']=='PASS'
 vs=read(A/'NATIVE_VARIANTS.json');assert len(vs)==68 and vs==d['variants']==browser['variants'];assert len({x['id'] for x in vs})==68
 for x in vs:assert sha(W/x['path'])==x['sha256'] and Image.open(W/x['path']).size==(1280,800),x['id']
 for p,h in visual['opened_files'].items():assert sha(W/p)==h,p
 assert visual['native_hashes']=={x['path']:x['sha256'] for x in vs}
 class Links(HTMLParser):
  def __init__(self):super().__init__();self.refs=[];self.ids=set()
  def handle_starttag(self,tag,attrs):
   a=dict(attrs)
   if 'id'in a:self.ids.add(a['id'])
   self.refs.extend(a[k] for k in ('href','src') if a.get(k))
 refs=0
 for p in [R/'OPEN-REVIEW.html',D/'drafts/INDEX.html',W/'REVIEW-SERVICE-LOGS.html',W/'SERVICE-LOGS-GAP16.html']:
  parser=Links();parser.feed(p.read_text(encoding='utf-8'))
  for ref in parser.refs:
   u=urlsplit(ref);assert not u.scheme and not u.netloc,(p,ref);dest=(p.parent/unquote(u.path)).resolve() if u.path else p;assert dest.is_relative_to(R) and dest.is_file(),(p,ref);refs+=1
   if u.fragment and dest.suffix=='.html':other=Links();other.feed(dest.read_text(encoding='utf-8'));assert unquote(u.fragment) in other.ids,(p,ref)
 c43=verify_c43();assert c43['status']=='PASS' and c43['native_images_preserved']==68
 paths=[W/n for n in ['SERVICE_LOGS_REVIEW.json','SERVICE_LOGS_REVIEW.md','SERVICE_LOGS_CONTRACT.md','SERVICE_LOGS_GAP16_WORK_PLAN.md','REVIEW-SERVICE-LOGS.html','SERVICE-LOGS-GAP16.html']]+[A/n for n in ['model.js','panel.js','panel.css','NATIVE_VARIANTS.json','MODEL_VALIDATION.json','BROWSER_VALIDATION.json','VISUAL_REVIEW.json','SOURCE_EVIDENCE.json']]
 out=dict(status='PASS',screen='SERVICE-LOGS',task='PB-GAP-16',approval='NOT_REVIEWED',last_decision='C43',active_approved=26,approved_files_unchanged=len(approved),rules=36,data=18,audit=14,states=32,native_images=68,model_tests=41,browser_groups=15,local_references=refs,c43_frozen_native=68,full_manual_parity=False,product_acceptance='60 NOT_RUN',artifacts={p.relative_to(W).as_posix():sha(p) for p in paths});(A/'FINAL_VALIDATION.json').write_text(json.dumps(out,ensure_ascii=False,indent=2)+'\n',encoding='utf-8');return {k:v for k,v in out.items() if k!='artifacts'}
if __name__=='__main__':
 try:print(json.dumps(check(),ensure_ascii=False))
 except Exception as ex:print(type(ex).__name__+':'+str(ex),file=sys.stderr);raise
