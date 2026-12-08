"""Post-publish read-only delivery verifier for C46 GAP18-42-BATCH-B01."""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit, unquote
import hashlib, json, re, sys

from verify_approvals import verify
from record_gap18_42_batch_approval_c46 import validate as verify_c46

R = Path(__file__).resolve().parents[2]
D = R / 'docs'
W = D / 'drafts/v0.1'
A = W / 'assets/gap18-42-batch'
O = D / 'approved/GAP18-42-BATCH/B01'


def read(p):
    return json.loads(p.read_text(encoding='utf-8'))


def sha(p):
    return hashlib.sha256(p.read_bytes()).hexdigest().upper()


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
    v = verify(D)
    assert v['status'] == 'PASS' and len(v['checked']) == 29 and not v['errors'], v
    c46 = verify_c46()
    assert c46['status'] == 'PASS' and c46['old_approved_files_unchanged'] == 5540

    auth = (D / 'APPROVALS.md').read_text(encoding='utf-8')
    reg = json.loads(re.search(r'<!-- APPROVAL_REGISTRY -->\s*```json\s*(.*?)```', auth, re.S)[1])
    assert reg['history'][-1]['decision'] == 'C46' and reg['history'][-1]['id'] == 'APR-036'
    pending = [x for x in reg['screens'] if x['layout'] != 'APPROVED' or x['functions'] != 'APPROVED']
    assert pending == [], f'Unexpected pending screens: {pending}'
    assert reg.get('draft_reviews', []) == []

    t = read(D / 'MANUAL_GAP_TASKS.json')
    assert not t['implementation_started']
    assert sum(x['status'] == 'DONE' for x in t['tasks']) == 24
    assert sum(x['status'] == 'PLANNED' for x in t['tasks']) == 5
    assert sum(x['status'] == 'DEFERRED' for x in t['tasks']) == 12
    assert sum(x['status'] == 'SEPARATE_PHASE' for x in t['tasks']) == 1

    refs = 0
    for p in (R / 'OPEN-REVIEW.html', D / 'drafts/INDEX.html', O / 'REVIEW.html', O / 'explorer.html'):
        parser = Links()
        parser.feed(p.read_text(encoding='utf-8'))
        for ref in parser.refs:
            u = urlsplit(ref)
            assert not u.scheme and not u.netloc, (p.name, ref)
            dest = (p.parent / unquote(u.path)).resolve() if u.path else p.resolve()
            assert dest.is_relative_to(R.resolve()) and dest.is_file(), (p.name, ref, str(dest))
            refs += 1

    total_approved_files = sum(1 for p in (D / 'approved').rglob('*') if p.is_file())
    out = {
        'status': 'PASS',
        'decision': 'C46',
        'record': 'APR-036',
        'active_approved_scopes': len(v['checked']),
        'pending_scopes': 0,
        'old_approved_files_unchanged': 5540,
        'total_approved_files': total_approved_files,
        'tasks_done_design_research': 24,
        'tasks_planned_execution': 5,
        'tasks_deferred': 12,
        'tasks_separate_hardware': 1,
        'local_references_checked': refs,
        'implementation_started': False,
        'hardware_authorized': False,
        'full_manual_parity': False,
        'product_acceptance': '110 NOT_RUN',
    }
    (A / 'C46_DELIVERY_VALIDATION.json').write_text(json.dumps(out, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    return out


if __name__ == '__main__':
    try:
        print(json.dumps(check(), ensure_ascii=False, indent=2))
    except Exception as ex:
        print(f'{type(ex).__name__}: {ex}', file=sys.stderr)
        raise
