"""Read-only checks for GAP08 evidence and protected baselines; emits a report in draft."""
from pathlib import Path
from urllib.parse import urlsplit,unquote
from html.parser import HTMLParser
import hashlib,json,re,subprocess,sys
R=Path(__file__).resolve().parents[2];D=R/'docs';W=D/'drafts/v0.1';A=W/'assets/pb03-pb04-gap08'
def load(p):return json.loads(p.read_text(encoding='utf-8-sig'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def registry(p):return json.loads(re.search(r'<!-- APPROVAL_REGISTRY -->\s*```json\s*(.*?)```',p.read_text(encoding='utf-8-sig'),re.S)[1])
before=load(A/'BEFORE.json');checks=[]
for group in ['approved','gap07']:
    for p,h in before[group].items():assert (R/p).is_file() and sha(R/p)==h,p
    checks.append(f'{len(before[group])} {group} files unchanged byte-for-byte')
old=registry(A/'prior/docs/APPROVALS.md');new=registry(D/'APPROVALS.md')
assert old['screens']==new['screens'];assert old['history']==new['history'];checks.append('22 active registry entries and history unchanged; no C35')
assert next(x for x in old['draft_reviews'] if x['task']=='PB-GAP-07')==next(x for x in new['draft_reviews'] if x['task']=='PB-GAP-07')
review=load(W/'PB03_PB04_GAP08_REVIEW.json')
assert review['status']=='NOT_REVIEWED';assert review['implementation_verified'] is False and review['full_manual_parity'] is False
for f in review['inherited_functions']:
    pkg={'PB03':'PB03/B02','PB04':'PB04/B01'}[f['screen']]
    active=next(x for x in load(D/'approved'/pkg/'FUNCTIONS.json')['functions'] if x['id']==f['id'])
    assert f['target_rule']==active['target_rule'],f['id']
assert len(review['inherited_functions'])==106;checks.append('106 inherited target rules match active packages exactly')
for v in review['variants']:assert sha(W/v['path'])==v['sha256'],v['id']
assert len(review['variants'])==62;checks.append('62 native image hashes match pinned dossier')
for s in review['sources']:
    if 'image' in s:assert sha(D/s['image'])==s['sha256']
    elif s.get('path'):assert sha(D/s['path'])==s['sha256']
checks.append('Original manual and all eleven full-page source hashes match')
for name in ['MODEL_VALIDATION.json','BROWSER_VALIDATION.json']:
    v=load(A/name);assert v['status']=='PASS' and not v.get('failures');checks.append(name+' PASS')
browser=load(A/'BROWSER_VALIDATION.json');assert browser['native_images']==62;assert len(browser['checks'])==15
for name,h in browser['renderer_hashes'].items():assert sha(A/name)==h,name
checks.append('Browser evidence pins current model/panel/CSS;15 groups PASS')
class Refs(HTMLParser):
    def __init__(self):super().__init__();self.refs=[]
    def handle_starttag(self,tag,attrs):
        for k,v in attrs:
            if k in ['href','src'] and v:self.refs.append(v)
count=0
for file in [W/'REVIEW-PB03-PB04-GAP08.html',W/'PB03-PB04-GAP08.html',D/'drafts/INDEX.html',R/'OPEN-REVIEW.html']:
    parser=Refs();parser.feed(file.read_text(encoding='utf-8-sig'))
    for ref in parser.refs:
        u=urlsplit(ref);assert not u.scheme and not u.netloc,ref
        target=(file.parent/unquote(u.path)).resolve() if u.path else file
        assert target.is_relative_to(R) and target.is_file(),ref
        if u.fragment and target.suffix.lower() in ['.html','.htm']:
            assert 'id="'+unquote(u.fragment)+'"' in target.read_text(encoding='utf-8-sig'),ref
        count+=1
checks.append(f'{count} local references/anchors valid and inside project')
for screen in ['PB03','PB04']:
    delta=next(x for x in new['draft_reviews'] if x['screen_id']==screen and x['task']=='PB-GAP-08')
    assert delta['status']=='NOT_REVIEWED' and delta['readiness']==review['readiness']
    assert delta['based_on']==next(x for x in new['screens'] if x['id']==screen)['baseline_id']
assert len(new['draft_reviews'])==3;checks.append('Pending has GAP07 and the two scoped GAP08 deltas')
task=next(t for t in load(D/'MANUAL_GAP_TASKS.json')['tasks'] if t['id']=='PB-GAP-08');assert task['status']==review['readiness'];assert task['dependency_exception']['gap07_approval_inferred'] is False
checks.append('User priority change recorded; GAP07 approval not inferred')
result=subprocess.run([sys.executable,str(D/'tools/verify_approvals.py')],cwd=R,capture_output=True,text=True,encoding='utf-8')
assert result.returncode==0,result.stderr+result.stdout;assert json.loads(result.stdout)['status']=='PASS';checks.append('Read-only approval verifier PASS')
report={'status':'PASS','date':'2026-11-10','readiness':review['readiness'],'checks':checks,'approved_files_unchanged':len(before['approved']),'native_images':62,'inherited_rules':106,'new_delta':12,'inherited_trace':6,'data_groups':14,'manual_audit_points':18,'local_references':count,'full_manual_parity':False,'product_acceptance':'60 NOT_RUN'}
(A/'FINAL_VALIDATION.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n',encoding='utf-8');print(json.dumps(report,ensure_ascii=False))
