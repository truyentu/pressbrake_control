"""Freeze the explicitly approved GAP07 review. Run once; old packages are read only."""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit, unquote
import copy
import hashlib
import json
import os
import re
import shutil
import sys

R = Path(__file__).resolve().parents[2]
D = R / 'docs'
W = D / 'drafts/v0.1'
A = W / 'assets/pb01-gap07'
O = D / 'approved/PB01/B02'
USER = 'duyệt GAP-07 và tiến hành fix gap tiếp theo'


def sha(p):
    return hashlib.sha256(p.read_bytes()).hexdigest().upper()


def read(p):
    return json.loads(p.read_text(encoding='utf-8-sig'))


def save(p, obj):
    p.parent.mkdir(parents=True, exist_ok=True)
    content = json.dumps(obj, ensure_ascii=False, indent=2) + '\n'
    if p.is_relative_to(O) and p.exists():
        assert p.read_text(encoding='utf-8') == content, 'Candidate drift: '+str(p)
    else:
        p.write_text(content, encoding='utf-8')


def cp(src, dst):
    dst.parent.mkdir(parents=True, exist_ok=True)
    if dst.exists():
        assert sha(src) == sha(dst), 'Retained file drift: '+str(dst)
    else:
        shutil.copyfile(src, dst)
    assert sha(src) == sha(dst)


authority = D / 'APPROVALS.md'
text = authority.read_text(encoding='utf-8')
authority_hash = sha(authority)
pattern = r'(<!-- APPROVAL_REGISTRY -->\s*```json\s*)(.*?)(```)'
reg = json.loads(re.search(pattern, text, re.S)[2])
assert reg['history'][-1]['decision'] == 'C36'
resuming = '--resume' in sys.argv
if O.exists():
    assert resuming and not (O/'BASELINE.json').exists(), 'Do not replay a published freeze'
entry = next(e for e in reg['screens'] if e['id'] == 'PB01')
assert entry['baseline_id'] == 'PB01-B01'
review = read(W / 'MAINPAGE_ACTIONS.json')
s = review['screens'][0]
assert review['approval_state'] == 'NOT_REVIEWED' and review['state'] == 'REVIEW_READY'
assert len(s['variants']) == 68 and len(s['functions']) == 59
assert review['counts'] == dict(INHERITED=22, INHERITED_FROM_DEPENDENCY=1, CHANGED=26, NEW=10)
old = read(D / entry['baseline'])
by_old = {f['id']: f for f in old['functions']}
for f in s['functions']:
    if f['delta'] == 'INHERITED':
        assert f['rule'] == by_old[f['id']]['target_rule']
ms01 = next(f for f in read(D/'approved/PB12/B01/FUNCTIONS.json')['functions'] if f['id']=='MS01')
assert next(f for f in s['functions'] if f['id']=='A47')['rule'] == ms01['target_rule']
for v in s['variants']:
    for p, h in [('preview','preview_sha256'),('source_image','source_image_sha256')]:
        assert sha(D / v[p]).lower() == v[h].lower()
for src in review['sources']:
    assert sha(D / src['path']).lower() == src['sha256'].lower()
for name, h in read(A/'BROWSER_VALIDATION.json')['renderer_hashes'].items():
    assert sha(A/name).lower() == h.lower()
assert read(A/'MODEL_VALIDATION.json')['status'] == 'PASS'
assert read(A/'BROWSER_VALIDATION.json')['review_checked'] is True
if resuming:
    pinned=read(A/'C37_BEFORE.json')
    assert pinned['registry']==reg and pinned['review_sha256']==sha(W/'MAINPAGE_ACTIONS.json')
    before=pinned['approved']
else:
    before = {p.relative_to(D).as_posix():sha(p) for p in (D/'approved').rglob('*') if p.is_file()}
    save(A/'C37_BEFORE.json', {'approved':before, 'registry':reg, 'review_sha256':sha(W/'MAINPAGE_ACTIONS.json')})
for src, name in [(authority,'C37_BEFORE_APPROVALS.md'),(W/'MAINPAGE_ACTIONS.json','C37_REVIEWED_DOSSIER.json'),(W/'REVIEW-MAINPAGE-ACTIONS.html','C37_REVIEWED_HTML.html'),(D/'MANUAL_GAP_TASKS.json','C37_BEFORE_TASKS.json')]:
    cp(src,A/name)

