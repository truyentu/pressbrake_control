"""Read-only delivery verifier for GAP18-42 combined draft; writes only FINAL_VALIDATION.json."""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit, unquote
import hashlib, json, re, sys

from verify_approvals import verify

R = Path(__file__).resolve().parents[2]
D = R / 'docs'
W = D / 'drafts/v0.1'
A = W / 'assets/gap18-42-batch'


def read(p):
    return json.loads(p.read_text(encoding='utf-8'))


def sha(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()


class Links(HTMLParser):
    def __init__(self):
        super().__init__()
        self.refs = []
        self.ids = set()

    def handle_starttag(self, tag, attrs):
        a = dict(attrs)
        if 'id' in a:
            self.ids.add(a['id'])
        for k in ('href', 'src'):
            if a.get(k):
                self.refs.append(a[k])


def check():
    # 1. Verify all 5,540 approved files unchanged vs BEFORE.json
    b = read(A / 'BEFORE.json')
    approved = {p.relative_to(D).as_posix(): sha(p) for p in (D / 'approved').rglob('*') if p.is_file()}
    assert len(approved) == 5540 and approved == b['approved'], f'Approved drift: {len(approved)} vs {len(b["approved"])}'

    # 2. Run read-only verify_approvals.py on docs/
    v = verify(D)
    assert v['status'] == 'PASS' and len(v['checked']) == 28 and not v['errors'], v

    # 3. Verify APPROVALS.md registry keeps all 28 C45 screens & history intact + exact 1 pending GAP18-42-BATCH
    auth = (D / 'APPROVALS.md').read_text(encoding='utf-8')
    reg = json.loads(re.search(r'<!-- APPROVAL_REGISTRY -->\s*```json\s*(.*?)```', auth, re.S)[1])
    old = b['registry']
    assert [x for x in reg['screens'] if x['id'] != 'GAP18-42-BATCH'] == old['screens'], 'Existing screens modified'
    assert reg['history'] == old['history'] and reg['history'][-1]['decision'] == 'C45', 'History modified'
    assert reg.get('draft_reviews', []) == old.get('draft_reviews', []), 'draft_reviews modified'
    pending = [x for x in reg['screens'] if x['layout'] == 'NOT_REVIEWED' or x['functions'] == 'NOT_REVIEWED']
    assert len(pending) == 1 and pending[0]['id'] == 'GAP18-42-BATCH' and pending[0]['baseline'] is None and pending[0]['readiness'] == 'REVIEW_READY'
    assert len(pending[0]['unreviewed_function_ids']) == 150

    # 4. Verify MANUAL_GAP_TASKS.json keeps 17 DONE and honest statuses for 18-42
    t = read(D / 'MANUAL_GAP_TASKS.json')
    assert not t['implementation_started']
    assert sum(x['status'] == 'DONE' for x in t['tasks']) == 17
    for idx in range(17, 28):
        assert t['tasks'][idx]['status'] == 'PLANNED', f'GAP{idx+1} status'
    for idx in range(28, 40):
        assert t['tasks'][idx]['status'] == 'DEFERRED', f'GAP{idx+1} status'
    assert t['tasks'][40]['status'] == 'PLANNED'
    assert t['tasks'][41]['status'] == 'SEPARATE_PHASE'

    # 5. Verify GAP18_42_REVIEW.json & all 54 canonical deliverables + 25 dossiers
    m = read(W / 'GAP18_42_REVIEW.json')
    assert m['status'] == 'NOT_REVIEWED' and m['readiness'] == 'REVIEW_READY'
    assert m['based_on_decision'] == 'C45'
    assert len(m['tasks']) == 25 and len(m['rules']) == 150
    assert m['counts']['data'] == 200 and m['counts']['original_acceptance'] == 60 and m['counts']['delta_acceptance'] == 50
    assert not m['full_manual_parity'] and not m['implementation_started'] and not m['hardware_authorized']
    assert m['product_acceptance'] == '110 NOT_RUN'
    for item in m['canonical_deliverables']:
        assert (R / item['path']).is_file(), f'Missing canonical: {item["path"]}'
    for num in range(18, 43):
        assert (W / f'gap18-42/GAP-{num:02d}.md').is_file()
        assert (W / f'gap18-42/GAP-{num:02d}.json').is_file()

    # 6. Verify validation reports & source hashes
    model = read(A / 'MODEL_VALIDATION.json')
    assert model['status'] == 'PASS' and model['count'] == 28
    browser = read(A / 'BROWSER_VALIDATION.json')
    assert browser['status'] == 'PASS' and not browser.get('errors')
    visual = read(A / 'VISUAL_REVIEW.json')
    assert visual['status'] == 'PASS' and len(visual['opened_files']) >= 3
    for relp, h in visual['opened_files'].items():
        assert sha(W / relp) == h, f'Visual hash mismatch: {relp}'
    src_read = read(A / 'SOURCE_READING.json')
    assert len(src_read) == 16, f'Expected 16 source reading entries, got {len(src_read)}'
    for s in src_read:
        assert sha(R / s['path']) == s['sha256'], f'Source hash mismatch: {s["path"]}'

    # 7. Verify ALL local links & fragment anchors across root/pending/review/explorer HTML
    refs = 0
    html_targets = [
        R / 'OPEN-REVIEW.html',
        D / 'drafts/INDEX.html',
        W / 'REVIEW-GAP18-42.html',
        W / 'GAP18-42-EXPLORER.html',
    ]
    id_cache = {}
    for p in html_targets:
        parser = Links()
        parser.feed(p.read_text(encoding='utf-8'))
        id_cache[p.resolve()] = parser.ids
    for p in html_targets:
        parser = Links()
        parser.feed(p.read_text(encoding='utf-8'))
        for ref in parser.refs:
            u = urlsplit(ref)
            assert not u.scheme and not u.netloc, f'External ref forbidden in {p.name}: {ref}'
            dest = (p.parent / unquote(u.path)).resolve() if u.path else p.resolve()
            assert dest.is_relative_to(R.resolve()) and dest.is_file(), f'Broken local ref in {p.name}: {ref} -> {dest}'
            if u.fragment and dest.suffix == '.html':
                if dest not in id_cache:
                    q = Links()
                    q.feed(dest.read_text(encoding='utf-8'))
                    id_cache[dest] = q.ids
                assert unquote(u.fragment) in id_cache[dest], f'Broken fragment in {p.name}: {ref}'
            refs += 1

    # 8. Pin SHA-256 of all reviewed artifacts
    pinned_paths = [
        W / 'REVIEW-GAP18-42.html',
        W / 'GAP18-42-EXPLORER.html',
        W / 'GAP18_42_REVIEW.json',
        W / 'MANUAL_GAP_HANDOFF.md',
        W / 'MANUAL_GAP_ACCEPTANCE.md',
        A / 'contracts.js',
        A / 'WORK_PLAN.md',
        A / 'BASELINE_TRACE.json',
        A / 'ACCEPTANCE_RECONCILIATION.json',
        A / 'SOURCE_READING.json',
        A / 'WEB_SOURCES.json',
        A / 'MODEL_VALIDATION.json',
        A / 'BROWSER_VALIDATION.json',
        A / 'VISUAL_REVIEW.json',
    ] + [W / f'gap18-42/GAP-{n:02d}.json' for n in range(18, 43)] + [R / x['path'] for x in m['canonical_deliverables']]

    out = {
        'status': 'PASS',
        'scope_id': 'GAP18-42-BATCH',
        'revision': 'D01',
        'approval': 'NOT_REVIEWED',
        'readiness': 'REVIEW_READY',
        'last_decision': 'C45',
        'active_approved': 28,
        'approved_files_unchanged': len(approved),
        'tasks_in_batch': 25,
        'rules': 150,
        'data_fields': 200,
        'canonical_deliverables': len(m['canonical_deliverables']),
        'model_tests': model['count'],
        'browser_checks': len(browser.get('checks', [])),
        'visual_files_opened': len(visual['opened_files']),
        'local_references_checked': refs,
        'full_manual_parity': False,
        'implementation_started': False,
        'hardware_authorized': False,
        'product_acceptance': '110 NOT_RUN',
        'artifacts': {p.relative_to(R).as_posix(): sha(p) for p in sorted(set(pinned_paths))},
    }
    (A / 'FINAL_VALIDATION.json').write_text(json.dumps(out, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    return {k: v for k, v in out.items() if k != 'artifacts'}


if __name__ == '__main__':
    try:
        print(json.dumps(check(), ensure_ascii=False, indent=2))
    except Exception as ex:
        print(f'{type(ex).__name__}: {ex}', file=sys.stderr)
        raise
