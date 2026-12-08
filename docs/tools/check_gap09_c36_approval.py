"""Read-only post-C36 integrity/scope/index audit; no historical scripts replayed."""
from pathlib import Path
import hashlib
import json
import re
from html.parser import HTMLParser
from urllib.parse import unquote, urlsplit
from collections import Counter
from verify_approvals import verify

R = Path(__file__).resolve().parents[2]
D = R / 'docs'
W = D / 'drafts/v0.1'
A = W / 'assets/pb09-pb10-gap09'


def read(p):
    return json.loads(p.read_text(encoding='utf-8-sig'))


def sha(p):
    return hashlib.sha256(p.read_bytes()).hexdigest().lower()


def reg(p):
    return json.loads(re.search(r'<!-- APPROVAL_REGISTRY -->\s*```json\s*(.*?)```', p.read_text(encoding='utf-8'), re.S)[1])


class Links(HTMLParser):
    def __init__(self):
        super().__init__()
        self.refs = []

    def handle_starttag(self, tag, attrs):
        self.refs.extend(v for k, v in attrs if k in ['href', 'src'] and v)


result = verify(D)
assert result['status'] == 'PASS', result['errors']
before = read(A / 'BEFORE.json')
for group in ['approved', 'prior_drafts']:
    for p, h in before[group].items():
        assert sha(R / p) == h.lower(), p
old = reg(A / 'C36_BEFORE_APPROVALS.md')
now = reg(D / 'APPROVALS.md')
assert now['history'][:-1] == old['history']
assert now['history'][-1]['decision'] == 'C36'
assert now['history'][-1]['evidence'] == 'ok,duyệt GAP-09 — PB09/PB10,next gap còn lại là những gap nào'
assert [e for e in now['screens'] if e['id'] not in ['PB09', 'PB10']] == [e for e in old['screens'] if e['id'] not in ['PB09', 'PB10']]
assert now['draft_reviews'] == [e for e in old['draft_reviews'] if e['task'] != 'PB-GAP-09']
assert [e['task'] for e in now['draft_reviews']] == ['PB-GAP-07']
reviewed = read(A / 'C36_REVIEWED_DOSSIER.json')
assert reviewed['status'] == 'NOT_REVIEWED'
assert read(W / 'PB09_PB10_GAP09_REVIEW.json')['status'] == 'APPROVED'
assert read(W / 'PB09_PB10_GAP09_REVIEW.json')['approval_decision'] == 'C36'
unchanged_rules = 0
packages = []
for screen, previous, version, count in [('PB09', 'B03', 'B04', 28), ('PB10', 'B01', 'B02', 29)]:
    root = D / 'approved' / screen / version
    baseline = read(root / 'BASELINE.json')
    prior = read(D / 'approved' / screen / previous / 'BASELINE.json')
    functions = baseline['functions']
    assert len(functions) == count
    for f in prior['functions']:
        new = next(x for x in functions if x['id'] == f['id'])
        if f['id'] == 'MF16':
            c = next(c for c in reviewed['contracts'] if c['id'] == 'MF16')
            assert new['target_rule'] == c['rule'] and new['prior_target_rule'] == f['target_rule']
            assert new['decision'] == 'APPROVED_GAP09_C36'
        else:
            assert f == new, f['id']
            unchanged_rules += 1
    expected = {c['id'] for c in reviewed['contracts'] if c['classification'] == 'NEW' and screen in c['screen'].split('/')}
    assert {x['id'] for x in functions} - {x['id'] for x in prior['functions']} == expected
    for v in reviewed['variants']:
        assert sha(root / 'ui/gap09' / Path(v['path']).name) == v['sha256'].lower()
    for img in read(root / 'INHERITED_UI.json')['images']:
        assert sha(root / img['path']) == img['sha256'].lower()
    for name, h in read(A / 'BROWSER_VALIDATION.json')['renderer_hashes'].items():
        assert sha(root / 'assets/pb09-pb10-gap09' / name) == h.lower()
    assert sha(root / 'provenance/REVIEWED_DOSSIER.json') == sha(A / 'C36_REVIEWED_DOSSIER.json')
    assert sha(root / 'provenance/REVIEWED_HTML.html') == sha(A / 'C36_REVIEWED_HTML.html')
    scope = read(root / 'APPROVAL_SCOPE.json')
    assert scope['reviewed_dossier_sha256'].lower() == sha(A / 'C36_REVIEWED_DOSSIER.json')
    assert scope['hardware_authorized'] is False and baseline['implementation_verified'] is False
    assert baseline['approval']['prototype_as_is_approved'] is False
    assert set(a['path'] for a in baseline['artifacts']) == {p.relative_to(root).as_posix() for p in root.rglob('*') if p.is_file() and p != root / 'BASELINE.json'}
    packages.append(root)
