"""Freeze the exact user-approved GAP09 dossier once; never edit old packages."""
from pathlib import Path
import copy
import hashlib
import json
import re
import shutil
from html.parser import HTMLParser
from urllib.parse import unquote, urlsplit

R = Path(__file__).resolve().parents[2]
D = R / 'docs'
W = D / 'drafts/v0.1'
A = W / 'assets/pb09-pb10-gap09'
USER = 'ok,duyệt GAP-09 — PB09/PB10,next gap còn lại là những gap nào'
TARGETS = [('PB09', 'B03', 'B04', 28), ('PB10', 'B01', 'B02', 29)]


def read(p):
    return json.loads(p.read_text(encoding='utf-8-sig'))


def sha(p):
    return hashlib.sha256(p.read_bytes()).hexdigest().upper()


def save(p, value):
    p.parent.mkdir(parents=True, exist_ok=True)
    p.write_text(json.dumps(value, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')


def cp(src, dst):
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(src, dst)
    assert sha(src) == sha(dst), dst


def registry_match(text):
    return re.search(r'(<!-- APPROVAL_REGISTRY -->\s*```json\s*)(.*?)(```)', text, re.S)


class LocalReferences(HTMLParser):
    def __init__(self):
        super().__init__()
        self.refs = []

    def handle_starttag(self, tag, attrs):
        self.refs.extend(v for k, v in attrs if k in ['src', 'href'] and v)


authority = D / 'APPROVALS.md'
text = authority.read_text(encoding='utf-8')
registry_hash = sha(authority)
reg = json.loads(registry_match(text)[2])
assert reg['history'][-1]['decision'] == 'C35'
assert not any(x['decision'] == 'C36' for x in reg['history'])
review = read(W / 'PB09_PB10_GAP09_REVIEW.json')
assert review['readiness'] == 'REVIEW_READY' and review['status'] == 'NOT_REVIEWED'
assert read(A / 'FINAL_VALIDATION.json')['status'] == 'PASS'
before = read(A / 'BEFORE.json')
for group in ['approved', 'prior_drafts']:
    for p, h in before[group].items():
        assert sha(R / p).lower() == h.lower(), p
for v in review['variants']:
    assert sha(W / v['path']).lower() == v['sha256'].lower(), v['id']
for name, h in read(A / 'BROWSER_VALIDATION.json')['renderer_hashes'].items():
    assert sha(A / name).lower() == h.lower(), name
for s in review['sources']:
    assert sha(D / (s.get('path') or s['image'])).lower() == s['sha256'].lower()
assert len(review['variants']) == 64
assert len(review['baseline_reference_functions']) == 38
assert len([c for c in review['contracts'] if c['classification'] == 'NEW']) == 13
assert [c['id'] for c in review['contracts'] if c['classification'] == 'CHANGED'] == ['MF16']
for screen, old, new, count in TARGETS:
    assert not (D / 'approved' / screen / new).exists(), 'Do not replay a partially completed freeze'
    assert next(e for e in reg['screens'] if e['id'] == screen)['baseline_id'] == screen + '-' + old

cp(authority, A / 'C36_BEFORE_APPROVALS.md')
cp(W / 'PB09_PB10_GAP09_REVIEW.json', A / 'C36_REVIEWED_DOSSIER.json')
cp(W / 'REVIEW-PB09-PB10-GAP09.html', A / 'C36_REVIEWED_HTML.html')
cp(D / 'MANUAL_GAP_TASKS.json', A / 'C36_BEFORE_TASKS.json')

for screen, old, new, count in TARGETS:
    prior = D / 'approved' / screen / old
    out = D / 'approved' / screen / new
    out.mkdir(parents=True)
    baseline = read(prior / 'BASELINE.json')
    functions = copy.deepcopy(baseline['functions'])
    delta = [c for c in review['contracts'] if c['classification'] in ['NEW', 'CHANGED'] and screen in c['screen'].split('/')]
    for c in delta:
        f = {'id': c['id'], 'title': c['label'], 'decision': 'APPROVED_GAP09_C36',
             'approval_decision': 'C36', 'target_rule': c['rule'], 'source': c['evidence'],
             'inherits': c['inherits'], 'reviewed_contract': {**c, 'status': 'APPROVED', 'approval_decision': 'C36'},
             'implementation_gate': 'DESIGN_SIM_ONLY_ENGINEERING_DEPENDENCIES_REMAIN',
             'prototype_current_behavior_is_approved': False, 'implementation_verified': False}
        if c['classification'] == 'CHANGED':
            index = next(i for i, x in enumerate(functions) if x['id'] == c['id'])
            assert functions[index]['target_rule'] == c['prior_target_rule']
            f.update(element=functions[index].get('element'), source_pages=functions[index].get('source_pages'),
                     prior_target_rule=functions[index]['target_rule'], supersedes_decision=functions[index]['decision'],
                     source_does_not_confirm='Exact OEM Manual popup list remains unverified; C36 approves the presented target proposal.',
                     open_dependencies=['Real router, caller/revision, request lifecycle and hardware bindings remain unimplemented; OEM popup source is still missing.'])
            functions[index] = f
        else:
            functions.append(f)
    assert len(functions) == count and len({f['id'] for f in functions}) == count
    for f in baseline['functions']:
        if f['id'] != 'MF16':
            assert f == next(x for x in functions if x['id'] == f['id'])
    ids = [f['id'] for f in functions]
    save(out / 'FUNCTIONS.json', {'screen_id': screen, 'baseline_id': screen + '-' + new,
         'functions': functions, 'approved_function_ids': ids, 'unreviewed_function_ids': []})
    cp(prior / 'BASELINE.json', out / 'inherited/BASELINE.json')
    inherited_images = []
    for artifact in baseline['artifacts']:
        p = artifact['path']
        target = ('inherited-ui/' if p.lower().endswith('.png') else 'inherited/') + p
        cp(prior / p, out / target)
        if p.lower().endswith('.png'):
            inherited_images.append({'source': p, 'path': target, 'sha256': artifact['sha256']})
    save(out / 'INHERITED_UI.json', {'from': baseline['baseline_id'], 'images': inherited_images,
         'note': 'Exact prior UI evidence; only GAP09 presented delta supersedes the relevant scope.'})
    variants = []
    for v in review['variants']:
        p = 'ui/gap09/' + Path(v['path']).name
        cp(W / v['path'], out / p)
        variants.append({**v, 'path': p})
    for name in ['model.js', 'panel.js', 'panel.css']:
        cp(A / name, out / 'assets/pb09-pb10-gap09' / name)
    for name in ['MODEL_VALIDATION.json', 'BROWSER_VALIDATION.json', 'FINAL_VALIDATION.json', 'VISUAL_REVIEW.md', 'SOURCE_EVIDENCE.json']:
        cp(A / name, out / 'evidence' / name)
    cp(W / 'PB09_PB10_GAP09_REVIEW.json', out / 'provenance/REVIEWED_DOSSIER.json')
    cp(W / 'REVIEW-PB09-PB10-GAP09.html', out / 'provenance/REVIEWED_HTML.html')
    cp(W / 'PB09_PB10_GAP09_MANUAL_AUDIT.json', out / 'provenance/REVIEWED_MANUAL_AUDIT.json')
    approved_review = copy.deepcopy(review)
    approved_review.update(status='APPROVED', approval_decision='C36', screen_id=screen,
                          baseline_id=screen + '-' + new, variants=variants, prototype='prototype.html',
                          scope='Only presented GAP09 ' + screen + ' delta; shared context does not approve destination layouts.')
    for c in approved_review['contracts']:
        if c['classification'] in ['NEW', 'CHANGED']:
            c.update(status='APPROVED', approval_decision='C36')
    save(out / 'REVIEW.json', approved_review)
    save(out / 'UI_VARIANTS.json', {'variants': variants, 'native_bytes_preserved': True})
    save(out / 'DATA_SOURCES.json', {'status': 'APPROVED_DESIGN_C36', 'data': review['data'],
         'scope': 'Shared logical meanings for GAP09 Manual/Status only; sources, thresholds and stream are SIM fixtures. Prior logical data remains inherited; real hardware mapping unverified.'})
    save(out / 'MANUAL_AUDIT.json', {'items': review['manual_audit'], 'open_items': review['open_items'], 'full_manual_parity': False})
    scope = {'decision': 'C36', 'record': 'APR-026', 'user_statement': USER, 'screen_id': screen,
             'baseline_id': screen + '-' + new, 'supersedes': baseline['baseline_id'],
             'changed_function_ids': [c['id'] for c in delta if c['classification'] == 'CHANGED'],
             'new_function_ids': [c['id'] for c in delta if c['classification'] == 'NEW'],
             'inherited_function_ids': [f['id'] for f in baseline['functions'] if f['id'] != 'MF16'],
             'reviewed_dossier_sha256': sha(W / 'PB09_PB10_GAP09_REVIEW.json'),
             'reviewed_html_sha256': sha(W / 'REVIEW-PB09-PB10-GAP09.html'),
             'native_images': 64, 'shared_changed_contracts': 1, 'shared_new_contracts': 13,
             'inherited_traces_not_reapproved': 7,
             'scope': 'Only presented GAP09 ' + screen + ' design delta. MF16 target popup is approved; OEM list remains unknown. MF17, capability, Trace and hardware gates remain. No GAP07/PB01 or NAV-MENU approval cascade.',
             'implementation_verified': False, 'hardware_authorized': False, 'full_manual_parity': False,
             'product_acceptance': '60 NOT_RUN'}
    save(out / 'APPROVAL_SCOPE.json', scope)

    html = (W / 'REVIEW-PB09-PB10-GAP09.html').read_text(encoding='utf-8')
    html = html.replace('assets/pb09-pb10-gap09/', 'ui/gap09/')
    html = html.replace('../../approved/', '../../../approved/').replace('../../ui-reference/', '../../../ui-reference/')
    html = html.replace('../../APPROVALS.md', '../../../APPROVALS.md').replace('../INDEX.html', '../../../drafts/INDEX.html')
    html = html.replace('PB09_PB10_GAP09_REVIEW.json', 'REVIEW.json').replace('PB09_PB10_GAP09_MANUAL_AUDIT.json', 'MANUAL_AUDIT.json').replace('PB09-PB10-GAP09.html', 'prototype.html')
    # Use inherited package-local native images where they belong to this screen.
    html = html.replace('../../../approved/' + screen + '/' + old + '/', 'inherited-ui/')
    html = html.replace('<main>', '<main><div class="box"><strong>ĐÃ DUYỆT C36 · ' + screen + '-' + new + '</strong><p>Chốt đúng delta GAP09 đã trình. Nhãn draft/proposal trong ảnh và nội dung dưới giữ làm bằng chứng trước duyệt. MF16 đích đã duyệt, nguồn OEM vẫn thiếu; MF17/capability/Trace giữ gate. GAP07 vẫn chưa duyệt. <a href="APPROVAL_SCOPE.json">Scope</a> · <a href="SPEC.md">SPEC</a></p></div>', 1)
    (out / 'REVIEW.html').write_text(html, encoding='utf-8')
    proto = (W / 'PB09-PB10-GAP09.html').read_text(encoding='utf-8').replace('REVIEW-PB09-PB10-GAP09.html', 'REVIEW.html')
    (out / 'prototype.html').write_text(proto, encoding='utf-8')
    contract = (W / 'MACHINE_FEEDBACK_CONTRACT.md').read_text(encoding='utf-8')
    contract = contract.replace('REVIEW-PB09-PB10-GAP09.html', 'REVIEW.html').replace('PB09-PB10-GAP09.html', 'prototype.html').replace('PB09_PB10_GAP09_REVIEW.json', 'REVIEW.json')
    (out / 'MACHINE_FEEDBACK_CONTRACT.md').write_text('> **Đã duyệt C36 — ' + screen + ' scoped delta.** Câu chữ authoring dưới đây giữ lịch sử. Scope hiện hành: [SPEC](SPEC.md), [quyết định](APPROVAL_SCOPE.json).\n\n' + contract, encoding='utf-8')
    spec = f'# {screen}-{new} — GAP09 đã duyệt C36\n\nUser: “{USER}”.\n\nKế thừa {baseline["baseline_id"]}; chỉ MF16 đổi target_rule theo proposal đã trình, 37 rule khác trong cặp PB09/PB10 giữ nguyên. Thêm {len([c for c in delta if c["classification"] == "NEW"])} rule mới cho {screen}; tổng {count} function. Hồ sơ chung: 1 changed, 13 new, 7 inherited traces, 16 data, 21 audit, 29 scenario, 64 native giữ nguyên byte.\n\n[So ảnh](REVIEW.html) · [Scope](APPROVAL_SCOPE.json) · [Function rules](FUNCTIONS.json) · [Contract](MACHINE_FEEDBACK_CONTRACT.md).\n\nCác rule có hiệu lực nằm trong FUNCTIONS.json. UI/thao tác ngoài delta kế thừa baseline trước. Ảnh cũ ở inherited-ui, ảnh GAP09 ở ui/gap09; không render lại khi freeze. Nhãn draft/proposal trong bằng chứng giữ lịch sử, C36 duyệt target design theo scope. Prototype chỉ hỗ trợ tái hiện SIM, không được duyệt as-is thành sản phẩm.\n\n'
    spec += '\n'.join('- ' + c['id'] + ' — ' + c['label'] + ': ' + c['rule'] for c in delta)
    spec += '\n\n## Giới hạn giữ nguyên\n\n' + '\n'.join('- ' + x for x in review['open_items'])
    spec += '\n\nMF16: target proposal đã duyệt; không khẳng định menu OEM đã xác minh. MF17 giữ OPEN/HOLD_UNRESOLVED_PART. Thresholds/tolerance/phase enum/source/stream chỉ là SIM fixtures, không là cấu hình máy. Không implementation/runtime/storage/auth/engine/controller/hardware. GAP07 vẫn chờ duyệt riêng;60 product acceptance NOT_RUN;full_manual_parity=false.\n'
    (out / 'SPEC.md').write_text(spec, encoding='utf-8')

    # Validate all executable viewer/prototype references before publishing the registry.
    for name in ['REVIEW.html', 'prototype.html']:
        parser = LocalReferences()
        parser.feed((out / name).read_text(encoding='utf-8'))
        for ref in parser.refs:
            u = urlsplit(ref)
            assert not u.scheme and not u.netloc, ref
            p = (out / unquote(u.path)).resolve()
            assert p.is_relative_to(R) and p.exists(), (name, ref)
    source_paths = {(prior / 'BASELINE.json').relative_to(D).as_posix(), 'approved/NAV-MENU/B01/BASELINE.json'}
    for source in baseline['sources'] + review['sources']:
        source_paths.add(source.get('path') or source['image'])
    for other, version in [('PB09', 'B03'), ('PB10', 'B01')]:
        source_paths.add('approved/' + other + '/' + version + '/BASELINE.json')
        for source in read(D / 'approved' / other / version / 'BASELINE.json')['sources']:
            source_paths.add(source['path'])
    sources = [{'path': p, 'sha256': sha(D / p)} for p in sorted(source_paths)]
    dependencies = copy.deepcopy(baseline.get('open_dependencies', []))
    if screen == 'PB09':
        dependencies[0] = 'MF16 target popup approved C36; exact OEM popup source remains unknown. MF17 OEM tab stays OPEN and disabled.'
    manifest = {'baseline_id': screen + '-' + new, 'screen_id': screen, 'date': '2026-11-10',
                'supersedes': baseline['baseline_id'],
                'approval': {'layout': 'APPROVED', 'function_map': 'APPROVED', 'logical_data': 'APPROVED',
                             'decision': 'C36', 'evidence': USER, 'scope': scope['scope'],
                             'destination_screen_layouts_approved': False, 'prototype_as_is_approved': False},
                'functions': functions, 'approved_function_ids': ids, 'unreviewed_function_ids': [],
                'function_inventory': ids, 'design_review_complete': True, 'open_dependencies': dependencies,
                'implementation_verified': False, 'hardware_authorized': False, 'full_manual_parity': False,
                'product_acceptance': '60 NOT_RUN', 'sources': sources,
                'artifacts': [{'path': p.relative_to(out).as_posix(), 'sha256': sha(p)} for p in sorted(out.rglob('*')) if p.is_file()]}
    save(out / 'BASELINE.json', manifest)
    entry = next(x for x in reg['screens'] if x['id'] == screen)
    oldrow = '| ' + ' | '.join([entry['id'], entry['name'], entry['layout'], entry['functions'], entry['baseline_id']]) + ' |'
    entry.update(baseline_id=screen + '-' + new, baseline='approved/' + screen + '/' + new + '/BASELINE.json',
                 manifest_sha256=sha(out / 'BASELINE.json'), approved_function_ids=ids,
                 unreviewed_function_ids=[], design_review_complete=True, full_manual_parity=False, scope=scope['scope'])
    if screen == 'PB09':
        entry['open_items'] = ['MF17']
        entry['source_open_items'] = ['MF16_OEM_POPUP_LIST']
    newrow = '| ' + ' | '.join([entry['id'], entry['name'], entry['layout'], entry['functions'], entry['baseline_id']]) + ' |'
    assert oldrow in text
    text = text.replace(oldrow, newrow, 1)

reg['history'].append({'id': 'APR-026', 'decision': 'C36', 'date': '2026-11-10', 'screen': 'PB09, PB10',
    'baseline_ids': ['PB09-B04', 'PB10-B02'], 'evidence': USER,
    'scope': 'GAP09 presented scope: MF16 changed,13 new,7 inherited traces;37 other baseline target rules unchanged;16data/21audit/64native unchanged. MF16 target approved, OEM list remains unknown; MF17/capability/Trace/engineering gates retained. GAP07/PB01/NAV-MENU not approved by cascade. User asked remaining gaps; task10 not started.'})
reg['draft_reviews'] = [x for x in reg['draft_reviews'] if x['task'] != 'PB-GAP-09']
assert sha(authority) == registry_hash, 'Concurrent registry edit'
match = registry_match(text)
text = text[:match.start(2)] + json.dumps(reg, ensure_ascii=False, indent=2) + '\n' + text[match.end(2):]
start = text.index('## PB09 / PB10 — GAP09 đang trình')
end = text.index('## Bản đang có hiệu lực', start)
text = text[:start] + f'## PB09 / PB10 — GAP09 đã duyệt C36\n\n- User: “{USER}”. [PB09-B04](approved/PB09/B04/REVIEW.html) và [PB10-B02](approved/PB10/B02/REVIEW.html) chọn active. MF16 CHANGED/13NEW/7inherited traces;37rule khác nguyên,16data/21audit/64native giữ byte.\n- MF16 target Menu đã duyệt; danh sách OEM vẫn thiếu nguồn. MF17/P13/capability/Trace và dependencies máy thật giữ gate. SIM threshold/source/stream không thành cấu hình máy.\n- Task09 DONE thiết kế. GAP07 vẫn REVIEW_READY/NOT_REVIEWED; mục kế trong kế hoạch là task10 PB12, chưa bắt đầu.60product acceptance NOT_RUN;full_manual_parity=false.\n\n' + text[end:]
authority.write_text(text, encoding='utf-8')
review.update(status='APPROVED', approval_decision='C36', approved_packages=['approved/PB09/B04', 'approved/PB10/B02'])
for c in review['contracts']:
    if c['classification'] in ['NEW', 'CHANGED']:
        c.update(status='APPROVED', approval_decision='C36')
save(W / 'PB09_PB10_GAP09_REVIEW.json', review)
for name in ['PB09_REVIEW.md', 'PB10_REVIEW.md', 'PB10_DATA_SOURCES.md', 'PB09_PB10_GAP09_WORK_PLAN.md', 'MACHINE_FEEDBACK_CONTRACT.md']:
    p = W / name
    p.write_text('> **GAP09 đã duyệt C36.** Active [PB09-B04](../../approved/PB09/B04/REVIEW.html) / [PB10-B02](../../approved/PB10/B02/REVIEW.html). Nội dung authoring dưới giữ lịch sử; MF16 target đã duyệt nhưng nguồn OEM/MF17 và technical gates giữ nguyên. GAP07 vẫn chưa duyệt.\n\n' + p.read_text(encoding='utf-8'), encoding='utf-8')
p = W / 'REVIEW-PB09-PB10-GAP09.html'
s = p.read_text(encoding='utf-8').replace('<main>', '<main><div class="box"><strong>GAP09 đã duyệt C36.</strong> <a href="../../approved/PB09/B04/REVIEW.html">PB09-B04</a> · <a href="../../approved/PB10/B02/REVIEW.html">PB10-B02</a>. Bản trình bên dưới giữ lịch sử; baseline chốt là authority. GAP07 vẫn chưa duyệt.</div>', 1)
p.write_text(s, encoding='utf-8')
p = D / 'MANUAL_GAP_TASKS.json'
tasks = read(p)
task = next(x for x in tasks['tasks'] if x['id'] == 'PB-GAP-09')
task.update(status='DONE', approval='C36', baselines=['PB09-B04', 'PB10-B02'], approved_date='2026-11-10',
            approval_scope='Presented SIM/offline design delta only; MF16 target approved with OEM source gap retained; MF17 still gated. No GAP07 cascade.')
tasks.update(next_task='PB-GAP-10', active_approvals_changed=True)
tasks['next_task_note'] = 'Next planned candidate only; user requested remaining-gap status, not starting task10. GAP07 remains pending dependency.'
save(p, tasks)
for group in ['approved', 'prior_drafts']:
    for p, h in before[group].items():
        assert sha(R / p).lower() == h.lower(), p
save(A / 'C36_FREEZE_VALIDATION.json', {'status': 'PASS', 'decision': 'C36',
     'approved_old_files_unchanged': len(before['approved']), 'prior_draft_files_unchanged': len(before['prior_drafts']),
     'native_images_preserved': 64, 'packages': ['PB09-B04', 'PB10-B02'], 'product_acceptance': '60 NOT_RUN'})
print('Frozen C36 PB09-B04 / PB10-B02;64 native images,37 prior target rules and all old approved packages preserved.')
