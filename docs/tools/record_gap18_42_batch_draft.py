"""Register only the single combined GAP18-42 pending entry; preserve all C45 authority and 5,540 approved files."""
from pathlib import Path
import json, re

R = Path(__file__).resolve().parents[2]
D = R / 'docs'
W = D / 'drafts/v0.1'
A = W / 'assets/gap18-42-batch'
PAT = r'(<!-- APPROVAL_REGISTRY -->\s*```json\s*)(.*?)(```)'


def read(p):
    return json.loads(p.read_text(encoding='utf-8'))


def save(p, x):
    p.write_text(json.dumps(x, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')


def main():
    before = read(A / 'BEFORE.json')
    manifest = read(W / 'GAP18_42_REVIEW.json')
    assert manifest['status'] == 'NOT_REVIEWED' and manifest['readiness'] == 'REVIEW_READY'
    assert (W / 'REVIEW-GAP18-42.html').is_file() and (W / 'GAP18-42-EXPLORER.html').is_file()

    # 1. APPROVALS.md — add single combined pending screen entry; keep 28 approved screens & C45 history intact
    auth = D / 'APPROVALS.md'
    s = auth.read_text(encoding='utf-8')
    m = re.search(PAT, s, re.S)
    reg = json.loads(m[2])
    assert reg == before['registry'], 'Registry drifted from BEFORE.json'
    assert reg['history'][-1]['decision'] == 'C45'
    assert not any(x['id'] == 'GAP18-42-BATCH' for x in reg['screens'])

    rule_ids = [r['id'] for r in manifest['rules']]
    assert len(rule_ids) == 150
    reg['screens'].append({
        'id': 'GAP18-42-BATCH',
        'name': 'GAP18–42 Combined Review (Design / Research / Plans / Deferred Scope)',
        'layout': 'NOT_REVIEWED',
        'functions': 'NOT_REVIEWED',
        'baseline_id': None,
        'baseline': None,
        'manifest_sha256': None,
        'approved_function_ids': [],
        'unreviewed_function_ids': rule_ids,
        'readiness': 'REVIEW_READY',
        'review': 'drafts/v0.1/REVIEW-GAP18-42.html',
        'scope': (
            'Combined D01 review bundle for remaining 25 GAPs (18-42): 150 rules, 200 data fields, '
            '110 reconciled acceptance cases (NOT_RUN). Design/research/platform proposals (18-22, 24, 28), '
            'execution/validation plans only (23, 25-27, 41), 12 deferred option scopes (29-40, no new destination layouts), '
            'and separate hardware procedure framework (42). All 28 C45 active baselines and 5,540 approved files unchanged. '
            'No product code, no option enablement, no hardware authorization.'
        ),
    })
    s = s[:m.start(2)] + json.dumps(reg, ensure_ascii=False, indent=2) + '\n' + s[m.end(2):]

    row = re.search(r'^\| PARAMETERS-QUIT \|.*\n', s, re.M)
    assert row, 'Missing PARAMETERS-QUIT table row'
    new_row = '| GAP18-42-BATCH | GAP18–42 Combined Review (Design / Research / Plans / Deferred Scope) | NOT_REVIEWED | NOT_REVIEWED | — |\n'
    s = s[:row.end()] + new_row + s[row.end():]

    note = (
        '## GAP18–42 — Bộ review gộp 25 GAP còn lại đang trình duyệt (D01)\n\n'
        '- [Bộ review tổng hợp GAP18–42](drafts/v0.1/REVIEW-GAP18-42.html) · '
        '[RAM Contract Explorer](drafts/v0.1/GAP18-42-EXPLORER.html) · '
        '[Manifest D01](drafts/v0.1/GAP18_42_REVIEW.json). '
        '`GAP18-42-BATCH` là mục pending duy nhất (`NOT_REVIEWED`/`REVIEW_READY`, dựa trên C45); chưa chốt baseline mới.\n'
        '- Phạm vi: 25 GAP (150 rules, 200 data fields, 54 tài liệu canonical, 110 ca acceptance hòa giải đều `NOT_RUN`). '
        '7 GAP thiết kế/nghiên cứu/nền tảng (`18–22, 24, 28`), 5 GAP kế hoạch & tiêu chí (`23, 25–27, 41`), '
        '12 nhánh mở rộng giữ `DEFERRED` (`29–40`, không dựng UI native mới) và 1 khung thủ tục máy thật riêng (`42`).\n'
        '- Toàn bộ 28 active baselines C45 và 5.540 file trong `docs/approved/` giữ nguyên từng byte; '
        '`full_manual_parity=false`, chưa code sản phẩm, chưa kích hoạt option và không cấp quyền phần cứng.\n\n'
    )
    assert '## Bản đang có hiệu lực' in s
    s = s.replace('## Bản đang có hiệu lực', note + '## Bản đang có hiệu lực', 1)
    auth.write_text(s, encoding='utf-8')

    # 2. OPEN-REVIEW.html — surface GAP18-42 batch card at top while keeping C45 and all 28 active rows intact
    root_html = R / 'OPEN-REVIEW.html'
    h = root_html.read_text(encoding='utf-8')
    assert 'REVIEW-GAP18-42.html' not in h, 'OPEN-REVIEW already updated'
    card = (
        '<div class="box"><strong class="badge">GAP18–42 · Bộ review gộp đang chờ duyệt (D01)</strong>'
        '<h2><a href="docs/drafts/v0.1/REVIEW-GAP18-42.html">GAP18–42 · 25 GAP còn lại (Thiết kế / Nghiên cứu / Kế hoạch / 12 Option DEFERRED)</a></h2>'
        '<p>150 rules, 200 data fields, 54 tài liệu canonical, 110 ca acceptance (NOT_RUN) và 28 RAM contract tests PASS. '
        '<a href="docs/drafts/v0.1/GAP18-42-EXPLORER.html">Mở RAM Contract Explorer</a> · '
        '<a href="docs/drafts/v0.1/MANUAL_GAP_HANDOFF.md">Handoff tổng</a> · '
        '<a href="docs/hmi-platform-decision.md">Đề xuất HMI (GAP24)</a>. '
        'Chưa code sản phẩm; 12 nhánh GAP29–40 giữ DEFERRED; GAP42 là khung phần cứng riêng; 28 active baselines C45 giữ nguyên.</p></div>'
    )
    marker = '<div class="box"><strong class="badge">GAP17 đã chốt C45</strong>'
    assert marker in h
    h = h.replace(marker, card + marker, 1)
    old_foot = (
        '17/42 task đã chốt thiết kế. GAP17 C45 đã rời pending;hiện không có draft REVIEW_READY chờ duyệt. '
        'Đã đánh giá cách gom GAP18–42 thành một đợt review;chưa bắt đầu bộ draft đó. '
        'Chỉ giai đoạn thiết kế;60 acceptance sản phẩm NOT_RUN. Canonical E:/DEV_CONTEXT_PROJECTs/pressbrake.'
    )
    assert old_foot in h
    new_foot = (
        '17/42 task đã chốt thiết kế (C45). GAP18–42 (25 task còn lại) đang ở 1 mục pending duy nhất REVIEW_READY/NOT_REVIEWED '
        'để duyệt chung phần inspire/nghiên cứu/kế hoạch; 12 option GAP29–40 giữ DEFERRED; GAP42 là giai đoạn máy thật riêng. '
        'Chưa code sản phẩm; 110 ca acceptance (60 gốc + 50 delta) đều NOT_RUN.'
    )
    h = h.replace(old_foot, new_foot, 1)
    root_html.write_text(h, encoding='utf-8')

    # 3. MANUAL_GAP_TASKS.json — keep 17 DONE and remaining completion states honest (PLANNED / DEFERRED / SEPARATE_PHASE)
    tp = D / 'MANUAL_GAP_TASKS.json'
    t = read(tp)
    assert sum(x['status'] == 'DONE' for x in t['tasks']) == 17
    assert t['tasks'][16]['status'] == 'DONE' and t['tasks'][16]['approval'] == 'C45'
    for idx in range(17, 42):
        num = idx + 1
        t['tasks'][idx]['review_status'] = 'REVIEW_READY'
        t['tasks'][idx]['batch_review'] = 'docs/drafts/v0.1/REVIEW-GAP18-42.html'
        t['tasks'][idx]['batch_dossier'] = f'docs/drafts/v0.1/gap18-42/GAP-{num:02d}.json'
    t['state'] = 'GAP18_42_BATCH_REVIEW_READY'
    t['next_task'] = 'PB-GAP-18'
    t['next_task_after_approval'] = 'PB-GAP-23 / PB-GAP-25 (chỉ sau khi duyệt bộ GAP18-42 và chốt phương án code)'
    t['next_task_note'] = (
        'GAP17 approved C45 (17/42 DONE). Combined D01 review bundle for GAP18-42 is REVIEW_READY/NOT_REVIEWED '
        'at docs/drafts/v0.1/REVIEW-GAP18-42.html. Remaining task completion states stay honest '
        '(18-28 & 41 PLANNED, 29-40 DEFERRED, 42 SEPARATE_PHASE); implementation_started=false; 110 product acceptance NOT_RUN.'
    )
    save(tp, t)
    print(json.dumps({
        'status': 'REGISTERED',
        'pending_id': 'GAP18-42-BATCH',
        'active_approved_unchanged': 28,
        'done_tasks': 17,
        'remaining_tasks_in_batch': 25,
    }, ensure_ascii=False))


if __name__ == '__main__':
    main()