functions = []
for f in s['functions']:
    if f['delta'] == 'INHERITED':
        functions.append(copy.deepcopy(by_old[f['id']]))
    else:
        n = copy.deepcopy(f)
        n.update(target_rule=f['rule'], decision='APPROVED_TARGET_C37',
                 implementation_gate='DESIGN_ONLY_DEPENDENCIES_REMAIN',
                 approval_state='APPROVED', approval_decision='C37',
                 prototype_current_behavior_is_approved=False)
        if f.get('decision','').startswith('OPEN'):
            n.update(decision=f['decision'], implementation_gate='HOLD_UNRESOLVED_PART',
                     target_design_approved=True, source_gap_retained=True)
        if f['delta']=='INHERITED_FROM_DEPENDENCY':
            n.update(decision='APPROVED_DEPENDENCY_C28', inherited_decision='C28/MS01')
        functions.append(n)
ids = [f['id'] for f in functions]
save(O/'FUNCTIONS.json', {'screen_id':'PB01','baseline_id':'PB01-B02','functions':functions,
                        'approved_function_ids':ids,'unreviewed_function_ids':[]})
for item in old['artifacts']:
    cp(D/'approved/PB01/B01'/item['path'], O/'inherited-c12'/item['path'])
cp(D/'approved/PB01/B01/BASELINE.json',O/'inherited-c12/BASELINE.json')
for v in s['variants']:
    cp(D/v['preview'], O/'assets/pb01-gap07'/Path(v['preview']).name)
for name in ['model.js','panel.js','panel.css']:
    cp(A/name,O/'assets/pb01-gap07'/name)
for name in ['MODEL_VALIDATION.json','BROWSER_VALIDATION.json','FINAL_VALIDATION.json','VISUAL_REVIEW.json','SOURCE_PROVENANCE.json']:
    cp(A/name,O/'evidence'/name)
cp(W/'MAINPAGE_ACTIONS.json',O/'provenance/REVIEWED_DOSSIER.json')
cp(W/'REVIEW-MAINPAGE-ACTIONS.html',O/'provenance/REVIEWED_HTML.html')
cp(W/'PB01_GAP07_WORK_PLAN.md',O/'provenance/PB01_GAP07_WORK_PLAN.md')
variants = [{**v,'preview':'assets/pb01-gap07/'+Path(v['preview']).name} for v in s['variants']]
frozen = copy.deepcopy(review)
frozen.update(approval_state='APPROVED',approval_decision='C37',baseline_id='PB01-B02')
frozen['screens'][0]['variants'] = variants
frozen['screens'][0]['prototype'] = 'prototype.html'
save(O/'REVIEW.json',frozen)
save(O/'DATA_SOURCES.json',{'status':'APPROVED_DESIGN_C37','data':s['data'],'hardware_mapping_verified':False})
save(O/'NAVIGATION.json',{'navigation':s['navigation'],'destination_layouts_approved':False})
save(O/'MANUAL_AUDIT.json',review['manual_audit'])
save(O/'UI_VARIANTS.json',{'variants':variants,'native_bytes_preserved':True})
scope = {'decision':'C37','record':'APR-027','user_statement':USER,'baseline_id':'PB01-B02',
         'supersedes':'PB01-B01','reviewed_dossier_sha256':sha(W/'MAINPAGE_ACTIONS.json'),
         'reviewed_html_sha256':sha(W/'REVIEW-MAINPAGE-ACTIONS.html'),
         'changed_function_ids':[f['id'] for f in s['functions'] if f['delta']=='CHANGED'],
         'new_function_ids':[f['id'] for f in s['functions'] if f['delta']=='NEW'],
         'inherited_function_ids':[f['id'] for f in s['functions'] if f['delta']=='INHERITED'],
         'inherited_dependency_ids':['A47/MS01/C28'],'native_images':68,
         'scope':'Presented GAP07 Numerical/shared input/Copy design delta. C12 inherited rules and C28 MS01 unchanged; destination layouts, OEM conflicts and technical gates retain their separate scope.',
         'implementation_verified':False,'hardware_authorized':False,'full_manual_parity':False,
         'product_acceptance':'60 NOT_RUN'}
save(O/'APPROVAL_SCOPE.json',scope)


