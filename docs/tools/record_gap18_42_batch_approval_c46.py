"""Freeze the user-approved GAP18-42 combined D01 review bundle into GAP18-42-BATCH-B01 (C46 / APR-036).
Preserves all 5,540 prior approved files and all 28 C45 active baselines byte-for-byte."""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit, unquote
import copy, hashlib, json, os, re, shutil, sys

R = Path(__file__).resolve().parents[2]
D = R / 'docs'
W = D / 'drafts/v0.1'
A = W / 'assets/gap18-42-batch'
O = D / 'approved/GAP18-42-BATCH/B01'
USER = 'ok,duyệt'
PAT = r'(<!-- APPROVAL_REGISTRY -->\s*```json\s*)(.*?)(```)'


def read(p):
    return json.loads(p.read_text(encoding='utf-8'))


def sha(p):
    return hashlib.sha256(p.read_bytes()).hexdigest().upper()


def save(p, x):
    p.parent.mkdir(parents=True, exist_ok=True)
    p.write_text(json.dumps(x, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')


def cp(src, dst):
    dst.parent.mkdir(parents=True, exist_ok=True)
    assert not dst.exists(), f'Refuse overwrite: {dst}'
    shutil.copyfile(src, dst)
    assert sha(src) == sha(dst), f'Copy hash mismatch: {src} -> {dst}'


class Refs(HTMLParser):
    def __init__(self):
        super().__init__()
        self.refs = []
        self.ids = set()

    def handle_starttag(self, tag, attrs):
        a = dict(attrs)
        for k in ('src', 'href'):
            if a.get(k):
                self.refs.append(a[k])
        if 'id' in a:
            self.ids.add(a['id'])


def validate():
    b = read(A / 'C46_BEFORE.json')
    j = read(A / 'C46_REVIEWED_DOSSIER.json')
    m = read(O / 'BASELINE.json')
    # 1. All 5,540 prior approved files unchanged
    for relp, h in b['approved'].items():
        assert sha(D / relp) == h, f'Prior approved drifted: {relp}'
    # 2. All reviewed draft files preserved unchanged
    for relp, h in b['reviewed_files'].items():
        assert sha(R / relp) == h, f'Reviewed file drifted: {relp}'
    # 3. All manifest artifacts & sources valid
    for v in m['artifacts']:
        assert sha(O / v['path']) == v['sha256'], f'Artifact mismatch: {v["path"]}'
    for s in m['sources']:
        assert sha(D / s['path']) == s['sha256'], f'Source mismatch: {s["path"]}'
    # 4. Exact 150 rules match reviewed dossier & FUNCTIONS.json
    assert len(m['functions']) == 150 and m['functions'] == read(O / 'FUNCTIONS.json')['functions']
    assert [f['id'] for f in m['functions']] == [r['id'] for r in j['rules']]
    for r, f in zip(j['rules'], m['functions']):
        assert r['id'] == f['id'] and r['rule'] == f['target_rule'] and f['approval_decision'] == 'C46'
        assert f['prototype_current_behavior_is_approved'] is False
    # 5. All Leadshine captures & contracts.js exact byte match
    assert sha(O / 'assets/gap18-42-batch/contracts.js') == sha(A / 'contracts.js')
    lead_pngs = sorted(p.name for p in A.glob('R0*.png'))
    assert len(lead_pngs) == 9
    for n in lead_pngs:
        assert sha(O / 'assets/gap18-42-batch' / n) == sha(A / n), n
    # 6. Frozen REVIEW.html & explorer.html local-only links, zero pointers into mutable drafts/v0.1
    count = 0
    for n in ('REVIEW.html', 'explorer.html'):
        parser = Refs()
        parser.feed((O / n).read_text(encoding='utf-8'))
        for ref in parser.refs:
            u = urlsplit(ref)
            assert not u.scheme and not u.netloc, f'External ref in {n}: {ref}'
            p = (O / unquote(u.path)).resolve() if u.path else (O / n).resolve()
            assert p.is_relative_to(R.resolve()) and p.is_file(), f'Broken ref in {n}: {ref} -> {p}'
            assert not p.is_relative_to(W.resolve()), f'Frozen {n} points into drafts/v0.1: {ref}'
            if u.fragment and p.suffix == '.html':
                q = Refs()
                q.feed(p.read_text(encoding='utf-8'))
                assert unquote(u.fragment) in q.ids, f'Broken fragment in {n}: {ref}'
            count += 1
    return {
        'status': 'PASS',
        'decision': 'C46',
        'record': 'APR-036',
        'baseline': 'GAP18-42-BATCH-B01',
        'old_approved_files_unchanged': len(b['approved']),
        'rules_frozen': 150,
        'tasks_in_bundle': 25,
        'canonical_deliverables_frozen': len(j['canonical_deliverables']),
        'leadshine_captures_preserved': len(lead_pngs),
        'local_references': count,
        'product_acceptance': '110 NOT_RUN',
    }


def prepare():
    assert not O.exists(), 'Do not replay interrupted preparation: B01 already exists'
    auth = D / 'APPROVALS.md'
    reg = json.loads(re.search(PAT, auth.read_text(encoding='utf-8'), re.S)[2])
    entry = next(e for e in reg['screens'] if e['id'] == 'GAP18-42-BATCH')
    assert not entry['baseline'] and reg['history'][-1]['decision'] == 'C45'
    j = read(W / 'GAP18_42_REVIEW.json')
    assert j['status'] == 'NOT_REVIEWED' and j['readiness'] == 'REVIEW_READY' and len(j['tasks']) == 25 and len(j['rules']) == 150
    final = read(A / 'FINAL_VALIDATION.json')
    assert final['status'] == 'PASS' and final['model_tests'] == 28 and final['browser_checks'] == 6 and final['approved_files_unchanged'] == 5540
    for relp, h in final['artifacts'].items():
        assert sha(R / relp) == h.upper(), f'Pre-freeze drift vs FINAL_VALIDATION: {relp}'

    prior_approved = {p.relative_to(D).as_posix(): sha(p) for p in (D / 'approved').rglob('*') if p.is_file()}
    assert len(prior_approved) == 5540
    before = {
        'registry': reg,
        'authority_sha256': sha(auth),
        'approved': prior_approved,
        'reviewed_files': {relp: sha(R / relp) for relp in final['artifacts']},
    }
    save(A / 'C46_BEFORE.json', before)
    for src, name in [
        (auth, 'C46_BEFORE_APPROVALS.md'),
        (W / 'GAP18_42_REVIEW.json', 'C46_REVIEWED_DOSSIER.json'),
        (W / 'REVIEW-GAP18-42.html', 'C46_REVIEWED_HTML.html'),
        (D / 'MANUAL_GAP_TASKS.json', 'C46_BEFORE_TASKS.json'),
    ]:
        cp(src, A / name)

    O.mkdir(parents=True)
    # Copy runtime JS & Leadshine captures
    cp(A / 'contracts.js', O / 'assets/gap18-42-batch/contracts.js')
    for p in sorted(A.glob('R0*.png')):
        cp(p, O / 'assets/gap18-42-batch' / p.name)
    # Copy validation & source evidence
    ev_names = [
        'MODEL_VALIDATION.json',
        'BROWSER_VALIDATION.json',
        'VISUAL_REVIEW.json',
        'FINAL_VALIDATION.json',
        'SOURCE_READING.json',
        'WEB_SOURCES.json',
        'BASELINE_TRACE.json',
        'ACCEPTANCE_RECONCILIATION.json',
    ]
    for n in ev_names:
        cp(A / n, O / 'evidence' / n)
    # Copy provenance files
    prov_names = [
        (W / 'REVIEW-GAP18-42.html', 'REVIEW-GAP18-42.html'),
        (W / 'GAP18-42-EXPLORER.html', 'GAP18-42-EXPLORER.html'),
        (W / 'GAP18_42_REVIEW.json', 'GAP18_42_REVIEW.json'),
        (W / 'MANUAL_GAP_HANDOFF.md', 'MANUAL_GAP_HANDOFF.md'),
        (W / 'MANUAL_GAP_ACCEPTANCE.md', 'MANUAL_GAP_ACCEPTANCE.md'),
        (A / 'WORK_PLAN.md', 'WORK_PLAN.md'),
    ]
    for src, dst_name in prov_names:
        cp(src, O / 'provenance' / dst_name)
    # Copy all 25 task dossiers (md + json)
    for num in range(18, 43):
        cp(W / f'gap18-42/GAP-{num:02d}.md', O / f'dossiers/GAP-{num:02d}.md')
        cp(W / f'gap18-42/GAP-{num:02d}.json', O / f'dossiers/GAP-{num:02d}.json')
    # Copy all 54 canonical deliverables under deliverables/<rel_from_docs>
    deliv_map = {}
    for item in j['canonical_deliverables']:
        src = (R / item['path']).resolve()
        rel_docs = src.relative_to(D.resolve()).as_posix()
        dst = O / 'deliverables' / rel_docs
        if not dst.exists():
            cp(src, dst)
        deliv_map[src] = dst

    # Build frozen FUNCTIONS.json (150 rules)
    mode_by_num = {int(t['id'][-2:]): t['approval_mode'] for t in j['tasks']}
    gate_by_mode = {
        'DESIGN': 'DESIGN_APPROVED_C46_IMPLEMENTATION_NOT_STARTED',
        'RESEARCH_DESIGN': 'RESEARCH_PROPOSAL_APPROVED_C46_CALIBRATION_TOOLCHAIN_HW_OPEN',
        'EXECUTION_EVIDENCE': 'PLAN_AND_CRITERIA_APPROVED_C46_EXECUTION_NOT_RUN',
        'DEFERRED_OPTION': 'DEFERRED_OPTION_SCOPE_APPROVED_C46_NOT_ENABLED',
        'SEPARATE_PROCEDURE': 'HARDWARE_FRAMEWORK_APPROVED_C46_NO_HARDWARE_AUTHORIZATION',
    }
    fs = []
    for r in j['rules']:
        num = int(r['id'][1:3])
        mode = mode_by_num[num]
        fs.append({
            **copy.deepcopy(r),
            'target_rule': r['rule'],
            'decision': 'APPROVED_PRESENTED_SCOPE_C46',
            'approval_decision': 'C46',
            'approval_mode': mode,
            'status': 'APPROVED',
            'implementation_gate': gate_by_mode[mode],
            'prototype_current_behavior_is_approved': False,
        })
    ids = [f['id'] for f in fs]

    scope_text = (
        'Combined D01 review bundle for GAP18-42 approved C46 (Phương án A, inspire/design/research/plan phase complete): '
        '25 tasks, 150 rules (G18-R01..G42-R06), 200 data fields, 54 canonical deliverables, 110 reconciled acceptance cases (NOT_RUN). '
        '7 design/research/platform proposals (18-22, 24, 28) approved as presented; 5 execution/validation tasks (23, 25-27, 41) have plans/criteria approved only (execution NOT_RUN); '
        '12 extension options (29-40) remain DEFERRED with no destination UI or activation; GAP42 is hardware procedure framework H0-H5 only (zero hardware authorization). '
        'All 28 C45 active baselines and 5,540 approved files unchanged. Next step: code strategy discussion before implementation.'
    )
    scope_obj = {
        'decision': 'C46',
        'record': 'APR-036',
        'date': '2026-11-22',
        'user_statement': USER,
        'baseline_id': 'GAP18-42-BATCH-B01',
        'based_on_decision': 'C45',
        'reviewed_dossier_sha256': sha(W / 'GAP18_42_REVIEW.json'),
        'reviewed_html_sha256': sha(W / 'REVIEW-GAP18-42.html'),
        'reviewed_explorer_sha256': sha(W / 'GAP18-42-EXPLORER.html'),
        'approved_function_ids': ids,
        'counts': {
            'tasks': 25,
            'design_research_platform_tasks': 7,
            'execution_plan_tasks': 5,
            'deferred_option_tasks': 12,
            'separate_hardware_tasks': 1,
            'rules': 150,
            'data_fields': 200,
            'canonical_deliverables': len(j['canonical_deliverables']),
            'reconciled_acceptance': 110,
        },
        'scope': scope_text,
        'implementation_verified': False,
        'implementation_started': False,
        'hardware_authorized': False,
        'deferred_options_enabled': False,
        'full_manual_parity': False,
        'product_acceptance': '110 NOT_RUN',
    }
    save(O / 'APPROVAL_SCOPE.json', scope_obj)
    save(O / 'FUNCTIONS.json', {
        'screen_id': 'GAP18-42-BATCH',
        'baseline_id': 'GAP18-42-BATCH-B01',
        'functions': fs,
        'approved_function_ids': ids,
        'unreviewed_function_ids': [],
    })
    frozen_j = copy.deepcopy(j)
    frozen_j.update(
        status='APPROVED',
        readiness='APPROVED',
        approval_decision='C46',
        baseline_id='GAP18-42-BATCH-B01',
        functions=fs,
        rules=copy.deepcopy(fs),
        review='REVIEW.html',
        explorer='explorer.html',
    )
    save(O / 'REVIEW.json', frozen_j)
    save(O / 'DATA_SOURCES.json', {
        'status': 'APPROVED_SCOPE_C46',
        'count': 200,
        'fields_by_task': {t['id']: t['data'] for t in j['tasks']},
        'hardware_mapping_verified': False,
    })

    # Relocate REVIEW.html and explorer.html so zero href/src points into mutable docs/drafts/v0.1
    mapping = {
        (W / 'REVIEW-GAP18-42.html').resolve(): O / 'REVIEW.html',
        (W / 'GAP18-42-EXPLORER.html').resolve(): O / 'explorer.html',
        (W / 'GAP18_42_REVIEW.json').resolve(): O / 'REVIEW.json',
        (W / 'MANUAL_GAP_HANDOFF.md').resolve(): O / 'provenance/MANUAL_GAP_HANDOFF.md',
        (W / 'MANUAL_GAP_ACCEPTANCE.md').resolve(): O / 'provenance/MANUAL_GAP_ACCEPTANCE.md',
        (A / 'WORK_PLAN.md').resolve(): O / 'provenance/WORK_PLAN.md',
        (A / 'contracts.js').resolve(): O / 'assets/gap18-42-batch/contracts.js',
    }
    for n in ev_names:
        mapping[(A / n).resolve()] = O / 'evidence' / n
    for p in sorted(A.glob('R0*.png')):
        mapping[p.resolve()] = O / 'assets/gap18-42-batch' / p.name
    for num in range(18, 43):
        mapping[(W / f'gap18-42/GAP-{num:02d}.md').resolve()] = O / f'dossiers/GAP-{num:02d}.md'
        mapping[(W / f'gap18-42/GAP-{num:02d}.json').resolve()] = O / f'dossiers/GAP-{num:02d}.json'
    mapping.update(deliv_map)

    def relocate(src):
        body = src.read_text(encoding='utf-8')
        head, sep, scripts = body.partition('<script')
        def attr(m):
            u = urlsplit(m[3])
            assert not u.scheme and not u.netloc, m[3]
            if not u.path:
                return m[0]
            target = (src.parent / unquote(u.path)).resolve()
            dest = mapping.get(target, target)
            assert not dest.is_relative_to(W.resolve()), f'Unmapped draft target: {m[3]} -> {target}'
            ref = os.path.relpath(dest, O).replace('\\', '/')
            if u.fragment:
                ref += '#' + u.fragment
            return m[1] + m[2] + ref + m[2]
        out_head = re.sub(r'((?:href|src)=)(["\'])(.*?)(?:\2)', attr, head)
        # Also handle <script src="..."> cleanly
        if sep:
            s_tag, s_end, s_rest = scripts.partition('>')
            s_tag = re.sub(r'((?:href|src)=)(["\'])(.*?)(?:\2)', attr, s_tag)
            scripts = s_tag + s_end + s_rest
        return out_head + sep + scripts

    rev_html = relocate(W / 'REVIEW-GAP18-42.html').replace(
        '<main>',
        '<main><div class="box"><strong>ĐÃ DUYỆT C46 · GAP18-42-BATCH-B01 (APR-036).</strong> '
        'Chốt đúng bộ review gộp GAP18–42 (Revision D01) đã trình — hoàn tất giai đoạn inspire / tư liệu trước khi bàn phương án code. '
        '<a href="SPEC.md">SPEC</a> · <a href="APPROVAL_SCOPE.json">Approval Scope</a> · <a href="FUNCTIONS.json">150 Rules</a>. '
        'Nhãn draft trong bằng chứng giữ lịch sử; 110 ca sản phẩm NOT_RUN, 12 option GAP29–40 giữ DEFERRED, GAP42 không cấp quyền máy thật.</div>',
        1,
    )
    (O / 'REVIEW.html').write_text(rev_html, encoding='utf-8')
    exp_html = relocate(W / 'GAP18-42-EXPLORER.html')
    (O / 'explorer.html').write_text(exp_html, encoding='utf-8')

    spec_lines = [
        '# GAP18-42-BATCH-B01 — Bộ review gộp 25 GAP còn lại đã duyệt C46 (APR-036)',
        '',
        f'Ngày chốt: 22/11/2026 · User: “{USER}”.',
        '',
        '[Review đã chốt](REVIEW.html) · [RAM Explorer](explorer.html) · [Scope](APPROVAL_SCOPE.json) · [150 Rules](FUNCTIONS.json) · [200 Data Fields](DATA_SOURCES.json) · [Handoff](provenance/MANUAL_GAP_HANDOFF.md) · [110 Acceptance](provenance/MANUAL_GAP_ACCEPTANCE.md).',
        '',
        '## Phạm vi đã chốt',
        '',
        '- **7 GAP thiết kế / nghiên cứu / nền tảng (`18, 19, 20, 21, 22, 24, 28`)**: chốt quy ước góc–độ sâu/datum, bảng nội suy đơn điệu `d → α_unloaded` không ngoại suy, bù góc 1 lần theo `observationID`, đề xuất `Beckhoff CP2713-0030` + `C#/WPF .NET 10 LTS` + SQLite CAS + `--transport=fake`, hợp đồng Leadshine offline (không dùng `dmc_motion/606bas/docs`).',
        '- **5 GAP kế hoạch & tiêu chí (`23, 25, 26, 27, 41`)**: chốt kế hoạch & tiêu chí kiểm chứng; chỉ hoàn tất khi triển khai & chạy thật có bằng chứng (`110` ca sản phẩm `NOT_RUN`).',
        '- **12 GAP mở rộng (`29–40`)**: chốt phạm vi/hợp đồng dữ liệu ở trạng thái **`DEFERRED`** (không dựng UI native mới, không tự bật option).',
        '- **1 GAP máy thật (`42`)**: chốt khung thủ tục `H0–H5` & prerequisites; **giai đoạn riêng, không cấp quyền vận hành phần cứng**.',
        '- Toàn bộ **28 active baselines C45 (`5.540` file)** giữ bất biến từng byte.',
        '',
        '## Danh sách 150 quy tắc (G18-R01 .. G42-R06)',
        '',
    ]
    for f in fs:
        spec_lines.append(f'### {f["id"]} · {f["label"]}')
        spec_lines.append('')
        spec_lines.append(f'{f["target_rule"]} (`{f["approval_mode"]}` · `{f["implementation_gate"]}`)')
        spec_lines.append('')
    spec_lines.append('---')
    spec_lines.append('`implementation_started=false` · `full_manual_parity=false` · `hardware_authorized=false` · `product_acceptance=110 NOT_RUN`.')
    (O / 'SPEC.md').write_text('\n'.join(spec_lines) + '\n', encoding='utf-8')

    # Sources pinned in BASELINE.json (docs-relative, uppercase SHA-256)
    src_paths = [
        'references/manuals/cybtouch-v16.pdf',
        'references/manuals/leadshine/smc600-basic-hardware-v1.0.pdf',
        'references/manuals/leadshine/smc-api-v1.5.pdf',
    ] + [
        (R / s['path']).relative_to(D).as_posix() for s in read(A / 'SOURCE_READING.json')
    ] + [
        x['manifest'] for x in read(A / 'BASELINE_TRACE.json')
    ]
    src_paths = list(dict.fromkeys(src_paths))

    manifest = {
        'screen_id': 'GAP18-42-BATCH',
        'baseline_id': 'GAP18-42-BATCH-B01',
        'date': '2026-11-22',
        'based_on_decision': 'C45',
        'approval': {
            'layout': 'APPROVED',
            'function_map': 'APPROVED',
            'logical_data': 'APPROVED',
            'decision': 'C46',
            'record': 'APR-036',
            'evidence': USER,
            'scope': scope_text,
            'destination_screen_layouts_approved': False,
            'prototype_as_is_approved': False,
        },
        'functions': fs,
        'approved_function_ids': ids,
        'unreviewed_function_ids': [],
        'function_inventory': ids,
        'design_review_complete': True,
        'full_manual_parity': False,
        'implementation_verified': False,
        'implementation_started': False,
        'hardware_authorized': False,
        'deferred_options_enabled': False,
        'product_acceptance': '110 NOT_RUN',
        'sources': [{'path': p, 'sha256': sha(D / p)} for p in src_paths],
        'artifacts': [
            {'path': p.relative_to(O).as_posix(), 'sha256': sha(p)}
            for p in sorted(O.rglob('*'))
            if p.is_file()
        ],
    }
    save(O / 'BASELINE.json', manifest)
    res = validate()
    save(A / 'C46_PREPARE_VALIDATION.json', res)
    print(json.dumps({'phase': 'PREPARED', **res}, ensure_ascii=False))


def publish():
    res = validate()
    before = read(A / 'C46_BEFORE.json')
    auth = D / 'APPROVALS.md'
    assert sha(auth) == before['authority_sha256'], 'APPROVALS.md changed between prepare and publish'
    browser = read(A / 'C46_BROWSER_VALIDATION.json')
    assert browser['status'] == 'PASS' and not browser['errors'] and len(browser['checks']) >= 5

    text = auth.read_text(encoding='utf-8')
    reg = json.loads(re.search(PAT, text, re.S)[2])
    entry = next(e for e in reg['screens'] if e['id'] == 'GAP18-42-BATCH')
    assert not entry['baseline']
    scope = read(O / 'APPROVAL_SCOPE.json')
    m = read(O / 'BASELINE.json')

    entry.update(
        layout='APPROVED',
        functions='APPROVED',
        baseline_id='GAP18-42-BATCH-B01',
        baseline='approved/GAP18-42-BATCH/B01/BASELINE.json',
        manifest_sha256=sha(O / 'BASELINE.json'),
        approved_function_ids=m['approved_function_ids'],
        unreviewed_function_ids=[],
        design_review_complete=True,
        full_manual_parity=False,
        readiness='APPROVED',
        review='approved/GAP18-42-BATCH/B01/REVIEW.html',
        scope=scope['scope'],
    )
    reg['updated'] = '2026-11-22'
    reg['history'].append({
        'id': 'APR-036',
        'decision': 'C46',
        'date': '2026-11-22',
        'screen': 'GAP18-42-BATCH',
        'baseline_ids': ['GAP18-42-BATCH-B01'],
        'evidence': USER,
        'scope': scope['scope'],
    })

    old_row = '| GAP18-42-BATCH | GAP18–42 Combined Review (Design / Research / Plans / Deferred Scope) | NOT_REVIEWED | NOT_REVIEWED | — |'
    new_row = '| GAP18-42-BATCH | GAP18–42 Combined Review (Design / Research / Plans / Deferred Scope) | APPROVED | APPROVED | GAP18-42-BATCH-B01 |'
    assert old_row in text
    text = text.replace(old_row, new_row, 1)

    a_idx = text.index('## GAP18–42 — Bộ review gộp 25 GAP còn lại đang trình duyệt (D01)')
    b_idx = text.index('## Bản đang có hiệu lực', a_idx)
    note = (
        '## GAP18–42 — Bộ review gộp 25 GAP còn lại đã duyệt C46 (APR-036)\n\n'
        f'- User: “{USER}”. [GAP18-42-BATCH-B01](approved/GAP18-42-BATCH/B01/REVIEW.html) active (`C46/APR-036`), '
        'khép lại toàn bộ giai đoạn `inspire` / tư liệu thiết kế, nghiên cứu và kế hoạch trước khi bàn phương án code.\n'
        '- Chốt đúng phạm vi bản trình D01: 25 GAP (150 rules `G18-R01`..`G42-R06`, 200 data fields, 54 tài liệu canonical, 110 ca acceptance `NOT_RUN`). '
        '7 GAP thiết kế/nghiên cứu/nền tảng (`18–22, 24, 28`) chốt đề xuất; 5 GAP thực thi/kiểm chứng (`23, 25–27, 41`) chốt plan & tiêu chí (kết quả `NOT_RUN`); '
        '12 nhánh mở rộng (`29–40`) giữ `DEFERRED` không dựng UI native mới; `GAP42` chốt khung `H0–H5` riêng (không quyền phần cứng).\n'
        '- Toàn bộ 28 active baselines C45 (`5.540` file trong `docs/approved/`) giữ bất biến từng byte. '
        '`implementation_started=false`, `full_manual_parity=false`, `hardware_authorized=false`.\n\n'
    )
    text = text[:a_idx] + note + text[b_idx:]
    text = re.sub(PAT, lambda x: x[1] + json.dumps(reg, ensure_ascii=False, indent=2) + '\n' + x[3], text, flags=re.S)
    auth.write_text(text, encoding='utf-8')

    # Update MANUAL_GAP_TASKS.json honestly by batch class
    tp = D / 'MANUAL_GAP_TASKS.json'
    t = read(tp)
    assert sum(x['status'] == 'DONE' for x in t['tasks']) == 17
    design_done_nums = {18, 19, 20, 21, 22, 24, 28}
    exec_plan_nums = {23, 25, 26, 27, 41}
    for idx in range(17, 42):
        num = idx + 1
        item = t['tasks'][idx]
        item['approval'] = 'C46'
        item['approved_date'] = '2026-11-22'
        item['baselines'] = ['GAP18-42-BATCH-B01']
        item['frozen_review'] = 'docs/approved/GAP18-42-BATCH/B01/REVIEW.html'
        if num in design_done_nums:
            item['status'] = 'DONE'
            item['review_status'] = 'APPROVED'
            item['completion_scope'] = (
                'Approved C46 for design/research/platform proposal scope; '
                'physical calibration, toolchain install, product build and hardware verification remain separate gates.'
            )
        elif num in exec_plan_nums:
            assert item['status'] == 'PLANNED'
            item['review_status'] = 'PLAN_APPROVED'
            item['completion_scope'] = 'Plan and criteria approved C46; execution and product evidence remain NOT_RUN.'
        elif 29 <= num <= 40:
            assert item['status'] == 'DEFERRED'
            item['review_status'] = 'SCOPE_APPROVED_DEFERRED'
        elif num == 42:
            assert item['status'] == 'SEPARATE_PHASE'
            item['review_status'] = 'FRAMEWORK_APPROVED'

    t['state'] = 'INSPIRE_COMPLETE_C46_READY_FOR_CODE_STRATEGY'
    t['implementation_started'] = False
    t['next_task'] = 'CODE_STRATEGY_DISCUSSION'
    t['next_task_after_approval'] = 'PB-GAP-23 / PB-GAP-25 (after code stack/toolchain discussion)'
    t['next_task_note'] = (
        'C46 approved GAP18-42-BATCH-B01: inspire/design/research/plan phase complete (24/42 design/research/platform tasks DONE, '
        '5 execution/validation tasks PLANNED with plan approved, 12 extensions DEFERRED, 1 hardware SEPARATE_PHASE). '
        'Next step: discuss & lock coding strategy/stack/toolchain before writing product code.'
    )
    save(tp, t)

    # Update root OPEN-REVIEW.html
    root_html = R / 'OPEN-REVIEW.html'
    h = root_html.read_text(encoding='utf-8')
    old_card = (
        '<div class="box"><strong class="badge">GAP18–42 · Bộ review gộp đang chờ duyệt (D01)</strong>'
        '<h2><a href="docs/drafts/v0.1/REVIEW-GAP18-42.html">GAP18–42 · 25 GAP còn lại (Thiết kế / Nghiên cứu / Kế hoạch / 12 Option DEFERRED)</a></h2>'
        '<p>150 rules, 200 data fields, 54 tài liệu canonical, 110 ca acceptance (NOT_RUN) và 28 RAM contract tests PASS. '
        '<a href="docs/drafts/v0.1/GAP18-42-EXPLORER.html">Mở RAM Contract Explorer</a> · '
        '<a href="docs/drafts/v0.1/MANUAL_GAP_HANDOFF.md">Handoff tổng</a> · '
        '<a href="docs/hmi-platform-decision.md">Đề xuất HMI (GAP24)</a>. '
        'Chưa code sản phẩm; 12 nhánh GAP29–40 giữ DEFERRED; GAP42 là khung phần cứng riêng; 28 active baselines C45 giữ nguyên.</p></div>'
    )
    new_card = (
        '<div class="box"><strong class="badge">GAP18–42 đã chốt C46 · Hoàn tất giai đoạn Inspire</strong>'
        '<h2><a href="docs/approved/GAP18-42-BATCH/B01/REVIEW.html">GAP18-42-BATCH-B01 · Bộ tư liệu gộp 25 GAP (Thiết kế / Nghiên cứu / Kế hoạch)</a></h2>'
        '<p>25 GAP, 150 rules, 200 data fields, 54 tài liệu canonical và 110 ca acceptance (NOT_RUN) đã đóng băng C46/APR-036. '
        '<a href="docs/approved/GAP18-42-BATCH/B01/explorer.html">Mở RAM Explorer đã chốt</a> · '
        '<a href="docs/approved/GAP18-42-BATCH/B01/SPEC.md">SPEC C46</a>. '
        '24/42 task thiết kế/nghiên cứu DONE; 5 task thực thi (23, 25–27, 41) giữ PLANNED/NOT_RUN; 12 option (29–40) giữ DEFERRED; GAP42 khung máy thật riêng. '
        'Bước kế tiếp: thảo luận phương án code.</p></div>'
    )
    assert old_card in h
    h = h.replace(old_card, new_card, 1)
    idx_tbl = h.index('</table>')
    h = h[:idx_tbl] + '<tr><td>GAP18-42-BATCH · 25 GAP Combined (Design/Research/Plans/Deferred)</td><td><a href="docs/approved/GAP18-42-BATCH/B01/REVIEW.html">GAP18-42-BATCH-B01</a></td></tr>' + h[idx_tbl:]
    old_foot = (
        '17/42 task đã chốt thiết kế (C45). GAP18–42 (25 task còn lại) đang ở 1 mục pending duy nhất REVIEW_READY/NOT_REVIEWED '
        'để duyệt chung phần inspire/nghiên cứu/kế hoạch; 12 option GAP29–40 giữ DEFERRED; GAP42 là giai đoạn máy thật riêng. '
        'Chưa code sản phẩm; 110 ca acceptance (60 gốc + 50 delta) đều NOT_RUN.'
    )
    new_foot = (
        'Hoàn tất giai đoạn inspire tại C46 (29 active baselines; 24/42 task thiết kế/nghiên cứu DONE; 0 mục pending). '
        '5 task thực thi/kiểm chứng (23, 25–27, 41) đã chốt plan và chờ bước thảo luận phương án code; '
        '12 option (29–40) giữ DEFERRED; GAP42 là giai đoạn máy thật riêng; 110 ca acceptance sản phẩm NOT_RUN.'
    )
    assert old_foot in h
    h = h.replace(old_foot, new_foot, 1)
    root_html.write_text(h, encoding='utf-8')

    save(A / 'C46_FREEZE_VALIDATION.json', {**res, 'browser_checks': len(browser['checks'])})
    print(json.dumps({'phase': 'PUBLISHED', **res, 'browser_checks': len(browser['checks'])}, ensure_ascii=False))


if __name__ == '__main__':
    assert len(sys.argv) == 2 and sys.argv[1] in ('--prepare', '--publish')
    prepare() if sys.argv[1] == '--prepare' else publish()