assert unchanged_rules == 37
mf17 = next(x for x in read(packages[0] / 'FUNCTIONS.json')['functions'] if x['id'] == 'MF17')
assert mf17['decision'].startswith('OPEN') and mf17['implementation_gate'] == 'HOLD_UNRESOLVED_PART'
tasks = read(D / 'MANUAL_GAP_TASKS.json')
counts = dict(Counter(t['status'] for t in tasks['tasks']))
assert counts == {'DONE': 8, 'REVIEW_READY': 1, 'PLANNED': 20, 'DEFERRED': 12, 'SEPARATE_PHASE': 1}, counts
assert tasks['next_task'] == 'PB-GAP-10'
assert tasks['tasks'][9]['status'] == 'PLANNED' and tasks['implementation_started'] is False
old_tasks = read(A / 'C36_BEFORE_TASKS.json')
assert [t for t in tasks['tasks'] if t['id'] != 'PB-GAP-09'] == [t for t in old_tasks['tasks'] if t['id'] != 'PB-GAP-09']
index = (D / 'drafts/INDEX.html').read_text(encoding='utf-8')
pending = re.search(r'<table id="pending">.*?<tbody>(.*?)</tbody>', index, re.S)[1]
assert re.findall(r'data-id="(.*?)"', pending) == ['PB01']
assert 'PB09/B04/REVIEW.html' in index and 'PB10/B02/REVIEW.html' in index
files = [R / 'OPEN-REVIEW.html', D / 'drafts/INDEX.html'] + [p / n for p in packages for n in ['REVIEW.html', 'prototype.html']]
links = 0
for file in files:
    s = file.read_text(encoding='utf-8')
    parser = Links()
    parser.feed(s)
    for ref in parser.refs:
        u = urlsplit(ref)
        assert not u.scheme and not u.netloc, ref
        dest = (file.parent / unquote(u.path)).resolve()
        assert dest.is_relative_to(R) and dest.exists(), (file, ref)
        if u.fragment and dest.suffix.lower() != '.pdf':
            assert 'id="' + unquote(u.fragment) + '"' in dest.read_text(encoding='utf-8'), ref
        links += 1
    if file.name == 'REVIEW.html':
        assert not re.search(r'(?:src|href)="[^\"]*drafts/v0\.1/', s)
browser = read(A / 'C36_PACKAGE_BROWSER.json')
assert browser['status'] == 'PASS' and browser['native_comparisons'] == 128
assert browser['comparison_mode'] == 'FROZEN_VS_REVIEWED_SOURCE_SAME_RUNTIME'
assert browser['archived_images_regenerated'] is False
print(json.dumps({'status': 'PASS', 'decision': 'C36', 'packages': ['PB09-B04', 'PB10-B02'],
    'old_approved_files_unchanged': len(before['approved']), 'protected_prior_drafts_unchanged': len(before['prior_drafts']),
    'old_target_rules_unchanged': unchanged_rules, 'reviewed_native_images_preserved': 64,
    'frozen_vs_reviewed_source_render_comparisons': 128, 'local_references': links, 'task_counts': counts,
    'pending': ['PB-GAP-07'], 'next_candidate': 'PB-GAP-10', 'task10_started': False,
    'full_manual_parity': False, 'product_acceptance': '60 NOT_RUN'}, ensure_ascii=False))