def relocate_html(src, dst, mappings):
    body = src.read_text(encoding='utf-8')
    # Relocate HTML attributes only, leaving the renderer's dynamic asset strings intact.
    body, sep, scripts = body.partition('<script')
    def replace(m):
        ref = m[3]
        u = urlsplit(ref)
        assert not u.scheme and not u.netloc, ref
        if not u.path:
            return m[0]
        target = (src.parent / unquote(u.path)).resolve()
        assert target.is_relative_to(R) and target.is_file(), ref
        if ref.startswith('assets/pb01-gap07/'):
            dest = O / ref
        else:
            dest = mappings.get(target,target)
        rel = os.path.relpath(dest,dst.parent).replace('\\','/')
        if u.query: rel += '?'+u.query
        if u.fragment: rel += '#'+u.fragment
        return m[1]+m[2]+rel+m[2]
    body = re.sub(r'((?:src|href)=)([\"\x27])(.*?)(?:\2)',replace,body)
    return body + sep + scripts


maps={(W/'REVIEW-MAINPAGE-ACTIONS.html').resolve():O/'REVIEW.html',
      (W/'NUMERICAL-GAP07.html').resolve():O/'prototype.html',
      (W/'MAINPAGE_ACTIONS.json').resolve():O/'REVIEW.json',
      (D/'approved/PB01/B01/layout.png').resolve():O/'inherited-c12/layout.png'}
body=relocate_html(W/'REVIEW-MAINPAGE-ACTIONS.html',O/'REVIEW.html',maps)
body=body.replace('<main>','<main><div class="box"><strong>ĐÃ DUYỆT C37 · PB01-B02.</strong> Chốt đúng GAP07 đã trình. Nhãn draft/proposal trong bằng chứng giữ lịch sử. <a href="SPEC.md">SPEC</a> · <a href="APPROVAL_SCOPE.json">Scope</a></div>',1)
(O/'REVIEW.html').write_text(body,encoding='utf-8')
(O/'prototype.html').write_text(relocate_html(W/'NUMERICAL-GAP07.html',O/'prototype.html',maps),encoding='utf-8')
spec = '# PB01-B02 — GAP07 đã duyệt C37\n\nUser: “'+USER+'”.\n\n59 rule:22 C12 kế thừa nguyên target_rule,1 MS01/C28 kế thừa,26 thay đổi và10 mới;18 nhóm dữ liệu,24 audit,34 tình huống và68 native giữ nguyên byte.\n\n[So ảnh](REVIEW.html) · [Scope](APPROVAL_SCOPE.json) · [Functions](FUNCTIONS.json).\n\nChốt Numerical controls/shared numeric input/Copy đúng bản đã trình. Không duyệt prototype as-is hoặc layout trang đích. Nguồn Semi PDF12/PDF32 vẫn xung đột; Up/gauge/F/More và các capability chưa có mapping vẫn giữ gate. Bounds/precision/default Copy là target design, không là travel limits máy thật.\n\n'
spec += '\n'.join('### '+f['id']+' · '+f.get('label','')+'\n\n'+f['target_rule']+'\n' for f in functions)
spec += '\n## Giới hạn và phụ thuộc\n\n'+'\n'.join('- '+x for x in s['open_items'])+'\n\nFull manual parity=false;60 product acceptance NOT_RUN. Engine/auth/storage/router/HMI/controller/motion/hardware chưa triển khai hoặc xác minh.\n'
(O/'SPEC.md').write_text(spec,encoding='utf-8')
sources = {x['path'] for x in old['sources']} | {x['path'] for x in review['sources']} | {'approved/PB01/B01/BASELINE.json','approved/PB12/B01/BASELINE.json'}
for p in read(A/'SOURCE_PROVENANCE.json')['source_images']:
    sources.add(p)
manifest={'baseline_id':'PB01-B02','screen_id':'PB01','date':'2026-11-10','supersedes':'PB01-B01',
          'approval':{'layout':'APPROVED','function_map':'APPROVED','logical_data':'APPROVED','decision':'C37','evidence':USER,
                      'scope':scope['scope'],'destination_screen_layouts_approved':False,'prototype_as_is_approved':False},
          'functions':functions,'approved_function_ids':ids,'unreviewed_function_ids':[],
          'function_inventory':ids,'design_review_complete':True,'implementation_verified':False,
          'hardware_authorized':False,'full_manual_parity':False,'product_acceptance':'60 NOT_RUN',
          'open_dependencies':s['open_items'],'sources':[{'path':p,'sha256':sha(D/p)} for p in sorted(sources)],
          'artifacts':[{'path':p.relative_to(O).as_posix(),'sha256':sha(p)} for p in sorted(O.rglob('*')) if p.is_file()]}
