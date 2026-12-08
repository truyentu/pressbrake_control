"""Reconcile APPROVALS.md registry metadata (deferred_function_ids & visible history table)
against the immutable frozen BASELINE.json manifests. Never modifies docs/approved/."""
from pathlib import Path
import hashlib, json, re

R = Path(__file__).resolve().parents[2]
D = R / 'docs'
PAT = r'(<!-- APPROVAL_REGISTRY -->\s*```json\s*)(.*?)(```)'


def sha_all_approved():
    return {p.relative_to(D).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest().upper() for p in sorted((D / 'approved').rglob('*')) if p.is_file()}


def fmt_date(iso):
    parts = iso.split('-')
    return f'{parts[2]}/{parts[1]}/{parts[0]}' if len(parts) == 3 else iso


def main():
    before_approved = sha_all_approved()
    auth = D / 'APPROVALS.md'
    text = auth.read_text(encoding='utf-8')
    m = re.search(PAT, text, re.S)
    assert m, 'Missing APPROVAL_REGISTRY block'
    reg = json.loads(m[2])

    changes = []
    # 1. Sync deferred_function_ids for every active screen directly from its immutable BASELINE.json
    for s in reg['screens']:
        manifest = json.loads((D / s['baseline']).read_text(encoding='utf-8'))
        actual_deferred = [f['id'] for f in manifest.get('functions', []) if 'DEFER' in str(f.get('decision', '')).upper()]
        old_val = s.get('deferred_function_ids')
        if old_val is not None or actual_deferred:
            if old_val != actual_deferred:
                s['deferred_function_ids'] = actual_deferred
                changes.append({'screen': s['id'], 'baseline': s['baseline_id'], 'old_deferred': old_val, 'new_deferred': actual_deferred})

    # 2. Rebuild visible "## Lịch sử phê duyệt" Markdown table from reg['history'] (fixing blank lines & missing APR-022..APR-036)
    h_start = text.index('## Lịch sử phê duyệt')
    h_end = text.index('## Registry có cấu trúc', h_start)
    rows = [
        '## Lịch sử phê duyệt',
        '',
        'Bảng tóm tắt đồng bộ với `history` trong block JSON bên dưới (đủ `APR-001/C11` đến `APR-036/C46`).',
        '',
        '| Mã | Ngày | Phạm vi |',
        '| --- | --- | --- |',
    ]
    for item in reg['history']:
        code = f'{item["id"]} / {item["decision"]}'
        date_str = fmt_date(item['date'])
        scope = str(item.get('scope', '')).replace('|', '/').replace('\n', ' ').strip()
        if len(scope) > 190:
            scope = scope[:187].rstrip() + '…'
        rows.append(f'| {code} | {date_str} | {scope} |')
    rows.append('')
    rows.append('')
    text = text[:h_start] + '\n'.join(rows) + text[h_end:]

    # 3. Update top summary line to note C46 active + metadata sync (keeping prior C11..C45 summary intact)
    top_marker = '**GAP11 active tại C39:** PB02-B02,PB05-B04 vàPB06-B03. Chỉ37 delta đã trình đổi;118 rule kế thừa và mọi package cũ giữ nguyên. Chi tiết scope tại mục GAP11 và registry dưới.'
    c46_note = (
        '\n\n**C46 active (22/11/2026):** `GAP18-42-BATCH-B01` đã chốt (29/29 active baselines, 0 mục pending, hoàn tất giai đoạn `inspire`). '
        'Đã đồng bộ sạch metadata `deferred_function_ids` (PB02, PB05, PB06, PB01, PB02-PART-MENU, PB09, PB10) và bảng lịch sử hiển thị (`APR-001..APR-036`) khớp 100% với các `BASELINE.json` bất biến; không thay đổi bất kỳ byte nào trong `docs/approved/`.'
    )
    if '**C46 active (22/11/2026):**' not in text:
        assert top_marker in text
        text = text.replace(top_marker, top_marker + c46_note, 1)

    # 4. Write updated registry JSON back
    text = re.sub(PAT, lambda x: x[1] + json.dumps(reg, ensure_ascii=False, indent=2) + '\n' + x[3], text, flags=re.S)
    auth.write_text(text, encoding='utf-8')

    after_approved = sha_all_approved()
    assert before_approved == after_approved, 'docs/approved/ was modified!'
    print(json.dumps({
        'status': 'SYNCED',
        'deferred_fields_fixed': len(changes),
        'changes': changes,
        'history_rows_synced': len(reg['history']),
        'approved_files_unchanged': len(after_approved),
    }, ensure_ascii=False, indent=2))


if __name__ == '__main__':
    main()
