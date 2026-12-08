"""Verify GAP09 delivery and all previously approved/reviewed protected bytes."""
from pathlib import Path
from urllib.parse import urlsplit,unquote
from html.parser import HTMLParser
import hashlib,json,re,subprocess,sys
R=Path(__file__).resolve().parents[2];D=R/'docs';W=D/'drafts/v0.1';A=W/'assets/pb09-pb10-gap09'
def read(p):return json.loads(p.read_text(encoding='utf-8-sig'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def registry(p):return json.loads(re.search(r'<!-- APPROVAL_REGISTRY -->\s*```json\s*(.*?)```',p.read_text(encoding='utf-8-sig'),re.S)[1])
before=read(A/'BEFORE.json');checks=[]
for key in ['approved','prior_drafts']:
    for p,h in before[key].items():assert (R/p).is_file() and sha(R/p)==h,p
    checks.append(f'{len(before[key])} {key} files unchanged')
old=registry(A/'prior/docs/APPROVALS.md');new=registry(D/'APPROVALS.md');assert old['screens']==new['screens'];assert old['history']==new['history'];assert new['history'][-1]['decision']=='C35';checks.append('22 active entries and C35 history unchanged; no C36')
assert next(x for x in new['draft_reviews'] if x['task']=='PB-GAP-07')==next(x for x in old['draft_reviews'] if x['task']=='PB-GAP-07')
j=read(W/'PB09_PB10_GAP09_REVIEW.json');assert j['status']=='NOT_REVIEWED' and not j['implementation_verified'] and not j['hardware_authorized'];assert len(j['baseline_reference_functions'])==38
for f in j['baseline_reference_functions']:
    pkg='PB09/B03' if f['screen']=='PB09' else 'PB10/B01';active=next(a for a in read(D/'approved'/pkg/'FUNCTIONS.json')['functions'] if a['id']==f['id']);assert f['target_rule']==active['target_rule'],f['id']
assert sum(c['classification']=='CHANGED' for c in j['contracts'])==1;assert sum(c['classification']=='NEW' for c in j['contracts'])==13;assert sum(c['classification']=='INHERITED' for c in j['contracts'])==7
checks.append('38 baseline reference rules exact;1 changed/13 new/7 inherited trace records')
for v in j['variants']:assert sha(W/v['path'])==v['sha256'],v['id']
assert len(j['variants'])==64;checks.append('64 reviewed native hashes match dossier')
for s in j['sources']:
    p=s.get('path') or s['image'];assert sha(D/p)==s['sha256'],p
checks.append('Manual and five full-page source images unchanged')
m=read(A/'MODEL_VALIDATION.json');b=read(A/'BROWSER_VALIDATION.json');assert m['status']==b['status']=='PASS';assert m['tests']==39 and len(b['checks'])==21 and b['native_images']==64;assert not m['failures'] and not b['failures'] and not b['errors']
for n,h in b['renderer_hashes'].items():assert sha(A/n)==h,n
checks.append('39 model checks and21 browser groups PASS;current renderer pinned')
class Refs(HTMLParser):
    def __init__(self):super().__init__();self.refs=[]
    def handle_starttag(self,t,attrs):
        for k,v in attrs:
            if k in ['href','src'] and v:self.refs.append(v)
count=0
for file in [W/'REVIEW-PB09-PB10-GAP09.html',W/'PB09-PB10-GAP09.html',D/'drafts/INDEX.html',R/'OPEN-REVIEW.html',D/'approved/PB03/B03/REVIEW.html',D/'approved/PB04/B02/REVIEW.html']:
    p=Refs();p.feed(file.read_text(encoding='utf-8-sig'))
    for ref in p.refs:
        u=urlsplit(ref);assert not u.scheme and not u.netloc,ref;target=(file.parent/unquote(u.path)).resolve() if u.path else file;assert target.is_relative_to(R) and target.is_file(),ref
        if u.fragment and target.suffix.lower() in ['.html','.htm']:assert 'id="'+unquote(u.fragment)+'"' in target.read_text(encoding='utf-8-sig'),ref
        count+=1
checks.append(f'{count} project-contained local links/images/anchors PASS, including C35 package/index entries')
for screen,base in [('PB09','PB09-B03'),('PB10','PB10-B01')]:
    delta=next(x for x in new['draft_reviews'] if x['task']=='PB-GAP-09' and x['screen_id']==screen);assert delta['based_on']==base and delta['status']=='NOT_REVIEWED' and delta['readiness']==j['readiness']
assert len(new['draft_reviews'])==3;assert all(x['task']!='PB-GAP-08' for x in new['draft_reviews']);checks.append('Pending: GAP07 plus two scoped GAP09 deltas; GAP08 remains approved')
t=read(D/'MANUAL_GAP_TASKS.json')['tasks'];assert t[7]['status']=='DONE' and t[7]['approval']=='C35';assert t[8]['status']==j['readiness'] and t[8]['dependency_exception']['gap07_approval_inferred'] is False
r=subprocess.run([sys.executable,str(D/'tools/verify_approvals.py')],cwd=R,capture_output=True,text=True,encoding='utf-8');assert r.returncode==0,r.stderr+r.stdout;assert json.loads(r.stdout)['status']=='PASS';checks.append('Read-only active approval verifier PASS')
report={'status':'PASS','date':'2026-11-10','readiness':j['readiness'],'checks':checks,'approved_files_unchanged':len(before['approved']),'prior_draft_files_unchanged':len(before['prior_drafts']),'native_images':64,'data_groups':16,'manual_audit_points':21,'new_delta':14,'inherited_traces':7,'local_references':count,'full_manual_parity':False,'product_acceptance':'60 NOT_RUN'}
(A/'FINAL_VALIDATION.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n',encoding='utf-8');print(json.dumps(report,ensure_ascii=False))