save(O/'BASELINE.json',manifest)
oldrow='| '+' | '.join([entry['id'],entry['name'],entry['layout'],entry['functions'],entry['baseline_id']])+' |'
entry.update(baseline_id='PB01-B02',baseline='approved/PB01/B02/BASELINE.json',manifest_sha256=sha(O/'BASELINE.json'),
             approved_function_ids=ids,unreviewed_function_ids=[],design_review_complete=True,full_manual_parity=False,
             open_items=[f['id'] for f in functions if f['decision'].startswith('OPEN')],scope=scope['scope'])
newrow=oldrow.replace('PB01-B01','PB01-B02')
assert oldrow in text
text=text.replace(oldrow,newrow,1)
reg['history'].append({'id':'APR-027','decision':'C37','date':'2026-11-10','screen':'PB01','baseline_ids':['PB01-B02'],
                       'evidence':USER,'scope':scope['scope']+' User authorizes next GAP10 design work.'})
reg['draft_reviews']=[x for x in reg['draft_reviews'] if x['task']!='PB-GAP-07']
start=text.index('## PB01 — GAP07 đang bổ sung trong draft')
end=text.index('## PB03 / PB04',start)
text=text[:start]+'## PB01 — GAP07 đã duyệt C37\n\n- User: “'+USER+'”. [PB01-B02](approved/PB01/B02/REVIEW.html) active;59rule/18data/24audit/34states/68native giữ byte.22C12 inherited vàMS01/C28 giữ nguyên;26changed/10new chốt đúng bản trình.\n- Source conflict Semi vàgate Up/gauge/F/More/engine/auth/storage/router/hardware giữ nguyên. Full manual parity=false;60product acceptance NOT_RUN.\n- Task07 DONE thiết kế. User giao tiếp GAP10 PB12; các baseline cũ bất biến.\n\n'+text[end:]
text=re.sub(pattern,lambda m:m[1]+json.dumps(reg,ensure_ascii=False,indent=2)+'\n'+m[3],text,flags=re.S)
assert sha(authority)==authority_hash
for p,h in before.items():assert sha(D/p)==h,p
authority.write_text(text,encoding='utf-8')
review.update(approval_state='APPROVED',approval_decision='C37',approved_package='approved/PB01/B02')
save(W/'MAINPAGE_ACTIONS.json',review)
for name in ['PB01_GAP07_WORK_PLAN.md']:
    p=W/name
    p.write_text('> **GAP07 đã duyệt C37 / PB01-B02.** [Baseline active](../../approved/PB01/B02/REVIEW.html). Nội dung authoring dưới giữ lịch sử.\n\n'+p.read_text(encoding='utf-8'),encoding='utf-8')
p=W/'REVIEW-MAINPAGE-ACTIONS.html'
p.write_text(p.read_text(encoding='utf-8').replace('<main>','<main><div class="box"><strong>GAP07 đã duyệt C37.</strong> <a href="../../approved/PB01/B02/REVIEW.html">PB01-B02 active</a>. Bản trình bên dưới giữ lịch sử.</div>',1),encoding='utf-8')
tasks=read(D/'MANUAL_GAP_TASKS.json')
next(t for t in tasks['tasks'] if t['id']=='PB-GAP-07').update(status='DONE',approval='C37',baselines=['PB01-B02'],approved_date='2026-11-10')
next(t for t in tasks['tasks'] if t['id']=='PB-GAP-10').update(status='IN_PROGRESS',started_date='2026-11-10',authorization=USER)
tasks.update(next_task='PB-GAP-10',next_task_note='User authorized GAP10 after approving GAP07 C37; design draft only.')
save(D/'MANUAL_GAP_TASKS.json',tasks)
save(A/'C37_FREEZE_VALIDATION.json',{'status':'PASS','old_approved_files_unchanged':len(before),'native_images_preserved':68,
                                   'baseline':'PB01-B02','decision':'C37','implementation_verified':False})
print('C37 frozen PB01-B02;68 native bytes preserved;'+str(len(before))+' old approved files unchanged.')
