"""Supersede incomplete B02 delivery without changing any published byte."""
from pathlib import Path
import json,re,hashlib,shutil
D=Path(__file__).resolve().parents[1];A=D/'drafts/v0.1/assets/pb01-gap07';P=D/'approved/PB01/B02';O=D/'approved/PB01/B03'
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest().upper()
def read(p):return json.loads(p.read_text(encoding='utf-8'))
def save(p,j):p.write_text(json.dumps(j,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
assert not O.exists()
auth=D/'APPROVALS.md';text=auth.read_text(encoding='utf-8');pattern=r'(<!-- APPROVAL_REGISTRY -->\s*```json\s*)(.*?)(```)';reg=json.loads(re.search(pattern,text,re.S)[2])
entry=next(e for e in reg['screens'] if e['id']=='PB01');assert entry['baseline_id']=='PB01-B02'
old={p.relative_to(D).as_posix():sha(p) for p in (D/'approved').rglob('*') if p.is_file()}
save(A/'C37_PACKAGE_COMPLETION_BEFORE.json',{'approved':old,'registry':reg,'reason':'B02 REVIEW.html has two missing evidence href targets; no reviewed design/native changes.'})
shutil.copytree(P,O)
for name in ['MODEL_VALIDATION.json','BROWSER_VALIDATION.json']:shutil.copyfile(P/'evidence'/name,O/'assets/pb01-gap07'/name)
for name in ['FUNCTIONS.json','REVIEW.json','APPROVAL_SCOPE.json']:
 j=read(O/name);j['baseline_id']='PB01-B03'
 if name=='APPROVAL_SCOPE.json':j['packaging_supersedes']='PB01-B02';j['design_scope_changed']=False
 save(O/name,j)
(O/'SPEC.md').write_text((O/'SPEC.md').read_text(encoding='utf-8').replace('PB01-B02 —','PB01-B03 —',1)+'\n\nC37 package completion: B02 retained unchanged; B03 adds two linked evidence files. Same approval, design scope and68 native bytes; no new user approval inferred.\n',encoding='utf-8')
p=O/'REVIEW.html';p.write_text(p.read_text(encoding='utf-8').replace('ĐÃ DUYỆT C37 · PB01-B02.','ĐÃ DUYỆT C37 · PB01-B03. Gói B03 bổ sung hai file báo cáo bị thiếu ở B02; thiết kế/ảnh giữ nguyên.',1),encoding='utf-8')
m=read(O/'BASELINE.json');m.update(baseline_id='PB01-B03',packaging_supersedes='PB01-B02',design_scope_changed=False)
m['artifacts']=[{'path':p.relative_to(O).as_posix(),'sha256':sha(p)} for p in sorted(O.rglob('*')) if p.is_file() and p.name!='BASELINE.json']
# Include the inherited BASELINE.json in the inventory as well.
m['artifacts'].append({'path':'inherited-c12/BASELINE.json','sha256':sha(O/'inherited-c12/BASELINE.json')})
save(O/'BASELINE.json',m)
entry.update(baseline_id='PB01-B03',baseline='approved/PB01/B03/BASELINE.json',manifest_sha256=sha(O/'BASELINE.json'))
reg['history'].append({'id':'APR-027-PACKAGE','decision':'C37-PACKAGE','date':'2026-11-10','screen':'PB01','baseline_ids':['PB01-B03'],
                       'evidence':'Same user C37 approval; agent packaging correction only.',
                       'scope':'B02 preserved. B03 supplies two evidence href targets;59 rules and68 native unchanged. No new design approval.'})
text=text.replace('| PB01 | Mainpage / Numerical | APPROVED | APPROVED | PB01-B02 |','| PB01 | Mainpage / Numerical | APPROVED | APPROVED | PB01-B03 |')
text=text.replace('[PB01-B02](approved/PB01/B02/REVIEW.html) active','[PB01-B03](approved/PB01/B03/REVIEW.html) active (C37; B02 giữ lịch sử gói thiếu hai file báo cáo)')
text=re.sub(pattern,lambda m:m[1]+json.dumps(reg,ensure_ascii=False,indent=2)+'\n'+m[3],text,flags=re.S);auth.write_text(text,encoding='utf-8')
for p,h in old.items():assert sha(D/p)==h,p
for name in ['MAINPAGE_ACTIONS.json']:
 j=read(D/'drafts/v0.1'/name);j['approved_package']='approved/PB01/B03';save(D/'drafts/v0.1'/name,j)
for name in ['REVIEW-MAINPAGE-ACTIONS.html','PB01_GAP07_WORK_PLAN.md']:
 p=D/'drafts/v0.1'/name;p.write_text(p.read_text(encoding='utf-8').replace('../../approved/PB01/B02/REVIEW.html','../../approved/PB01/B03/REVIEW.html').replace('PB01-B02 active','PB01-B03 active'),encoding='utf-8')
tasks=read(D/'MANUAL_GAP_TASKS.json');next(t for t in tasks['tasks'] if t['id']=='PB-GAP-07')['baselines']=['PB01-B03'];save(D/'MANUAL_GAP_TASKS.json',tasks)
save(A/'C37_PACKAGE_COMPLETION.json',{'status':'PASS','active':'PB01-B03','prior_files_preserved':len(old),'design_scope_changed':False,'native_images_preserved':68})
print('C37 package completion: PB01-B03 active; B02 and all older packages preserved.')
